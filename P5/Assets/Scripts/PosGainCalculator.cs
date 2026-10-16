using UnityEngine;

// Single owner of all rig (XR Origin) movement: warp path correction + optional
// rotation / translation / curvature gains. Every method adds to ONE rig shift and
// ONE rig rotation that are applied once per frame, so they can't overwrite each other.
//
// Runs before WarpedMesh (default order 0), so the warp is always built from this
// frame's final rig pose. Without this, Unity may warp first and move the rig after,
// which shows up as a one-frame wobble.
[DefaultExecutionOrder(-50)]
public class PosGainCalculator : MonoBehaviour
{
    public enum SteeringTarget { Center, Orbit }
    public enum TranslationGainMode { Constant, Adaptive }

    [Header("Methods (toggle individually)")]
    [Tooltip("The original warp-based correction: physical step length is re-applied along the direction to the warp curve's end b(1).")]
    public bool warpPathCorrection = true;
    public bool rotationGain = false;
    public bool translationGain = false;
    public bool curvatureGain = false;

    [Header("Steering target (used by rotation, curvature and adaptive translation)")]
    public SteeringTarget steeringTarget = SteeringTarget.Center;
    [Tooltip("Physical center of the play space in rig-local coordinates (rig origin by default).")]
    public Vector3 playSpaceCenterLocal = Vector3.zero;
    [Tooltip("Steer-to-orbit radius in meters. Keep well inside the 3.5 x 3.5 m space.")]
    public float orbitRadius = 1.0f;
    public float orbitLookAheadDeg = 60f;

    [Header("Rotation gain (while turning)")]
    public float minRotGain = -0.2f;   // turning away from target
    public float maxRotGain = 0.49f;   // turning toward target
    public float rotationGainCapDegPerSec = 30f;
    public float rotationThreshold = 1.5f; // deg/s

    [Header("Translation gain (while walking)")]
    public TranslationGainMode translationMode = TranslationGainMode.Constant;
    [Tooltip("Constant mode. 1 = no gain. Steinicke et al. 2010 thresholds ≈ 0.86–1.26.")]
    public float constantTranslationGain = 1.2f;
    public float minTranslationGain = 0.86f; // adaptive: walking toward target
    public float maxTranslationGain = 1.26f; // adaptive: walking away from target

    [Header("Curvature gain (while walking)")]
    public float curvatureRadius = 7.5f;
    public float curvatureGainCapDegPerSec = 15f;
    [Tooltip("Only add curvature when the steering target is on the side the warp already bends toward, so curvature never cancels the warp.")]
    public bool onlyAlongWarpBend = true;
    [Tooltip("+1 if the warp bends the path to the user's right (current WarpCalculator), -1 if left.")]
    public int warpBendSign = 1;

    [Header("Shared")]
    public float movementThreshold = 0.2f;              // m/s
    public float distanceThresholdForDampening = 1.25f; // m (center mode only)
    public float bearingThresholdForDampening = 45f;    // deg
    [Range(0f, 1f)] public float smoothingFactor = 0.125f;

    [Header("Read only: this frame's injections, for logging")]
    public Vector3 warpCorrectionShift;   // rig shift from warp path correction
    public Vector3 translationGainShift;  // rig shift from translation gain
    public float rotationGainDeg;         // candidate from rotation gain
    public float curvatureGainDeg;        // candidate from curvature gain
    public float injectedRotationDeg;     // signed rotation actually applied to the rig

    Transform rig, cam;
    WarpCalculator warp;
    Vector3 prevHeadPos, prevHeading;
    float smoothedRotation;
    bool initialized;

    void Start()
    {
        rig = transform;
        warp = GetComponent<WarpCalculator>();
        cam = transform.Find("Camera Offset/Main Camera");
    }

    void LateUpdate()
    {
        if (cam == null) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-5f);

        Vector3 head = Flat(cam.position);
        Vector3 heading = Heading();

        if (!initialized) { prevHeadPos = head; prevHeading = heading; initialized = true; return; }

