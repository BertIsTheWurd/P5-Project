using UnityEngine;

// The gains: everything that moves the rig (XR Origin) to redirect you, apart from the 2:1 reset (TwoOneTurnReset).
// - Curvature gain and translation gain work with PlaySpaceCurve. Every frame you walk forward inside the play space,
//   PlaySpaceCurve calls Apply with the new ground you covered and how much its curve turns per metre.
// - Rotation gain (optional, off by default) works on its own while you turn your head, as in the earlier version.
//   It has not been tested together with PlaySpaceCurve.
// Put it on the XR Origin, next to LocationManager.
[DefaultExecutionOrder(-50)]   // rotation gain: LateUpdate before WarpedMesh's (default order 0)
public class PosGainCalculator : MonoBehaviour
{
    [Header("Curvature gain (while walking forward)")]
    [Tooltip("Turns the virtual world around you by the curve's curvature as you walk forward (1/r radians per metre, against the turn), so that following PlaySpaceCurve's curve is walking straight in the virtual world. Off: the curve only bends what you see.")]
    public bool curvatureGain = true;

    [Header("Translation gain (while walking forward)")]
    [Tooltip("Metres you move in the virtual world for every metre you walk forward in the play space. 1 = off. People walking straight rarely notice up to about 1.26 (Steinicke et al. 2010).")]
    [Range(1f, 2f)] public float translationGain = 1f;

    [Header("Rotation gain (while turning your head; optional, not tested with PlaySpaceCurve)")]
    public bool rotationGain = false;
    public enum SteeringTarget { Center, Orbit }
    [Tooltip("What rotation gain turns you towards.")]
    public SteeringTarget steeringTarget = SteeringTarget.Center;
    [Tooltip("Physical center of the play space in rig-local coordinates (rig origin by default).")]
    public Vector3 playSpaceCenterLocal = Vector3.zero;
    [Tooltip("Steer-to-orbit radius in meters. Keep well inside the 3.5 x 3.5 m space.")]
    public float orbitRadius = 1.0f;
    public float orbitLookAheadDeg = 60f;
    public float minRotGain = -0.2f;   // turning away from target
    public float maxRotGain = 0.49f;   // turning toward target
    public float rotationGainCapDegPerSec = 30f;
    public float rotationThreshold = 1.5f; // deg/s
    public float distanceThresholdForDampening = 1.25f; // m (center mode only)
    public float bearingThresholdForDampening = 45f;    // deg
    [Range(0f, 1f)] public float smoothingFactor = 0.125f;

    [Header("Read only: this frame's rotation gain, for logging")]
    public float rotationGainDeg;         // candidate from rotation gain
    public float injectedRotationDeg;     // signed rotation actually applied to the rig

    Transform rig, cam;
    Vector3 prevHeading;
    float smoothedRotation;
    bool initialized;

    void Awake()
    {
        rig = transform;
        cam = transform.Find("Camera Offset/Main Camera");
    }

    // Virtual metres per metre walked forward in the room (1 with the gains off). PlaySpaceCurve draws its curve this much
    // larger, so the bend you see matches the turn you walk.
    public float VirtualPerMetre => enabled ? translationGain : 1f;

    // Curvature and translation gain for the new ground you covered walking forward this frame. Called by PlaySpaceCurve.
    // walked: metres along walkDir. curvature: how much the curve turns per metre (+ = right).
    // walkDir: the way you walk, in play space coordinates (rig-local, y = 0).
    // Returns the turn the curvature gain made (radians, + = right), so PlaySpaceCurve can turn walkDir with you.
    public float Apply(float walked, float curvature, Vector3 walkDir)
    {
        if (!enabled) return 0f;   // the component's checkbox switches all gains off
        Vector3 forward = rig.TransformDirection(walkDir);   // the way you walk, in the virtual world

        // Curvature gain: turn the virtual world around your head against the curve's turn, by its curvature for every
        // metre you walk forward. Following the curve then keeps your heading in the virtual world.
        float turn = 0f;
        if (curvatureGain)
        {
            turn = curvature * walked;
            rig.RotateAround(rig.TransformPoint(LocationManager.IRLPos), Vector3.up, -turn * Mathf.Rad2Deg);
        }

        // Translation gain: carry the play space another (translationGain - 1) metres along the way you walk for every
        // metre you walk forward, so you move translationGain metres in the virtual world. Only forward progress counts,
        // so head sway and stepping back are not sped up. Your position in the room does not change.
        if (translationGain != 1f)
            rig.position += (translationGain - 1f) * walked * forward;

        return turn;
    }

