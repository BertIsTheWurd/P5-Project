using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

// Records what the dynamic curve does, one CSV line per frame, so it can be checked against the guide afterwards.
// Use: add it to the Player (next to PlaySpaceCurve), press Play, walk, stop Play.
// The file goes to a CurveLogs folder next to your Assets folder; its full path is printed in the Console.
// It only reads values (the private ones by name, through reflection), so it changes nothing in your other scripts.
[DefaultExecutionOrder(1000)]   // after LocationManager, PlaySpaceCurve and WarpCalculator have updated this frame
public class CurveLogger : MonoBehaviour
{
    public PlaySpaceCurve curve;
    public WarpCalculator warp;
    public LocationManager locationManager;
    [Tooltip("Optional. If left empty it is looked for on the same GameObject.")]
    public TwoOneTurnReset turnReset;
    [Tooltip("Optional. If left empty it is looked for on the same GameObject.")]
    public PosGainCalculator gains;
    [Tooltip("Folder for the logs, next to the Assets folder.")]
    public string folderName = "CurveLogs";

    // Private fields read from PlaySpaceCurve and WarpCalculator. A field that doesn't exist is logged as empty cells.
    enum Kind { Bool, Int, Float, XZ }
    static readonly (string name, Kind kind)[] CurveFields =
    {
        ("hasL1", Kind.Bool), ("walkDir", Kind.XZ), ("frameDir", Kind.XZ), ("lastStepPos", Kind.XZ),
        ("progress", Kind.XZ), ("walked", Kind.Float), ("stepWalked", Kind.Float), ("stepTurn", Kind.Float), ("corner", Kind.Float),
        ("side", Kind.Float), ("curvature", Kind.Float), ("lastP", Kind.XZ), ("lastI", Kind.XZ)
    };
    static readonly string[] CurveSettings = { "stepSize", "fullBendRadius", "fadeIn", "turnSpeed", "pointSpeed", "headingFade" };
    static readonly string[] GainSettings = { "curvatureGain", "translationGain", "rotationGain" };
    static readonly string[] WarpSettings = { "perspectiveCount", "weightExponent", "verticalBend", "verticalRadius", "verticalArchAngle", "bendStartDistance" };
    const BindingFlags AnyField = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    FieldInfo[] curveInfo;
    FieldInfo archAngleInfo, turnSideInfo, bezierInfo;
    PropertyInfo[] pointInfo;   // p_1, p_2 and p_3 of WarpCalculator's baseBezier (p_0 is always you, at the origin)
    StreamWriter writer;
    readonly StringBuilder line = new StringBuilder(1024);
    float nextFlush;

    void OnEnable()
    {
        if (curve == null) curve = GetComponent<PlaySpaceCurve>();
        if (warp == null) warp = GetComponent<WarpCalculator>();
        if (locationManager == null) locationManager = GetComponent<LocationManager>();
        if (turnReset == null) turnReset = GetComponent<TwoOneTurnReset>();
        if (gains == null) gains = GetComponent<PosGainCalculator>();
        if (curve == null || warp == null || locationManager == null)
        {
            Debug.LogWarning("CurveLogger: put it on the Player, next to PlaySpaceCurve, WarpCalculator and LocationManager (or drag them in).");
            enabled = false;
            return;
        }

        curveInfo = new FieldInfo[CurveFields.Length];
        for (int i = 0; i < CurveFields.Length; i++) curveInfo[i] = typeof(PlaySpaceCurve).GetField(CurveFields[i].name, AnyField);
        archAngleInfo = typeof(WarpCalculator).GetField("circularArchAngle", AnyField);
        turnSideInfo = typeof(WarpCalculator).GetField("turnSide", AnyField);
        bezierInfo = typeof(WarpCalculator).GetField("baseBezier", AnyField);
        if (bezierInfo != null)
            pointInfo = new[] { bezierInfo.FieldType.GetProperty("p_1"), bezierInfo.FieldType.GetProperty("p_2"), bezierInfo.FieldType.GetProperty("p_3") };

        string root = Application.isEditor ? Path.GetDirectoryName(Application.dataPath) : Application.persistentDataPath;
        string folder = Path.Combine(root, folderName);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "curve_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".csv");
        writer = new StreamWriter(path, false, new UTF8Encoding(false));
        WriteHeader();
        Debug.Log("CurveLogger: writing " + path);
    }

