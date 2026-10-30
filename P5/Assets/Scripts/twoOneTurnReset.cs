using UnityEngine;
using UnityEngine.Events;

/// 2:1 turn reset that uses LocationManager for the player's real-world position.
/// Triggers when the player is within `boundaryThreshold` of a playspace wall and walking towards it.
/// During the reset, every degree the player turns is turned `gain` times in the virtual world.
[DefaultExecutionOrder(100)] // run after LocationManager has updated this frame
public class TwoOneTurnReset : MonoBehaviour
{
    public LocationManager locationManager;
    [Min(0f)] public float boundaryThreshold = 0.5f; // metres from the wall
    [Min(0f)] public float minOutwardSpeed = 0.1f;   // m/s, ignores small head sway
    public float physicalTurn = 180f;
    public float gain = 2f;                           // 180 physical * 2 = 360 virtual
    public GameObject prompt;                         // "Please turn around" UI
    public UnityEvent onResetStarted, onResetCompleted;
    public DataTracker tracker;

    public bool IsResetting { get; private set; }

    Transform rig, head;
    Vector3 prevPos;
    float prevYaw, turned;

    void Start()
    {
        rig = locationManager.transform;
        head = rig.Find("Camera Offset/Main Camera");
        prevPos = LocationManager.IRLPos;
        prevYaw = LocationManager.IRLRot.y;
        if (prompt) prompt.SetActive(false);
    }

    void Update()
    {
        Vector3 pos = LocationManager.IRLPos;   // real position in the room
        float yaw = LocationManager.IRLRot.y;   // real heading in the room

        if (IsResetting)
        {
            float d = Mathf.DeltaAngle(prevYaw, yaw);                     // how much they turned this frame
            rig.RotateAround(head.position, Vector3.up, (gain - 1f) * d); // add the extra virtual turn
            turned += d;
            if (Mathf.Abs(turned) >= physicalTurn) EndReset();
        }
        else if (WalkingIntoWall(pos, (pos - prevPos) / Mathf.Max(Time.deltaTime, 1e-5f)))
        {
            BeginReset();
        }

        prevPos = pos;
        prevYaw = yaw;
    }

    bool WalkingIntoWall(Vector3 p, Vector3 velocity)
    {
        Vector2 half = LocationManager.playSpace * 0.5f;

        // X walls: close to one, and moving towards it?
        if (half.x - Mathf.Abs(p.x) < boundaryThreshold && velocity.x * Mathf.Sign(p.x) > minOutwardSpeed)
            return true;
        // Z walls
        if (half.y - Mathf.Abs(p.z) < boundaryThreshold && velocity.z * Mathf.Sign(p.z) > minOutwardSpeed)
            return true;

        return false;
    }

    void BeginReset()
    {
        IsResetting = true;
        turned = 0f;
        if (prompt) prompt.SetActive(true);
        onResetStarted?.Invoke();
        tracker.TrackStartReset();
    }

    void EndReset()
    {
        IsResetting = false;
        if (prompt) prompt.SetActive(false);
        onResetCompleted?.Invoke();
        tracker.TrackEndReset();
    }
}