using UnityEngine;

// Reshapes WarpCalculator's base curve every frame from where the player is in the play space.
//   l1: a ray from the player along the direction they are walking, measured again every step (StepLength).
//   l2: the wall l1 hits. The curve bends into the larger of the two angles l1 makes with l2
//       (the way the walk already leans), faded in with smootherstep from S to C2:
//       S is the play space centre, C2 is c2Distance from I along l1. Past C2 it is the full tangent arc.
// CHANGED: built with bezier-smootherstep-guide (Summary): steps 1-3 give θ, d and φ (CastL1, ShapeCurve), and
//      steps 4-6 give σ, η, T2 and the four control points B0..B3 (ControlPoints).
// SPEED (replaces turnPerMetre): those are where the curve is heading, and the curve itself moves there over time,
//      so it never jumps from one shape or direction to the next:
//      - its direction turns around you towards the way you walk, at turnSpeed (degrees per second), and
//      - at the same time its control points B1..B3 move to the guide's for that direction, at pointSpeed (metres per second).
//      B0 stays at you. When the new curve bends the other way, the curve first straightens, then bends the other way.
//      It keeps moving until it gets there, also when you stand still.
//      (Keep stepSize around 0.5: turning your head moves your eyes 10-20 cm, which a much smaller step reads as walking.)
// STEP: the step is not constant: it grows with the curve's curvature, from stepSize where the curve is straight
//      to twice stepSize where the curvature reaches 1 / c2Distance (a right-angle turn at C2) and beyond (StepLength).
// NEW (curvatureGain): as you walk forward, the virtual world turns around your head by the curve's curvature
//      (1/r radians per metre, against the turn). Following the curve then keeps your heading in the virtual world,
//      so there you walk in a straight line.
// Outside the play space (the curve-freezing zone) the curve keeps its last shape.
// Beyond that zone, TwoOneTurnReset takes over.
[DefaultExecutionOrder(-50)] // after LocationManager (-100), before WarpCalculator and WarpedMesh use the curve
public class PlaySpaceCurve : MonoBehaviour
{
    public LocationManager locationManager;
    public WarpCalculator warp;

    [Tooltip("Metres the player walks before their walking direction is measured again, where the curve is straight. It grows with the curve's curvature, up to twice this. The curve then turns towards the new direction.")]
    [SerializeField, Min(0.05f)] float stepSize = 0.5f;
    // FIX (tooltip): C2 has to lie between S and the wall, or there is no fade-in at all
    [Tooltip("C2: distance from the wall, measured along l1, where the curve reaches its full bend. Keep it under half the play space (1.75 m for 3.5 m): further out, C2 is behind S, and the curve snaps to its full bend as you cross the middle.")]
    [SerializeField, Min(0.01f)] float c2Distance = 1f;
    // SPEED: these two replace turnPerMetre
    [Tooltip("Degrees per second. How fast the curve turns around you towards the way you are walking. 0 = at once.")]
    [SerializeField, Min(0f)] float turnSpeed = 90f;
    [Tooltip("Metres per second. How fast the curve's control points move to where the guide puts them. They all arrive together: the one with the furthest to go moves at this speed. 0 = at once.")]
    [SerializeField, Min(0f)] float pointSpeed = 2f;
    [Tooltip("Degrees. While l1 is within this angle of straight at a wall, the curve keeps the side it already bends to. 0 = off.")]
    [SerializeField, Range(0f, 45f)] float sideDeadZone = 10f;   // FIX: new
    [Tooltip("Curvature gain: turns the virtual world around you by the curve's curvature as you walk forward (1/r radians per metre, against the turn), so that following the curve is walking straight in the virtual world. Off: the curve only bends what you see.")]
    [SerializeField] bool curvatureGain = true;   // NEW

    const float MinArc = 1e-3f;       // radians: below this the curve counts as straight
    const float MinDistance = 0.05f;  // metres: keeps the curve finite when the player is right at the wall

