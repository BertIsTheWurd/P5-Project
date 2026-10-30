using UnityEngine;

// Reshapes WarpCalculator's base curve every frame from where the player is in the play space.
//   l1: a ray from the player along the direction they are walking, re-aimed every stepSize metres.
//   l2: the wall l1 hits. The curve bends into the larger of the two angles l1 makes with l2
//       (the way the walk already leans), faded in with smootherstep from S to C2:
//       S is the play space centre, C2 is c2Distance from I along l1. Past C2 it is the full tangent arc.
// NEW: the curve and the warp's direction follow that profile, but (PER METRE) they change by at most a set
//      amount for every metre you walk forward (bendPerMetre, lengthPerMetre). So the curve only reshapes
//      while you walk: standing still or looking around changes nothing, and re-aiming l1 makes no jump.
//      (Keep stepSize around 0.5: turning your head moves your eyes 10-20 cm, which a much smaller step reads as walking.)
// Outside the play space (the curve-freezing zone) the curve keeps its last shape.
// Beyond that zone, TwoOneTurnReset takes over.
[DefaultExecutionOrder(-50)] // after LocationManager (-100), before WarpCalculator and WarpedMesh use the curve
public class PlaySpaceCurve : MonoBehaviour
{
    public LocationManager locationManager;
    public WarpCalculator warp;

    [Tooltip("Metres the player walks before l1 is re-aimed along their walking direction.")]
    [SerializeField, Min(0.05f)] float stepSize = 0.5f;
    // FIX (tooltip): C2 has to lie between S and the wall, or there is no fade-in at all
    [Tooltip("C2: distance from the wall, measured along l1, where the curve reaches its full bend. Keep it under half the play space (1.75 m for 3.5 m): further out, C2 is behind S, and the curve snaps to its full bend as you cross the middle.")]
    [SerializeField, Min(0.01f)] float c2Distance = 1f;
    // PER METRE: limits per metre walked instead of speeds per second, so the curve only changes while you walk
    // FIX: the defaults were below how fast the profile itself changes, so the curve fell behind it and never became
    // the tangent arc past C2. The profile changes fastest when you walk straight out from the middle at a wall
    // (CHANGED: these numbers depend on C2): with a 3.5 m play space it bends by up to about 185°/m with C2 at 1 m,
    // and 280°/m with C2 at 1.25 m, where the fade-in is only 0.5 m long. Its length changes by up to 2 or 2.7 m
    // per metre walked. Above those, the limits only slow down real jumps (re-aiming l1, snaps).
    [Tooltip("Degrees per metre walked. The most the curve's bend and the warp's direction may change for every metre you walk forward. The curve falls behind the profile below about 185 with C2 at 1 m, or 280 with C2 at 1.25 m (3.5 m play space). 0 = off, they follow at once.")]
    [SerializeField, Min(0f)] float bendPerMetre = 180f;   // FIX: was 45
    [Tooltip("Metres per metre walked. The most the curve's length may change for every metre you walk forward. The curve falls behind the profile below about 2 with C2 at 1 m, or 2.7 with C2 at 1.25 m. 0 = off, it follows at once.")]
    [SerializeField, Min(0f)] float lengthPerMetre = 3f;   // FIX: was 1
    [Tooltip("Degrees. Walking within this angle of straight at a wall keeps the side the curve already bends to, so sway can't flip it back and forth. 0 = off.")]
    [SerializeField, Range(0f, 45f)] float sideDeadZone = 10f;   // FIX: new

    const float MinArc = 1e-3f;       // radians: below this the curve counts as straight
    const float MinDistance = 0.05f;  // metres: keeps the curve finite when the player is right at the wall

