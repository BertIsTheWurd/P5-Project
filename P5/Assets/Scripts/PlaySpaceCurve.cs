using UnityEngine;

// Reshapes WarpCalculator's base curve every frame from where the player is in the play space.
//   l1: a ray from the player along the direction they are walking, re-aimed every stepSize metres.
//   l2: the wall l1 hits. The curve bends into the larger of the two angles l1 makes with l2
//       (the way the walk already leans), faded in with smootherstep from S to C2:
//       S is the play space centre, C2 is c2Distance from I along l1. Past C2 it is the full tangent arc.
// NEW: re-aiming l1 makes the curve and the warp's direction jump. That jump is undone at a set speed
//      (SPEED: turnSpeed, lengthSpeed); apart from it, the curve still follows the profile above.
// Outside the play space (the curve-freezing zone) the curve keeps its last shape.
// Beyond that zone, TwoOneTurnReset takes over.
[DefaultExecutionOrder(-50)] // after LocationManager (-100), before WarpCalculator and WarpedMesh use the curve
public class PlaySpaceCurve : MonoBehaviour
{
    public LocationManager locationManager;
    public WarpCalculator warp;

    [Tooltip("Metres the player walks before l1 is re-aimed along their walking direction.")]
    [SerializeField, Min(0.05f)] float stepSize = 0.5f;
    [Tooltip("C2: distance from the wall, measured along l1, where the curve reaches its full bend.")]
    [SerializeField, Min(0.01f)] float c2Distance = 1f;
    // SPEED: speeds instead of smoothingTime, so a big change takes longer instead of moving faster
    [Tooltip("Degrees per second. How fast the curve's bend and the warp's direction move to their new values when l1 is re-aimed. 0 = off, they jump.")]
    [SerializeField, Min(0f)] float turnSpeed = 60f;
    [Tooltip("Metres per second. How fast the curve's length moves to its new value when l1 is re-aimed. 0 = off, it jumps.")]
    [SerializeField, Min(0f)] float lengthSpeed = 1.5f;

    const float MinArc = 1e-3f;       // radians: below this the curve counts as straight
    const float MinDistance = 0.05f;  // metres: keeps the curve finite when the player is right at the wall

    Transform rig;
    bool started, hasL1, wasOutside;
    Vector3 lastStepPos, walkDir;     // play space coordinates (rig-local, y = 0)
    int wallAxis;                     // the wall l1 hits: 0 = an x wall (x = ±half.x), 1 = a z wall (z = ±half.y)
    float corner;                     // θ, the angle between l1 and l2
    float side = 1f;                  // +1 = the curve bends right, -1 = left
    Vector3 lastP, lastI;             // for the gizmo
    bool newL1;                       // NEW: l1 was re-aimed this frame
    float curveBend, curveLength = 1f;   // NEW: the curve as it is shown: signed arc angle (+ = right, radians) and length L
    float bendJump, lengthJump;       // NEW: what is left of the last jump, fading out
    Vector3 frameDir;                 // NEW: the warp's direction as it is shown (play space), turning towards walkDir

    void Start()
    {
        if (locationManager == null) locationManager = GetComponent<LocationManager>();
        if (warp == null) warp = GetComponent<WarpCalculator>();
        rig = locationManager.transform;
        SetStraight(1f);              // no walking direction yet: no bend
    }

    void Update()
    {
        Vector3 p = Flat(LocationManager.IRLPos);
        Vector2 half = LocationManager.playSpace * 0.5f;
        bool inside = Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.z) <= half.y;

        if (!started) { lastStepPos = p; started = true; }
        if (!inside) wasOutside = true;
        else if (wasOutside) { wasOutside = false; hasL1 = false; lastStepPos = p; }   // back in: wait for a fresh step

        // Re-aim l1 every time the player has walked stepSize inside the play space
        if (inside && (p - lastStepPos).sqrMagnitude >= stepSize * stepSize)
        {
            walkDir = (p - lastStepPos).normalized;
            lastStepPos = p;
            // NEW: the first l1 (at the start, or back in from the freeze zone) sets the warp's direction at once.
            // After a 2:1 reset you walk back the other way, so walkDir has turned about 180°. With 8 perspectives
            // the warp looks the same every 45°, so that jump barely shows, while turning through 180° makes the world wobble.
            if (!hasL1) frameDir = walkDir;
            CastL1(p, half);
        }

        // The warp's frame follows the walking direction
        if (walkDir != Vector3.zero)
        {
            // NEW: it turns towards walkDir around the vertical axis (SPEED: at turnSpeed), like the curve's bend.
            // While the curve is frozen it holds still in the play space, like the curve
            // (with the tight curve at the wall, turning it moves the world a lot).
            if (inside && hasL1)
                frameDir = Quaternion.RotateTowards(Quaternion.LookRotation(frameDir), Quaternion.LookRotation(walkDir), MaxStep(turnSpeed)) * Vector3.forward;
            warp.walkDirection = rig.TransformDirection(frameDir);   // CHANGED: frameDir instead of walkDir
        }