    Transform rig;
    bool started, hasL1, wasOutside;
    Vector3 lastStepPos, walkDir;     // play space coordinates (rig-local, y = 0). walkDir is the way you walk, measured every step
    int wallAxis;                     // the wall l1 hits: 0 = an x wall (x = ±half.x), 1 = a z wall (z = ±half.y)
    float corner;                     // θ, the turn at the corner: cos θ = u1 · u2 (GUIDE wording)
    float side = 1f;                  // +1 = the curve bends right, -1 = left
    Vector3 lastP, lastI;             // for the gizmo
    // SPEED: the curve as it is shown: its control points B1..B3 in the warp's level frame (B0 is you, at the origin)
    Vector3 shownB1, shownB2, shownB3;
    Vector3 frameDir;                 // NEW: the warp's direction (play space), the curve's. It turns towards walkDir
    float furthest, walked;           // PER METRE: how far along walkDir you have got since it was measured, and the new ground covered this frame
    float curvature;                  // NEW: how much the curve as shown turns per metre (1/r for the guide's arc), + = it bends right (for the curvature gain, and STEP: the step length)

    void Start()
    {
        if (locationManager == null) locationManager = GetComponent<LocationManager>();
        if (warp == null) warp = GetComponent<WarpCalculator>();
        rig = locationManager.transform;
        GuideCurve(Mathf.PI / 2f, 0f, 1f, out shownB1, out shownB2, out shownB3);   // SPEED: no walking direction yet: straight, 1 m
        ApplyCurve();
    }

    void Update()
    {
        Vector3 p = Flat(LocationManager.IRLPos);
        Vector2 half = LocationManager.playSpace * 0.5f;
        bool inside = Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.z) <= half.y;

        if (!started) { lastStepPos = p; started = true; }
        if (!inside) wasOutside = true;
        else if (wasOutside) { wasOutside = false; hasL1 = false; lastStepPos = p; }   // back in: wait for a fresh step

        // PER METRE: new ground covered along walkDir this frame. Only getting further than before counts,
        // so head sway and looking around, which move the head back and forth, change nothing.
        // CHANGED: moved up from below the re-aim, so the step on the frame where walkDir is measured counts too.
        float along = Vector3.Dot(p - lastStepPos, walkDir);
        walked = Mathf.Max(0f, along - furthest);
        furthest = Mathf.Max(furthest, along);

        // NEW (curvature gain): turn the virtual world around your head against the curve's turn, by its curvature for
        // every metre you walk forward. Not while the curve is frozen, so it never runs during the 2:1 reset.
        if (curvatureGain && inside && hasL1 && walked > 0f)
            rig.RotateAround(rig.TransformPoint(LocationManager.IRLPos), Vector3.up, -curvature * walked * Mathf.Rad2Deg);

        // measure the walking direction every time the player has walked a step inside the play space
        // STEP: the step grows with the curve's curvature (StepLength)
        float step = StepLength();
        if (inside && (p - lastStepPos).sqrMagnitude >= step * step)
        {
            walkDir = (p - lastStepPos).normalized;
            lastStepPos = p;
            furthest = 0f;                    // PER METRE: the new walkDir starts here
            if (frameDir == Vector3.zero) frameDir = walkDir;   // the very first direction
            hasL1 = true;
        }

        // ROTATE: the curve turns around you towards the way you walk. SPEED: at turnSpeed
        if (walkDir != Vector3.zero)
        {
            // While the curve is frozen it holds still in the play space, like the curve
            // (with the tight curve at the wall, turning it moves the world a lot).
            // SPEED: no more 45° jumps: the curve turns all the way, the short way round.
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
        float leanSide = Mathf.Sign(Vector3.Cross(walkDir, along * Mathf.Sign(lean)).y);   // GUIDE: the side l1 leans towards
        // l1 (FIX: within sideDeadZone of) straight at the wall: keep the previous side
        if (Mathf.Abs(lean) > Mathf.Max(1e-3f, Mathf.Sin(sideDeadZone * Mathf.Deg2Rad)))
            side = leanSide;                                                                // GUIDE: same value as before
        // GUIDE: u1 = walkDir, and u2 runs along l2 away from I, towards the side the curve bends to.
        // When the dead zone keeps the other side, that is the larger turn.
        Vector3 u2 = side == leanSide ? along * Mathf.Sign(lean) : -along * Mathf.Sign(lean);
        corner = Mathf.Atan2(Mathf.Abs(walkDir.x * u2.z - walkDir.z * u2.x), Vector3.Dot(walkDir, u2));   // CHANGED: GUIDE step 1, θ = atan2(|u1 × u2|, u1 · u2)
    }

