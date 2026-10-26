using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;

/// <summary>
/// 2:1 turn reset (Williams et al., 2007).
///
/// When the player walks into a band of width `boundaryThreshold` along the edge of the
/// physical playspace, a reset is triggered. The player is asked to turn on the spot.
/// While they turn, every degree of physical yaw is multiplied by `gain` (default 2):
/// 180 deg physically = 360 deg virtually. They end up facing back into the room
/// physically, while facing the same way they were going virtually.
///
/// Rig assumption: XR Origin (tracking space)  ->  Camera Offset  ->  Main Camera (HMD).
/// The extra rotation is applied to the XR Origin, around the head, so the head does not move.
/// </summary>
public class TwoToOneTurnReset : MonoBehaviour
{
    public enum PlayspaceSource { ManualRectangle, XRBoundary }

    [Header("Rig")]
    [Tooltip("XR Origin / tracking-space root. This transform gets rotated during the reset.")]
    public Transform trackingOrigin;
    [Tooltip("The HMD camera transform.")]
    public Transform head;

    [Header("Playspace (tracking-space metres, XZ plane)")]
    public PlayspaceSource source = PlayspaceSource.ManualRectangle;
    public Vector2 rectangleSize = new Vector2(4f, 4f);
    public Vector2 rectangleCenter = Vector2.zero;

    [Header("Trigger")]
    [Tooltip("Distance from the playspace edge (m) at which the reset is triggered.")]
    [Min(0f)] public float boundaryThreshold = 0.5f;
    [Tooltip("Player must be moving towards the edge at least this fast (m/s) to trigger. " +
             "Stops resets from firing when someone just stands near the wall.")]
    [Min(0f)] public float minOutwardSpeed = 0.1f;
    [Tooltip("Seconds after a reset during which no new reset can trigger.")]
    [Min(0f)] public float cooldown = 1.0f;

    [Header("Turn")]
    [Tooltip("How far the player turns physically.")]
    public float physicalTurnDegrees = 180f;
    [Tooltip("How far the virtual view turns in that time. 360/180 = the classic 2:1 turn.")]
    public float virtualTurnDegrees = 360f;

    [Header("Prompt (optional)")]
    [Tooltip("Shown while resetting, e.g. a world-space canvas saying 'Please turn around'.")]
    public GameObject promptRoot;

    [Header("Events")]
    [Tooltip("Hook this up to pause other redirection (e.g. PosGainCalculator) during the reset.")]
    public UnityEvent onResetStarted;
    public UnityEvent<float> onResetProgress;   // 0..1
    public UnityEvent onResetCompleted;

    // --- Runtime state (read-only from outside) ---
    public bool IsResetting { get; private set; }
    public float Progress { get; private set; }
    public float DistanceToBoundary { get; private set; }
    /// <summary>+1 = turning clockwise seen from above, -1 = counter-clockwise, 0 = not yet.</summary>
    public int TurnDirection { get; private set; }

    public float Gain => physicalTurnDegrees > 0f ? virtualTurnDegrees / physicalTurnDegrees : 1f;

    readonly List<Vector2> boundary = new List<Vector2>();
    Vector2 prevPos, velocity, closestPoint, outward;
    bool inside = true;
    float prevYaw, netPhysicalTurn, cooldownTimer;

    // ---------------------------------------------------------------------------------

    void Start()
    {
        BuildBoundary();
        prevPos = HeadPosTracking();
        if (promptRoot) promptRoot.SetActive(false);
    }

    /// <summary>Call again if the playspace changes (e.g. user re-draws the guardian).</summary>
    public void BuildBoundary()
    {
        boundary.Clear();

        if (source == PlayspaceSource.XRBoundary && TryGetXRBoundary(boundary))
            return;

        // Rectangle (also the fallback if the device has no boundary)
        Vector2 h = rectangleSize * 0.5f, c = rectangleCenter;
        boundary.Add(c + new Vector2(-h.x, -h.y));
        boundary.Add(c + new Vector2( h.x, -h.y));
        boundary.Add(c + new Vector2( h.x,  h.y));
        boundary.Add(c + new Vector2(-h.x,  h.y));
    }