        // The user's own motion this frame. prev* is stored AFTER last frame's
        // injection, so nothing we injected is read back as user movement.
        Vector3 physDelta = head - prevHeadPos;
        float physDist = LinearAlgebra.Length(physDelta);
        float turnDeg = SignedAngleY(prevHeading, heading);
        bool walking = physDist / dt >= movementThreshold;
        bool turning = Mathf.Abs(turnDeg) / dt >= rotationThreshold;

        // Steering target (physical center / orbit point, expressed in world space).
        Vector3 center = Flat(rig.TransformPoint(playSpaceCenterLocal));
        Vector3 target = steeringTarget == SteeringTarget.Center ? center : OrbitTarget(head, heading, center);
        Vector3 toTarget = target - head;
        float steerDir = Mathf.Sign(SignedAngleY(heading, toTarget)); // +1 = target is to the right
        float dampen = Dampening(heading, toTarget);

        // ---------- Translation: one combined virtual displacement ----------
        Vector3 virtualDelta = physDelta;

        if (warpPathCorrection)
        {
            Vector3 dir = LinearAlgebra.Normalize(Flat(WarpCurveEndWorld()) - prevHeadPos);
            virtualDelta = dir * physDist;
        }
        warpCorrectionShift = virtualDelta - physDelta;

        translationGainShift = Vector3.zero;
        if (translationGain && walking)
        {
            float g = constantTranslationGain;
            if (translationMode == TranslationGainMode.Adaptive)
            {
                // cos = +1 walking straight at the target, -1 straight away from it
                float cos = LinearAlgebra.Dot(LinearAlgebra.Normalize(physDelta), LinearAlgebra.Normalize(toTarget));
                g = Mathf.Lerp(maxTranslationGain, minTranslationGain, (cos + 1f) * 0.5f);
            }
            translationGainShift = virtualDelta * (g - 1f);
            virtualDelta += translationGainShift;
        }

        // ---------- Rotation: rotation gain and curvature gain ----------
        rotationGainDeg = 0f;
        if (rotationGain && turning)
        {
            float gain = turnDeg * steerDir < 0f ? minRotGain : maxRotGain;
            rotationGainDeg = Mathf.Min(Mathf.Abs(turnDeg * gain), rotationGainCapDegPerSec * dt) * dampen;
        }

        curvatureGainDeg = 0f;
        bool curvatureAllowed = !onlyAlongWarpBend || (int)steerDir == warpBendSign;
        if (curvatureGain && walking && curvatureAllowed)
        {
            curvatureGainDeg = Mathf.Min(Mathf.Rad2Deg * (physDist / curvatureRadius),
                                         curvatureGainCapDegPerSec * dt) * dampen;
        }

        // Standard RDW-toolkit rule: the larger of the two, not the sum.
        // Rotating the rig opposite to steerDir makes the user physically turn toward the target.
        float rawRotation = -steerDir * Mathf.Max(rotationGainDeg, curvatureGainDeg);
        smoothedRotation = Mathf.Lerp(smoothedRotation, rawRotation, smoothingFactor);
        injectedRotationDeg = smoothedRotation;

        // ---------- Apply once ----------
        rig.position += virtualDelta - physDelta;
        if (Mathf.Abs(injectedRotationDeg) > 1e-6f)
            rig.RotateAround(cam.position, Vector3.up, injectedRotationDeg); // pivot at head: no added translation

        prevHeadPos = Flat(cam.position);
        prevHeading = Heading();
    }

    // b(1) of the base warp curve in world space, in the same level frame WarpedMesh uses.
    Vector3 WarpCurveEndWorld()
    {
        Quaternion level = Quaternion.LookRotation(Heading(), Vector3.up);
        Matrix4x4 levelToWorld = Matrix4x4.TRS(cam.position, level, new Vector3(1f, 1f, -1f));
        return levelToWorld.MultiplyPoint3x4(warp.CurveEnd);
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