    // The smootherstep fade-in (GUIDE steps 2 and 3): d, κ and φ for where you are on l1.
    // SPEED: worked out every frame, along the way you walk, and the curve as shown moves towards it.
    void ShapeCurve(Vector3 p, Vector2 half)
    {
        CastL1(p, half);
        float d = Mathf.Max(wallAxis == 0 ? DistanceToWall(p.x, walkDir.x, half.x)
                                          : DistanceToWall(p.z, walkDir.z, half.y), MinDistance);   // d = |IP1|
        lastP = p;
        lastI = p + d * walkDir;                                   // I, where l1 meets l2
        float d0 = lastI.magnitude;                                // d0 = |IS|, S = the play space centre
        // GUIDE step 2: t comes from where you are, so d = d0 - t (d0 - d2) is the d measured above (d2 = c2Distance)
        float t = Mathf.Clamp01((d0 - d) / Mathf.Max(d0 - c2Distance, 1e-3f));   // 0 at S, 1 at C2
        float kappa = Mathf.Min(1f, t * t * t * (t * (6f * t - 15f) + 10f));   // smootherstep κ(t), clamped to [0, 1]
        // CHANGED: Min(1, ...). Just before C2, float rounding can make κ 1.0000001, and √(1 - κ) below is then NaN
        float phi = corner - 2f * Mathf.Asin(Mathf.Min(1f, Mathf.Sin(corner / 2f) * Mathf.Sqrt(1f - kappa)));   // GUIDE step 3: φ

        // SPEED (replaces the blend): the guide's control points for this curve (steps 4-6) are where the curve is heading.
        // If it bends the other way than the curve as shown, the curve heads for straight first. (Going straight across,
        // the end of a tight curve would shrink to a point on the way, because the wall runs both ways from I.)
        float bend = side * phi;
        if (pointSpeed > 0f && bend * curvature < 0f) bend = 0f;
        GuideCurve(corner, bend, d, out Vector3 b1, out Vector3 b2, out Vector3 b3);

        // SPEED: the control points as shown move in a straight line towards those, and all arrive together:
        // the one with the furthest to go moves at pointSpeed, the others keep in step with it.
        float gap = Mathf.Max((b1 - shownB1).magnitude, Mathf.Max((b2 - shownB2).magnitude, (b3 - shownB3).magnitude));
        float move = gap > 0f ? Mathf.Min(1f, MaxStep(pointSpeed) / gap) : 1f;
        shownB1 = Vector3.Lerp(shownB1, b1, move);
        shownB2 = Vector3.Lerp(shownB2, b2, move);
        shownB3 = Vector3.Lerp(shownB3, b3, move);
        ApplyCurve();
    }

    // SPEED (replaces the per-metre rate): the most that may change this frame, at this speed per second. 0 = off: all of it.
    float MaxStep(float perSecond) => perSecond > 0f ? perSecond * Time.deltaTime : float.PositiveInfinity;

    // STEP: how far you walk before the walking direction is measured again. It reads the curvature of the curve as shown
    // (worked out every frame in ApplyCurve): stepSize when straight, growing to twice stepSize at 1 / c2Distance
    // (the guide's full arc for a right-angle turn, at C2), and no more than that closer to the wall.
    float StepLength() => stepSize * (1f + Mathf.Min(1f, Mathf.Abs(curvature) * c2Distance));