        // Reshape only inside the play space; otherwise the curve keeps its last shape
        if (inside && hasL1) ShapeCurve(p, half);
    }

    // Finds l2 (the wall l1 hits), the angle θ between them, and the side to bend towards
    void CastL1(Vector3 p, Vector2 half)
    {
        wallAxis = DistanceToWall(p.x, walkDir.x, half.x) <= DistanceToWall(p.z, walkDir.z, half.y) ? 0 : 1;

        // Of the two angles l1 makes with l2 at I, bend into the larger one:
        // that is the wall direction the walk already leans towards.
        Vector3 along = wallAxis == 0 ? Vector3.forward : Vector3.right;
        float lean = Vector3.Dot(walkDir, along);
        if (Mathf.Abs(lean) > 1e-3f)   // walking straight at the wall: keep the previous side
            side = Mathf.Sign(Vector3.Cross(walkDir, along * Mathf.Sign(lean)).y);
        corner = Mathf.Acos(Mathf.Clamp01(Mathf.Abs(lean)));
        hasL1 = true;
        newL1 = true;                  // NEW
    }

    // The smootherstep fade-in from bezier-fade-in-profiles. Its curve is a circular arc with
    // radius d / (κ tan(θ/2)) and angle φ, which is exactly what WarpCalculator already builds.
    void ShapeCurve(Vector3 p, Vector2 half)
    {
        float d = Mathf.Max(wallAxis == 0 ? DistanceToWall(p.x, walkDir.x, half.x)
                                          : DistanceToWall(p.z, walkDir.z, half.y), MinDistance);   // d = |IP1|
        lastP = p;
        lastI = p + d * walkDir;                                   // I, where l1 meets l2
        float d0 = lastI.magnitude;                                // d0 = |IS|, S = the play space centre
        float t = Mathf.Clamp01((d0 - d) / Mathf.Max(d0 - c2Distance, 1e-3f));   // 0 at S, 1 at C2
        float kappa = Mathf.Min(1f, t * t * t * (t * (6f * t - 15f) + 10f));   // smootherstep κ(t)
        // CHANGED: Min(1, ...). Just before C2, float rounding can make κ 1.0000001, and √(1 - κ) below is then NaN

        float tanHalf = Mathf.Tan(corner / 2f);
        if (kappa * tanHalf < MinArc) { ShowCurve(0f, d); return; }   // CHANGED: straight, length d
        float phi = corner - 2f * Mathf.Asin(Mathf.Min(1f, Mathf.Sin(corner / 2f) * Mathf.Sqrt(1f - kappa)));   // φ(t)
        ShowCurve(side * phi, d / (kappa * tanHalf) * phi);            // CHANGED: the arc as its signed angle and length L = r φ
    }

    // NEW: shows the target arc, except that the jump re-aiming l1 makes is undone at a set speed (SPEED).
    // It works on the arc's signed angle and length rather than on the control points, so every curve
    // in between is still an arc (left <-> right passes through straight), and L stays the curve's real length.
    void ShowCurve(float targetBend, float targetLength)
    {
        if (newL1)   // l1 was just re-aimed: keep the jump it makes, so it can fade out
        {
            bendJump = curveBend - targetBend;
            lengthJump = curveLength - targetLength;
            newL1 = false;
        }
        // SPEED: the jump shrinks by a set amount per second, not by a set share of itself,
        // so every change moves at the same speed, however big it is
        bendJump = Mathf.MoveTowards(bendJump, 0f, MaxStep(turnSpeed * Mathf.Deg2Rad));
        lengthJump = Mathf.MoveTowards(lengthJump, 0f, MaxStep(lengthSpeed));
        // never bends more, or gets shorter, than l1 can ask for
        curveBend = Mathf.Clamp(targetBend + bendJump, -Mathf.PI / 2f, Mathf.PI / 2f);
        curveLength = Mathf.Max(targetLength + lengthJump, MinDistance);

        float arc = Mathf.Abs(curveBend);
        if (arc < MinArc) SetStraight(curveLength);
        else warp.SetCurve(curveLength / arc, arc, Mathf.Sign(curveBend));
    }

    // SPEED (replaces Fade): how far something moving at this speed gets this frame. 0 = off: all the way at once.
    static float MaxStep(float speed) => speed > 0f ? speed * Time.deltaTime : float.PositiveInfinity;

    void SetStraight(float length) => warp.SetCurve(length / MinArc, MinArc, side);

    // Distance along l1 to the wall at ±halfSize it is heading for, on one axis
    static float DistanceToWall(float coord, float dir, float halfSize) =>
        dir > 1e-6f ? (halfSize - coord) / dir : dir < -1e-6f ? (-halfSize - coord) / dir : float.PositiveInfinity;

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // l1 from the player to I (white), I (red) and C2 (magenta), on the play space floor
    void OnDrawGizmos()
    {
        if (!hasL1 || rig == null) return;
        Gizmos.color = Color.white;
        Gizmos.DrawLine(rig.TransformPoint(lastP), rig.TransformPoint(lastI));
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(rig.TransformPoint(lastI), 0.05f);
        Gizmos.color = Color.magenta;
        Gizmos.DrawSphere(rig.TransformPoint(lastI - c2Distance * walkDir), 0.05f);
    }
}
 