    // Rotation gain: while you turn your head, turn the world a little extra so that you turn towards the steering target.
    void LateUpdate()
    {
        rotationGainDeg = 0f;
        injectedRotationDeg = 0f;
        if (!rotationGain || cam == null) { initialized = false; return; }
        float dt = Mathf.Max(Time.deltaTime, 1e-5f);

        Vector3 head = Flat(cam.position);
        Vector3 heading = Heading();
        if (!initialized) { prevHeading = heading; smoothedRotation = 0f; initialized = true; return; }

        // The user's own turn this frame. prevHeading is stored AFTER last frame's rotation,
        // so nothing we injected is read back as the user turning.
        float turnDeg = SignedAngleY(prevHeading, heading);
        bool turning = Mathf.Abs(turnDeg) / dt >= rotationThreshold;

        // Steering target (physical center / orbit point, expressed in world space).
        Vector3 center = Flat(rig.TransformPoint(playSpaceCenterLocal));
        Vector3 target = steeringTarget == SteeringTarget.Center ? center : OrbitTarget(head, heading, center);
        Vector3 toTarget = target - head;
        float steerDir = Mathf.Sign(SignedAngleY(heading, toTarget)); // +1 = target is to the right

        if (turning)
        {
            float gain = turnDeg * steerDir < 0f ? minRotGain : maxRotGain;
            rotationGainDeg = Mathf.Min(Mathf.Abs(turnDeg * gain), rotationGainCapDegPerSec * dt) * Dampening(heading, toTarget);
        }

        // Rotating the rig opposite to steerDir makes the user physically turn toward the target.
        smoothedRotation = Mathf.Lerp(smoothedRotation, -steerDir * rotationGainDeg, smoothingFactor);
        injectedRotationDeg = smoothedRotation;
        if (Mathf.Abs(injectedRotationDeg) > 1e-6f)
            rig.RotateAround(cam.position, Vector3.up, injectedRotationDeg); // pivot at head: no added translation

        prevHeading = Heading();
    }

    // Steer-to-orbit: outside the circle aim for the tangent point nearest the heading,
    // inside it aim for a point on the circle ahead, in the direction the user is already going.
    Vector3 OrbitTarget(Vector3 head, Vector3 heading, Vector3 c)
    {
        Vector3 toUser = head - c;
        float d = LinearAlgebra.Length(toUser);
        Vector3 dir = d > 1e-4f ? toUser / d : heading;

        if (d > orbitRadius)
        {
            float alpha = Mathf.Acos(orbitRadius / d) * Mathf.Rad2Deg;
            Vector3 t1 = c + Quaternion.AngleAxis(alpha, Vector3.up) * dir * orbitRadius;
            Vector3 t2 = c + Quaternion.AngleAxis(-alpha, Vector3.up) * dir * orbitRadius;
            return Mathf.Abs(SignedAngleY(heading, t1 - head)) < Mathf.Abs(SignedAngleY(heading, t2 - head)) ? t1 : t2;
        }

        float sign = LinearAlgebra.Cross(dir, heading).y >= 0f ? 1f : -1f;
        return c + Quaternion.AngleAxis(sign * orbitLookAheadDeg, Vector3.up) * dir * orbitRadius;
    }

    // Ease off when already facing the target, or (center mode) when standing near it.
    float Dampening(Vector3 heading, Vector3 toTarget)
    {
        float k = 1f;
        float bearing = Mathf.Abs(SignedAngleY(heading, toTarget));
        if (bearing < bearingThresholdForDampening)
            k *= Mathf.Sin(Mathf.Deg2Rad * 90f * bearing / bearingThresholdForDampening);

        float dist = LinearAlgebra.Length(toTarget);
        if (steeringTarget == SteeringTarget.Center && dist < distanceThresholdForDampening)
            k *= dist / distanceThresholdForDampening;
        return k;
    }

    Vector3 Heading()
    {
        Vector3 h = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (h.sqrMagnitude < 1e-6f) h = Vector3.ProjectOnPlane(cam.up, Vector3.up); // looking straight down
        return LinearAlgebra.Normalize(h);
    }

    // Signed yaw from a to b in degrees, + = clockwise seen from above (to the right).
    static float SignedAngleY(Vector3 a, Vector3 b) =>
        Mathf.Atan2(LinearAlgebra.Cross(a, b).y, LinearAlgebra.Dot(a, b)) * Mathf.Rad2Deg;

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
 