    void WriteHeader()
    {
        writer.WriteLine("# CurveLogger " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + ", Unity " + Application.unityVersion);
        writer.WriteLine("# playSpace " + F(LocationManager.playSpace.x) + " " + F(LocationManager.playSpace.y) + ", freezeZone " + F(LocationManager.freezeZone));
        line.Length = 0;
        line.Append("# PlaySpaceCurve");
        foreach (string s in CurveSettings) line.Append(' ').Append(s).Append(' ').Append(Setting(curve, s));
        writer.WriteLine(line.ToString());
        line.Length = 0;
        line.Append("# PosGainCalculator");
        if (gains == null) line.Append(" missing");
        else foreach (string s in GainSettings) line.Append(' ').Append(s).Append(' ').Append(Setting(gains, s));
        writer.WriteLine(line.ToString());
        line.Length = 0;
        line.Append("# WarpCalculator");
        foreach (string s in WarpSettings) line.Append(' ').Append(s).Append(' ').Append(Setting(warp, s));
        writer.WriteLine(line.ToString());

        line.Length = 0;
        line.Append("frame,time,dt,clock,rig_x,rig_y,rig_z,rig_yaw,head_x,head_y,head_z,head_yaw,head_pitch,irl_x,irl_z,resetting");
        foreach (var f in CurveFields)
        {
            if (f.kind == Kind.XZ) line.Append(',').Append(f.name).Append("_x,").Append(f.name).Append("_z");
            else line.Append(',').Append(f.name);
        }
        line.Append(",r,arcDeg,turnSide,L,warpDir_x,warpDir_z,m00,m02,m03,m13,m20,m22,m23,b1_x,b1_z,b2_x,b2_z,b3_x,b3_z");
        writer.WriteLine(line.ToString());
    }

    void LateUpdate()
    {
        if (writer == null) return;
        line.Length = 0;
        Transform rig = locationManager.transform;
        Transform head = warp.cam != null ? warp.cam.transform : null;

        Add(Time.frameCount); Add(Time.time); Add(Time.deltaTime);
        line.Append(',').Append(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture));
        Add(rig.position.x); Add(rig.position.y); Add(rig.position.z); Add(rig.eulerAngles.y);
        if (head != null) { Add(head.position.x); Add(head.position.y); Add(head.position.z); Add(head.eulerAngles.y); Add(head.eulerAngles.x); }
        else Empty(5);
        Add(LocationManager.IRLPos.x); Add(LocationManager.IRLPos.z);
        Add(turnReset != null && turnReset.IsResetting ? 1 : 0);

        for (int i = 0; i < CurveFields.Length; i++)
        {
            object v = curveInfo[i] != null ? curveInfo[i].GetValue(curve) : null;
            switch (CurveFields[i].kind)
            {
                case Kind.Bool:  if (v is bool b) Add(b ? 1 : 0); else Empty(1); break;
                case Kind.Int:   if (v is int n) Add(n); else Empty(1); break;
                case Kind.Float: if (v is float x) Add(x); else Empty(1); break;
                case Kind.XZ:    if (v is Vector3 p) { Add(p.x); Add(p.z); } else Empty(2); break;
            }
        }

        Add(warp.r);
        if (archAngleInfo != null && archAngleInfo.GetValue(warp) is float arc) Add(arc); else Empty(1);
        if (turnSideInfo != null && turnSideInfo.GetValue(warp) is float ts) Add(ts); else Empty(1);
        Add(warp.L);
        Add(warp.walkDirection.x); Add(warp.walkDirection.z);
        Matrix4x4 m = warp.levelToWorld;
        Add(m.m00); Add(m.m02); Add(m.m03); Add(m.m13); Add(m.m20); Add(m.m22); Add(m.m23);
        // the control points the warp uses, in its level frame (x = right, -z = forward)
        object bezier = bezierInfo != null ? bezierInfo.GetValue(warp) : null;
        for (int i = 0; i < 3; i++)
        {
            if (bezier != null && pointInfo[i] != null && pointInfo[i].GetValue(bezier) is Vector3 b) { Add(b.x); Add(b.z); }
            else Empty(2);
        }

        line.Remove(0, 1);   // the leading comma
        writer.WriteLine(line.ToString());
        if (Time.unscaledTime >= nextFlush) { writer.Flush(); nextFlush = Time.unscaledTime + 1f; }
    }

    void OnDisable()
    {
        if (writer == null) return;
        writer.Flush();
        writer.Dispose();
        writer = null;
    }

    static string Setting(object o, string name)
    {
        FieldInfo f = o.GetType().GetField(name, AnyField);
        object v = f != null ? f.GetValue(o) : null;
        if (v is float x) return F(x);
        if (v is bool b) return b ? "1" : "0";
        return v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "missing";
    }

    static string F(float x) => x.ToString("G7", CultureInfo.InvariantCulture);   // always a dot, whatever the PC's language
    void Add(float x) => line.Append(',').Append(F(x));
    void Add(int n) => line.Append(',').Append(n.ToString(CultureInfo.InvariantCulture));
    void Empty(int count) { for (int i = 0; i < count; i++) line.Append(','); }
}
 