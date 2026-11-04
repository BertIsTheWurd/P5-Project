using UnityEngine;
using UnityEngine.Events;

/// 2:1 turn reset that uses LocationManager for the player's real-world position.
/// Trigger: the player is within `boundaryThreshold` of the outer edge of the curve-freezing zone, walking towards it, AND facing it.

[DefaultExecutionOrder(100)] // run after LocationManager has updated this frame
public class TwoOneTurnReset : MonoBehaviour
{
    public LocationManager locationManager;

    [Header("Trigger")]
    [Tooltip("Metres before the outer edge of the curve-freezing zone. 0 = reset as soon as the player leaves the zone.")]
    [Min(0f)] public float boundaryThreshold = 0f;  // CHANGED: measured from the freeze zone's outer edge, not the wall
    [Min(0f)] public float minOutwardSpeed = 0.1f;    // m/s, ignores small head sway
    [Tooltip("Player must be looking within this angle of the wall to trigger a reset.")]
    [Range(0f, 90f)] public float maxFacingAngle = 60f;

    [Header("Turn")]
    public float physicalTurn = 180f;
    public float virtualTurn = 360f;
    [Tooltip("0 = constant gain (classic 2:1). 1 = gain eases in and out: starts and ends at 1, peaks at 2.5 mid-turn.")]
    [Range(0f, 1f)] public float easing = 1f;
    [Tooltip("Seconds. Smooths the extra rotation so head jitter isn't amplified. 0 = off.")]
    [Min(0f)] public float smoothingTime = 0.1f;

    [Header("Prompts")]
    public GameObject prompt;                // "Please turn around"
    [Tooltip("Optional. Shown when the player backs towards a wall. No turn needed, just a warning.")]
    public GameObject backingUpWarning;

    public UnityEvent onResetStarted, onResetCompleted;
    public DataTracker tracker;

    public bool IsResetting { get; private set; }
    public float Progress { get; private set; }   // 0..1, for a progress ring etc.

    Transform rig, head;
    Vector3 prevPos;
    float prevYaw, turned, appliedExtra;

    void Start()
    {
        rig = locationManager.transform;
        head = rig.Find("Camera Offset/Main Camera");
        prevPos = LocationManager.IRLPos;
        prevYaw = LocationManager.IRLRot.y;
        if (prompt) prompt.SetActive(false);
        if (backingUpWarning) backingUpWarning.SetActive(false);
    }

    void Update()
    {
        float dt = Mathf.Max(Time.deltaTime, 1e-5f);
        Vector3 pos = LocationManager.IRLPos;   // real position in the room
        float yaw = LocationManager.IRLRot.y;   // real heading in the room

        if (IsResetting)
        {
            TickReset(yaw, dt);
        }
        else
        {
            Vector3 velocity = (pos - prevPos) / dt;
            Vector3 facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            CheckBoundary(pos, velocity, facing);
        }

        prevPos = pos;
        prevYaw = yaw;
    }

    // ---------------------------------------------------------------- trigger

    void CheckBoundary(Vector3 p, Vector3 velocity, Vector3 facing)
    {
        Vector2 half = LocationManager.playSpace * 0.5f;
        float cosMax = Mathf.Cos(maxFacingAngle * Mathf.Deg2Rad);
        bool trigger = false, backing = false, approaching = false;

        // axis 0 = the two X walls, axis 1 = the two Z walls
        for (int axis = 0; axis < 2; axis++)
        {
            float coord = axis == 0 ? p.x : p.z;
            float h     = (axis == 0 ? half.x : half.y) + LocationManager.freezeZone;   // CHANGED: the freeze zone's outer edge
            if (h - Mathf.Abs(coord) >= boundaryThreshold) continue;    // not near this wall

            float side          = Mathf.Sign(coord);                           // which of the two walls
            float outwardSpeed  = (axis == 0 ? velocity.x : velocity.z) * side; // > 0: moving towards it
            float facingTowards = (axis == 0 ? facing.x : facing.z) * side;     // 1: looking straight at it

            if (outwardSpeed <= 0f) continue;
            approaching = true;
            if (outwardSpeed < minOutwardSpeed) continue;

            if (facingTowards > cosMax) trigger = true;  // walking forwards into the wall
            else backing = true;                          // walking backwards/sideways into it
        }

        if (backingUpWarning)
        {
            if (backing) backingUpWarning.SetActive(true);
            else if (!approaching) backingUpWarning.SetActive(false);
        }

        if (trigger) BeginReset();
    }

    // ---------------------------------------------------------------- reset

    void BeginReset()
    {
        IsResetting = true;
        turned = 0f;
        appliedExtra = 0f;
        Progress = 0f;
        if (backingUpWarning) backingUpWarning.SetActive(false);
        if (prompt) prompt.SetActive(true);
        onResetStarted?.Invoke();
        tracker.TrackStartReset();
    }

    void TickReset(float yaw, float dt)
    {
        // Net physical turn since the reset started (signed, either direction works)
        turned += Mathf.DeltaAngle(prevYaw, yaw);
        float p = Mathf.Clamp01(Mathf.Abs(turned) / physicalTurn);
        Progress = p;

        // How much extra virtual rotation there should be at this point of the turn.
        // Linear = constant gain. Smoothstep = gain eases in and out. Both end at the same total.
        float shape = Mathf.Lerp(p, p * p * (3f - 2f * p), easing);
        float targetExtra = Mathf.Sign(turned) * (virtualTurn - physicalTurn) * shape;

        // Move towards the target smoothly instead of instantly (filters amplified head jitter)
        float k = smoothingTime > 0f ? 1f - Mathf.Exp(-dt / smoothingTime) : 1f;
        float step = (targetExtra - appliedExtra) * k;
        rig.RotateAround(head.position, Vector3.up, step);
        appliedExtra += step;

        // Done when the player has turned far enough and the smoothing has caught up
        if (p >= 1f && Mathf.Abs(targetExtra - appliedExtra) < 0.5f)
        {
            rig.RotateAround(head.position, Vector3.up, targetExtra - appliedExtra); // tiny final correction
            EndReset();
        }
    }

    void EndReset()
    {
        IsResetting = false;
        if (prompt) prompt.SetActive(false);
        onResetCompleted?.Invoke();
        tracker.TrackEndReset();
    }
}