using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using System.Threading;

public class DataTracker : MonoBehaviour
{
    public static Vector3 IRLPos;
    public static Vector3 Rot;

    [Header("Logging")]
    [Tooltip("Seconds between each logged row. Higher = fewer entries.")]
    public float logInterval = 0.5f;

    [Tooltip("Column separator. Use ';' if Danish Excel puts everything in one column when opening the file.")]
    public string delimiter = ",";

    [Header("Files")]
    [Tooltip("Sub-folder inside Application.persistentDataPath where the CSV files are saved (works in the Editor and in builds).")]
    public string folderName = "DataLogs";

    [Tooltip("Base name of the main data CSV (a timestamp is added automatically).")]
    public string fileName = "DataLog";

    [Tooltip("Base name of the separate event CSV (resets etc.).")]
    public string eventFileName = "EventLog";

    [Tooltip("Also print each logged row to the Unity console.")]
    public bool logToConsole = false;

    private StreamWriter dataWriter;
    private StreamWriter eventWriter;
    private Thread logThread;
    private volatile bool running;
    private readonly object writeLock = new object();   // protects both StreamWriters
    private readonly object snapLock = new object();    // protects snapPos/snapRot
    private Vector3 snapPos, snapRot;                   // latest pose, written by Update               
    private float snapCurvature;                        // NEW: PlaySpaceCurve.Curvature, written by Update
    private System.Diagnostics.Stopwatch clock;         // thread-safe time source

	private Vector3 lastLoggedPos, lastLoggedRot;   // previous row's pose (log thread only)

    void Start()
    {
        clock = System.Diagnostics.Stopwatch.StartNew();
        Application.runInBackground = true; // Keep running when the Unity window loses focus (e.g. Quest sleeps, Air Link drops)
        
        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;

        string folder = GetFolder();
        Directory.CreateDirectory(folder);

        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string dataPath = Path.Combine(folder, $"{fileName}_{stamp}.csv");
        string eventPath = Path.Combine(folder, $"{eventFileName}_{stamp}.csv");

        dataWriter = new StreamWriter(dataPath, false, new UTF8Encoding(true)) { AutoFlush = true };
        eventWriter = new StreamWriter(eventPath, false, new UTF8Encoding(true)) { AutoFlush = true };

        WriteRow(dataWriter, "Time", "Clock", "Tracked", "PosX", "PosY", "PosZ", "RotX", "RotY", "RotZ", "Curvature");   // CHANGED: + Curvature
        WriteRow(eventWriter, "Time", "Clock", "Event", "Value");   // CHANGED: + Value (only the Full Bend Radius row has one)
        // NEW: the Full Bend Radius this respondent has, once, when the scene starts
        WriteRow(eventWriter, FormatTime(), DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture), "Full Bend Radius",
            PlaySpaceCurve.FullBendRadius.ToString("F4", CultureInfo.InvariantCulture));
        
        running = true;
        logThread = new Thread(LogLoop) { IsBackground = true };
        logThread.Start();

        Debug.Log("Logging data to: " + dataPath);
        Debug.Log("Logging events to: " + eventPath);
    }

    void Update()
    {
        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;
        lock (snapLock) { snapPos = IRLPos; snapRot = Rot; snapCurvature = PlaySpaceCurve.Curvature; }   // CHANGED: + the curve's curvature
    }

    public void TrackStartReset()
    {
        LogEvent("2to1 Reset started");
    }

    public void TrackEndReset()
    {
        LogEvent("2to1 Reset stopped");
    }

    private void LogLoop()
    {
        while (running)
        {
            LogData();
            Thread.Sleep(Mathf.Max(10, (int)(logInterval * 1000f)));
        }
    }
    private void LogData()
    {
		Vector3 p, r;
		float curvature;   // NEW
		lock (snapLock) { p = snapPos; r = snapRot; curvature = snapCurvature; }   // CHANGED: + curvature

        // Same pose as the previous row = headset asleep/off -> leave pose cells blank
		bool frozen = (p == lastLoggedPos && r == lastLoggedRot);
		lastLoggedPos = p;
		lastLoggedRot = r;
		bool tracked = !frozen;
        
        string px = "", py = "", pz = "", rx = "", ry = "", rz = "", curv = "";   // CHANGED: + curv
        if (tracked)
        {
            px = p.x.ToString("F4", CultureInfo.InvariantCulture);
            py = p.y.ToString("F4", CultureInfo.InvariantCulture);
            pz = p.z.ToString("F4", CultureInfo.InvariantCulture);
            rx = r.x.ToString("F4", CultureInfo.InvariantCulture);
            ry = r.y.ToString("F4", CultureInfo.InvariantCulture);
            rz = r.z.ToString("F4", CultureInfo.InvariantCulture);
            curv = curvature.ToString("F4", CultureInfo.InvariantCulture);   // NEW: radians per metre walked, + = the curve bends right (blank when not tracked, like the pose)
        }

        lock (writeLock)
        {
            if (dataWriter == null) return;
            WriteRow(dataWriter,
                FormatTime(),
                DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture), // Wall-clock time, used to sync with heart rate/respiration data
                tracked ? "1" : "0", // 1 = headset worn and tracked, 0 = not (pose is left blank when 0)
                px, py, pz, rx, ry, rz, curv);   // CHANGED: + curv
        }

        if (logToConsole)
            Debug.Log($"Pos: {p} Rot: {r}");
    }

    // Events only get a time and the event name, no position/rotation
    private void LogEvent(string eventText)
    {
        lock (writeLock)
        {
            if (eventWriter == null) return;
            WriteRow(eventWriter, FormatTime(), DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture),
                eventText);
        }
    }

    private string FormatTime()
    {
        return (clock.ElapsedMilliseconds / 1000.0).ToString("F3", CultureInfo.InvariantCulture);
    }
   
    private void WriteRow(StreamWriter writer, params string[] fields)
    {
        writer.WriteLine(string.Join(delimiter, fields));
    }

    // Same location in the Editor and in a build. Unity resolves the path at runtime
    // on whichever machine/device is running, so nothing is hardcoded to one PC.
    private string GetFolder()
    {
        return Path.Combine(Application.persistentDataPath, folderName);
    }

    // Right-click the component header in the Inspector -> "Open Log Folder"
    [ContextMenu("Open Log Folder")]
    private void OpenLogFolder()
    {
        string folder = GetFolder();
        Directory.CreateDirectory(folder);
        Application.OpenURL("file://" + folder);
    }

    void OnDestroy()
    {
        CloseFiles();
    }

    void OnApplicationQuit()
    {
        CloseFiles();
    }

    private void CloseFiles()
    {
        running = false;
        if (logThread != null) { logThread.Join(1000); logThread = null; }

        lock (writeLock)
        {
            if (dataWriter != null) { dataWriter.Flush(); dataWriter.Close(); dataWriter = null; }
            if (eventWriter != null) { eventWriter.Flush(); eventWriter.Close(); eventWriter = null; }
        }
    }
}
 