    static bool TryGetXRBoundary(List<Vector2> into)
    {
        var subsystems = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        var pts = new List<Vector3>();
        foreach (var s in subsystems)
        {
            if (s.TryGetBoundaryPoints(pts) && pts.Count >= 3)
            {
                foreach (var p in pts) into.Add(new Vector2(p.x, p.z));
                return true;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------------------------

    void Update()
    {
        if (!trackingOrigin || !head || boundary.Count < 3) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-5f);

        // 1. Where is the head in physical (tracking) space, and how is it moving?
        Vector2 pos = HeadPosTracking();
        Vector2 rawVel = (pos - prevPos) / dt;
        velocity = Vector2.Lerp(velocity, rawVel, 1f - Mathf.Exp(-dt * 10f)); // smoothing
        prevPos = pos;

        // 2. Distance to the nearest edge and the outward direction at that point
        UpdateBoundaryInfo(pos);

        if (IsResetting) TickReset();
        else
        {
            cooldownTimer -= dt;
            if (cooldownTimer <= 0f && ShouldTrigger()) BeginReset();
        }
    }

    bool ShouldTrigger()
    {
        if (!inside) return true;                                   // already outside: always reset
        if (DistanceToBoundary > boundaryThreshold) return false;   // not in the band yet
        float outwardSpeed = Vector2.Dot(velocity, outward);        // >0 = walking towards the edge
        return outwardSpeed > minOutwardSpeed;
    }

    void BeginReset()
    {
        IsResetting = true;
        Progress = 0f;
        netPhysicalTurn = 0f;
        TurnDirection = 0;
        prevYaw = PhysicalYaw();
        if (promptRoot) promptRoot.SetActive(true);
        onResetStarted?.Invoke();
    }

    void TickReset()
    {
        // Physical yaw change this frame (tracking space, so unaffected by our own origin rotation)
        float yaw = PhysicalYaw();
        float d = Mathf.DeltaAngle(prevYaw, yaw);
        prevYaw = yaw;

        // Apply the extra virtual rotation: total virtual change = gain * physical change.
        // The player already turned `d` by themselves, so we add (gain - 1) * d.
        float extra = (Gain - 1f) * d;
        trackingOrigin.RotateAround(head.position, Vector3.up, extra);

        // Either direction counts; turning back undoes progress.
        netPhysicalTurn += d;
        if (Mathf.Abs(netPhysicalTurn) > 10f) TurnDirection = netPhysicalTurn > 0 ? 1 : -1;

        Progress = Mathf.Clamp01(Mathf.Abs(netPhysicalTurn) / physicalTurnDegrees);
        onResetProgress?.Invoke(Progress);

        if (Progress >= 1f) EndReset();
    }

    void EndReset()
    {
        IsResetting = false;
        cooldownTimer = cooldown;
        if (promptRoot) promptRoot.SetActive(false);
        onResetCompleted?.Invoke();
    }

    /// <summary>Abort without finishing (e.g. for debugging or a scene change).</summary>
    public void CancelReset() { if (IsResetting) EndReset(); }

    // ---------------------------------------------------------------------------------
    // Geometry helpers

    Vector2 HeadPosTracking()
    {
        Vector3 p = trackingOrigin.InverseTransformPoint(head.position);
        return new Vector2(p.x, p.z);
    }

    /// <summary>Head yaw in tracking space, degrees.</summary>
    float PhysicalYaw()
    {
        Vector3 f = trackingOrigin.InverseTransformDirection(head.forward);
        return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
    }

    void UpdateBoundaryInfo(Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < boundary.Count; i++)
        {
            Vector2 a = boundary[i], b = boundary[(i + 1) % boundary.Count];
            Vector2 q = ClosestOnSegment(p, a, b);
            float dist = (p - q).sqrMagnitude;
            if (dist < best) { best = dist; closestPoint = q; }
        }
        DistanceToBoundary = Mathf.Sqrt(best);
        inside = PointInPolygon(p, boundary);

        Vector2 toEdge = closestPoint - p;
        if (toEdge.sqrMagnitude > 1e-8f)
            outward = (inside ? toEdge : -toEdge).normalized;   // always points out of the room
    }

    static Vector2 ClosestOnSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
        return a + t * ab;
    }

    static bool PointInPolygon(Vector2 p, List<Vector2> poly)
    {
        bool c = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            Vector2 a = poly[i], b = poly[j];
            if ((a.y > p.y) != (b.y > p.y) &&
                p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                c = !c;
        }
        return c;
    }

    // ---------------------------------------------------------------------------------
    // Scene-view visualisation: white = playspace edge, yellow = trigger line,
    // line from head to closest edge point (green = fine, orange = in band, red = resetting)

    void OnDrawGizmos()
    {
        if (!trackingOrigin) return;
        if (!Application.isPlaying) BuildBoundary();
        if (boundary.Count < 3) return;

        float y = 0.01f;
        Gizmos.color = Color.white;
        for (int i = 0; i < boundary.Count; i++)
            Gizmos.DrawLine(W(boundary[i], y), W(boundary[(i + 1) % boundary.Count], y));

        if (source == PlayspaceSource.ManualRectangle)
        {
            Vector2 h = rectangleSize * 0.5f - Vector2.one * boundaryThreshold;
            if (h.x > 0 && h.y > 0)
            {
                Gizmos.color = Color.yellow;
                Vector2 c = rectangleCenter;
                Vector2[] r = { c + new Vector2(-h.x, -h.y), c + new Vector2(h.x, -h.y),
                                c + new Vector2(h.x, h.y),   c + new Vector2(-h.x, h.y) };
                for (int i = 0; i < 4; i++) Gizmos.DrawLine(W(r[i], y), W(r[(i + 1) % 4], y));
            }
        }

        if (Application.isPlaying && head)
        {
            Gizmos.color = IsResetting ? Color.red
                         : DistanceToBoundary <= boundaryThreshold ? new Color(1f, 0.5f, 0f)
                         : Color.green;
            Vector2 hp = HeadPosTracking();
            Gizmos.DrawLine(W(hp, y), W(closestPoint, y));
            Gizmos.DrawWireSphere(W(hp, y), 0.1f);
        }
    }

    Vector3 W(Vector2 v, float y) => trackingOrigin.TransformPoint(new Vector3(v.x, y, v.y));
}