    // SPEED (was the first half of ApplyCurve): the guide's control points for θ, φ (signed: + = right) and d,
    // worked out in the warp's level frame: you at the origin, u1 = forward = -z, x = right. B0 is you.
    void GuideCurve(float theta, float bend, float d, out Vector3 b1, out Vector3 b2, out Vector3 b3)
    {
        theta = Mathf.Max(theta, MinArc);                          // the guide needs 0 < θ < 180°
        float phi = Mathf.Min(Mathf.Abs(bend), theta);             // and 0 <= φ <= θ
        if (phi < MinArc) phi = 0f;                                // straight
        float turnSide = phi > 0f ? Mathf.Sign(bend) : side;
        Vector3 u1 = new Vector3(0f, 0f, -1f);
        Vector3 u2 = new Vector3(turnSide * Mathf.Sin(theta), 0f, -Mathf.Cos(theta));   // l2's direction: θ from u1, into the turn
        ControlPoints(d * u1, u1, u2, d, theta, phi, out _, out b1, out b2, out b3);   // I = d u1
    }

    // CHANGED (replaces SetStraight): hands the curve as shown to the warp, B0 (you, at the origin) to B3.
    // SPEED: while it moves, it is not one of the guide's arcs, so L and r come from the curve itself:
    // L is its length (added up along it in short pieces), and the angle is how far it turns, from straight ahead
    // to the direction from B2 to B3. For the guide's curve, those are r φ and φ, as before.
    void ApplyCurve()
    {
        const int pieces = 32;
        float length = 0f;
        for (int i = 0; i < pieces; i++)
            length += (Bezier((i + 1f) / pieces) - Bezier(i / (float)pieces)).magnitude;
        Vector3 end = shownB3 - shownB2;
        float bend = Mathf.Atan2(end.x, -end.z);                   // + = right
        if (Mathf.Abs(bend) < MinArc)
        {
            // Straight: WarpCalculator gets the same tiny arc as before, so its L = r φ is the length
            curvature = 0f;                                        // NEW
            warp.SetCurve(length / MinArc, MinArc, side, Vector3.zero, shownB1, shownB2, shownB3);
        }
        else
        {
            curvature = bend / length;                             // NEW: for the curvature gain (1/r for the guide's arc)
            warp.SetCurve(1f / Mathf.Abs(curvature), Mathf.Abs(bend), Mathf.Sign(bend), Vector3.zero, shownB1, shownB2, shownB3);
        }
    }

    // SPEED: a point on the curve as shown, at t (0 to 1). B0 is the origin, so it drops out.
    Vector3 Bezier(float t)
    {
        float s = 1f - t;
        return 3f * s * s * t * shownB1 + 3f * s * t * t * shownB2 + t * t * t * shownB3;
    }

    // NEW: GUIDE (Summary, steps 4 to 6): the four control points from θ, φ, d, the corner I and the unit vectors u1 and u2.
    // They hold in any coordinate system and for turns either way.
    static void ControlPoints(Vector3 I, Vector3 u1, Vector3 u2, float d, float theta, float phi,
                              out Vector3 b0, out Vector3 b1, out Vector3 b2, out Vector3 b3)
    {
        float sigma = Mathf.Sin(phi / 2f) / Mathf.Sin(theta - phi / 2f);                                // step 4: σ
        float cosQuarter = Mathf.Cos(phi / 4f);
        float eta = Mathf.Sin(theta) / (3f * cosQuarter * cosQuarter * Mathf.Sin(theta - phi / 2f));   // step 4: η
        Vector3 T2 = (Mathf.Sin(theta - phi) * u1 + Mathf.Sin(phi) * u2) / Mathf.Sin(theta);            // step 5: T2
        b0 = I - d * u1;                                                                                // step 6
        b1 = I - (1f - eta) * d * u1;
        b2 = I + sigma * d * u2 - eta * d * T2;
        b3 = I + sigma * d * u2;
    }

    // Distance along l1 to the wall at ±halfSize it is heading for, on one axis
    static float DistanceToWall(float coord, float dir, float halfSize) =>
        dir > 1e-6f ? (halfSize - coord) / dir : dir < -1e-6f ? (-halfSize - coord) / dir : float.PositiveInfinity;

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // l1 from the player to I (white), I (red) and C2 (magenta), on the play space floor.
    // SPEED: this is where the curve is heading, so it moves on at once; WarpCalculator's yellow curve follows it.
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
 