    Transform rig;
    bool started, hasL1, wasOutside;
    Vector3 lastStepPos, walkDir;     // play space coordinates (rig-local, y = 0)
    int wallAxis;                     // the wall l1 hits: 0 = an x wall (x = ±half.x), 1 = a z wall (z = ±half.y)
    float corner;                     // θ, the turn at the corner: cos θ = u1 · u2 (GUIDE wording)
    float side = 1f;                  // +1 = the curve bends right, -1 = left
    Vector3 lastP, lastI;             // for the gizmo
    float curveBend, curveLength = 1f;   // NEW: the curve as it is shown: signed arc angle (+ = right, radians) and length L
    Vector3 frameDir;                 // NEW: the warp's direction as it is shown (play space), turning towards walkDir
    float furthest, walked;           // PER METRE: how far along l1 you have got since it was aimed, and the new ground covered this frame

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
            furthest = 0f;                    // PER METRE: the new l1 starts here
            // NEW: the first l1 (at the start, or back in from the freeze zone) sets the warp's direction at once.
            // After a 2:1 reset you walk back the other way, so walkDir has turned about 180°. With 8 perspectives
            // the warp looks the same every 45°, so that jump barely shows, while turning through 180° makes the world wobble.
            if (!hasL1) frameDir = walkDir;
            CastL1(p, half);
        }

        // PER METRE: new ground covered along l1 this frame. Only getting further than before counts,
        // so head sway and looking around, which move the head back and forth, change nothing.
        float along = Vector3.Dot(p - lastStepPos, walkDir);
        walked = Mathf.Max(0f, along - furthest);
        furthest = Mathf.Max(furthest, along);

        // The warp's frame follows the walking direction
        if (walkDir != Vector3.zero)
        {
            // NEW: it turns towards walkDir around the vertical axis (PER METRE: by bendPerMetre), like the curve's bend.
            // While the curve is frozen it holds still in the play space, like the curve
            // (with the tight curve at the wall, turning it moves the world a lot).
            if (inside && hasL1)
            {
                // FIX: the warp looks the same every 45° (360° / its 8 perspectives). So first move frameDir by whole 45° steps
                // to the copy nearest walkDir, which changes nothing you can see, and then turn only the rest (at most 22.5°).
                // Before, it turned all the way round: after you turned around, it took up to a metre of walking (at 180°/m) to line up with l1,
                // and until then the curve pointed away from where you were walking.
                float symmetry = 360f / Mathf.Max(1, warp.perspectiveDirections.Length);
                frameDir = Quaternion.AngleAxis(Mathf.Round(Vector3.SignedAngle(frameDir, walkDir, Vector3.up) / symmetry) * symmetry, Vector3.up) * frameDir;
                frameDir = Quaternion.RotateTowards(Quaternion.LookRotation(frameDir), Quaternion.LookRotation(walkDir), MaxStep(bendPerMetre)) * Vector3.forward;
            }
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
        float leanSide = Mathf.Sign(Vector3.Cross(walkDir, along * Mathf.Sign(lean)).y);   // GUIDE: the side the walk leans towards
        // walking (FIX: within sideDeadZone of) straight at the wall: keep the previous side
        if (Mathf.Abs(lean) > Mathf.Max(1e-3f, Mathf.Sin(sideDeadZone * Mathf.Deg2Rad)))
            side = leanSide;                                                                // GUIDE: same value as before
        corner = Mathf.Acos(Mathf.Clamp01(Mathf.Abs(lean)));   // θ for turning to the side the walk leans towards
        // GUIDE: cos θ = u1 · u2, with u2 the wall direction on the side the curve bends to. When the dead zone keeps
        // the other side, that is the larger turn, 180° minus the angle above. Otherwise the arc would stop short of
        // the wall's direction and never become the tangent arc.
        if (side != leanSide) corner = Mathf.PI - corner;
        hasL1 = true;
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

    // NEW: shows the target arc. PER METRE: the shown arc moves towards it by at most bendPerMetre and
    // lengthPerMetre for every metre walked, for every change (the profile as well as a re-aimed l1),
    // so a big change takes more walking instead of moving faster.
    // It works on the arc's signed angle and length rather than on the control points, so every curve
    // in between is still an arc (left <-> right passes through straight), and L stays the curve's real length.
    void ShowCurve(float targetBend, float targetLength)
    {
        curveBend = Mathf.MoveTowards(curveBend, targetBend, MaxStep(bendPerMetre * Mathf.Deg2Rad));
        curveLength = Mathf.MoveTowards(curveLength, targetLength, MaxStep(lengthPerMetre));

        float arc = Mathf.Abs(curveBend);
        if (arc < MinArc) SetStraight(curveLength);
        else warp.SetCurve(curveLength / arc, arc, Mathf.Sign(curveBend));
    }

    // PER METRE (replaces the speeds): the most that may change this frame, at this rate per metre walked. 0 = off: all of it.
    float MaxStep(float perMetre) => perMetre > 0f ? perMetre * walked : float.PositiveInfinity;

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
 