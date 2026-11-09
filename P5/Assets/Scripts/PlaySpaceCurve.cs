using UnityEngine;

// This Works
// Reshapes WarpCalculator's base curve every frame from where the player is in the play space.
// MIDDLE-OUT (replaces l2 at the wall): the further you are from the middle of the play space (S),
//      the harder the curve bends you back towards it.
//   l1: a ray from the player along the direction they are walking, measured again every stepSize metres.
//   l2: the line a quarter turn along the full-bend circle (radius R) towards the middle: R ahead of you,
//       at right angles to l1, on the side of the middle. So d = R and θ = 90°, always.
//   κ fades in from 0 in the middle to 1 at the walls (t = your distance from the middle as a fraction of the way
//       to the wall), with the profile chosen in fadeIn (PROFILE; smootherstep as in the guide, by default).
//       The curve's curvature is then κ / R: at the walls, the full-bend circle.
//   R = fullBendRadius × half the play space's width (0.2 = h/5 = 0.35 m in a 3.5 m room).
// CHANGED: built with bezier-smootherstep-guide (Summary): steps 1-3 give θ, d and φ (CastL1, ShapeCurve), and
//      steps 4-6 give σ, η, T2 and the four control points B0..B3 (ControlPoints).
// SPEED (replaces turnPerMetre): those are where the curve is heading, and the curve itself moves there over time,
//      so it never jumps from one shape or direction to the next:
//      - its direction turns around you towards the way you walk, at turnSpeed (degrees per second), and
//      - at the same time its control points B1..B3 move to the guide's for that direction, at pointSpeed (metres per second).
//      B0 stays at you. When the new curve bends the other way, the curve first straightens, then bends the other way.
//      It keeps moving until it gets there, also when you stand still.
//      (Keep stepSize around 0.5: turning your head moves your eyes 10-20 cm, which a much smaller step reads as walking.)
// STEP (taken out for now): the step is stepSize again, however strong the bend. A longer step at full bend
//      noticed your turns later near the walls, where it matters most.
// GAINS (moved to PosGainCalculator): every frame you walk forward, PosGainCalculator.Apply turns the virtual world
//      around your head by the curve's curvature (curvature gain) and carries you further along the way you walk
//      (translation gain). Following the curve then keeps your heading in the virtual world, so there you walk straight.
// HEADING: the bend also fades out as you head towards the middle, where there is room ahead (headingFade).
// RESET: during a 2:1 reset the curve straightens, so it is straight when you walk back in.
// TRANSLATION: the warp gets the curve translationGain times larger, because it draws in virtual metres.
// MIDDLE-OUT: following the curve, you turn with it. So between measurements walkDir, and the curve's direction,
//      turn with it too, by the same turn the gain makes. On a tight loop the curve then keeps pointing where you go.
// Outside the play space the curve keeps its last shape (during a reset it straightens).
// CHANGED: there is no freeze zone any more: TwoOneTurnReset takes over as soon as you walk out of the play space.
[DefaultExecutionOrder(-50)] // after LocationManager (-100), before WarpCalculator and WarpedMesh use the curve
public class PlaySpaceCurve : MonoBehaviour
{
    public LocationManager locationManager;
    public WarpCalculator warp;
    [Tooltip("Applies the curvature and translation gains. If left empty it is looked for next to LocationManager.")]
    public PosGainCalculator gains;   // GAINS
    [Tooltip("While it resets, the curve straightens. If left empty it is looked for next to LocationManager.")]
    public TwoOneTurnReset turnReset;   // RESET
    // NEW: the curvature of the curve as shown (curvature, below), for DataTracker: radians per metre walked in the room, + = it bends right
    public static float Curvature { get; private set; }
    // NEW: Full Bend Radius as it is when the scene starts, for DataTracker
    public static float FullBendRadius { get; private set; }

    [Tooltip("Metres the player walks before their walking direction is measured again. The curve then turns towards the new direction.")]
    [SerializeField, Min(0.05f)] float stepSize = 0.5f;
    // MIDDLE-OUT: replaces c2Distance and sideDeadZone
    [Tooltip("R, the radius of the circle the curve bends you on at full bend (at the walls), as a fraction of half the play space's width: 0.2 = h/5 = 0.35 m in a 3.5 m room. Smaller: fewer resets and a stronger bend. Larger: a gentler bend and more resets.")]
    [SerializeField, Range(0.05f, 0.5f)] float fullBendRadius = 0.2f;
    // PROFILE: the fade-in profiles from bezier-fade-in-profiles, one at a time
    public enum FadeIn { LinearAngle, Smootherstep, ExponentialStep, WallBand }   // PROFILE: + Wall Band
    [Tooltip("How the bend fades in from the middle (t = 0) to the walls (t = 1). Linear Angle: the curve's turn φ grows evenly with t. Smootherstep: 6t⁵ − 15t⁴ + 10t³, as in the guide. Exponential Step: e^(−1/t) / (e^(−1/t) + e^(−1/(1−t))), the smoothest start and finish. Wall Band: straight until 3R from the wall, full bend from R from the wall, smootherstep in between.")]
    [SerializeField] FadeIn fadeIn = FadeIn.Smootherstep;
    [Tooltip("Fades the bend out as you head towards the middle: full bend walking around or away from the middle, half at 60° from it, none walking straight at it. Off: the bend only depends on where you are.")]
    [SerializeField] bool headingFade = true;   // HEADING
    // SPEED: these two replace turnPerMetre
    [Tooltip("Degrees per second. How fast the curve turns around you towards the way you are walking. 0 = at once.")]
    [SerializeField, Min(0f)] float turnSpeed = 90f;
    [Tooltip("Metres per second. How fast the curve's control points move to where the guide puts them. They all arrive together: the one with the furthest to go moves at this speed. 0 = at once.")]
    [SerializeField, Min(0f)] float pointSpeed = 2f;
    // GAINS: curvatureGain and translationGain are now in PosGainCalculator

    const float MinArc = 1e-3f;       // radians: below this the curve counts as straight
    const float HeadingSmoothing = 0.5f;   // HEADING: seconds. Lower = the bend follows your heading faster, but jitters more

    Transform rig;
    bool started, hasL1, wasOutside;
    Vector3 lastStepPos, walkDir;     // play space coordinates (rig-local, y = 0). walkDir is the way you walk, measured every step
    float corner = Mathf.PI / 2f;     // θ, the turn at the corner: cos θ = u1 · u2 (GUIDE wording). MIDDLE-OUT: always 90°
    float side = 1f;                  // +1 = the curve bends right, -1 = left
    Vector3 lastP, lastI;             // for the gizmo
    // SPEED: the curve as it is shown: its control points B1..B3 in the warp's level frame (B0 is you, at the origin)
    Vector3 shownB1, shownB2, shownB3;
    Vector3 frameDir;                 // NEW: the warp's direction (play space), the curve's. It turns towards walkDir
    Vector3 progress;                 // MIDDLE-OUT (replaces furthest): the furthest point you have got to, for walked
    float walked;                     // PER METRE: the new ground covered along walkDir this frame
    float stepWalked, stepTurn;       // MIDDLE-OUT: metres walked, and radians turned with the curve, since walkDir was measured
    float curvature;                  // NEW: how much the curve as shown turns per metre (1/r for the guide's arc), + = it bends right (for the curvature gain)
    float headingWeight = -1f;        // HEADING: the share of the bend for the way you are heading, smoothed; -1 = take the next as it is

    void Awake()
{
    // Build: run  Game.exe -bend 0.25  to override fullBendRadius (use '.' as decimal point)
    string[] args = System.Environment.GetCommandLineArgs();
    for (int i = 0; i < args.Length - 1; i++)
        if (args[i] == "-bend" && float.TryParse(args[i + 1],
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float v))
            fullBendRadius = Mathf.Clamp(v, 0.05f, 0.5f);
    FullBendRadius = fullBendRadius;   // DataTracker now logs the value actually used
}

    void Start()
    {
        if (locationManager == null) locationManager = GetComponent<LocationManager>();
        if (warp == null) warp = GetComponent<WarpCalculator>();
        rig = locationManager.transform;
        if (gains == null) gains = locationManager.GetComponent<PosGainCalculator>();   // GAINS
        if (gains == null) Debug.LogWarning("PlaySpaceCurve: no PosGainCalculator next to LocationManager, so there is no curvature or translation gain.");
        if (turnReset == null) turnReset = locationManager.GetComponent<TwoOneTurnReset>();   // RESET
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
        else if (wasOutside) { wasOutside = false; hasL1 = false; lastStepPos = p; stepWalked = 0f; stepTurn = 0f; headingWeight = -1f; }   // back in: wait for a fresh step

        // PER METRE: new ground covered along walkDir this frame. Only getting further than before counts,
        // so head sway and looking around, which move the head back and forth, change nothing.
        // CHANGED: moved up from below the re-aim, so the step on the frame where walkDir is measured counts too.
        // MIDDLE-OUT: measured from the furthest point you have got to, because walkDir now turns as you walk
        walked = Mathf.Max(0f, Vector3.Dot(p - progress, walkDir));
        if (walked > 0f) progress = p;

        // Not while the curve is frozen, so none of this runs during the 2:1 reset
        if (inside && hasL1 && walked > 0f)
        {
            stepWalked += walked;             // MIDDLE-OUT
            // GAINS: PosGainCalculator applies the curvature and translation gains for the ground covered this frame,
            // and returns how far the curvature gain turned the world (0 when it is off)
            float turn = gains != null ? gains.Apply(walked, curvature, walkDir) : 0f;
            // MIDDLE-OUT: that turn is what makes you turn with the curve (you keep aiming at things), so walkDir and the
            // curve's direction turn with it too, until walkDir is measured again
            Quaternion withCurve = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, Vector3.up);
            walkDir = withCurve * walkDir;
            frameDir = withCurve * frameDir;
            stepTurn += turn;
        }

        // measure the walking direction every time the player has walked stepSize inside the play space
        // MIDDLE-OUT: also after walking stepSize along a tight loop, where you may never get a whole step away
        if (inside && ((p - lastStepPos).sqrMagnitude >= stepSize * stepSize || stepWalked >= stepSize))
        {
            // MIDDLE-OUT: on a curve, the chord points along the middle of the step, half the step's turn behind you.
            // (After walking almost a whole loop the chord is too short to tell, and walkDir keeps its turn.)
            Vector3 chord = p - lastStepPos;
            if (chord.sqrMagnitude >= 0.25f * stepSize * stepSize)
                walkDir = Quaternion.AngleAxis(0.5f * stepTurn * Mathf.Rad2Deg, Vector3.up) * chord.normalized;
            lastStepPos = p;
            progress = p;                     // PER METRE: the new walkDir starts here
            stepWalked = 0f;
            stepTurn = 0f;
            // The very first direction. RESET: also the first step back in, if the curve is straight (it straightens during a
            // reset): turning a straight curve shows nothing, so it can face the new direction at once.
            // CHANGED: only then, no longer at every step while the curve is straight
            if (frameDir == Vector3.zero || (!hasL1 && curvature == 0f)) frameDir = walkDir;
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

        // Reshape only inside the play space; otherwise the curve keeps its last shape.
        // RESET: during a 2:1 reset it straightens instead (the reset's turning hides that), so it is straight when you walk back in
        if (inside && hasL1) ShapeCurve(p, half, false);
        else if (turnReset != null && turnReset.IsResetting) ShapeCurve(p, half, true);
    }

    // Finds the side to bend towards, and the angle θ between l1 and l2.
    // MIDDLE-OUT (replaces the wall): bend towards the middle of the play space. l2 is at right angles to l1, so θ = 90°.
    void CastL1(Vector3 p, float kappa)
    {
        float middle = Vector3.Dot(-p, Vector3.Cross(Vector3.up, walkDir));   // + = the middle is to the right of l1
        // Switch sides only once the middle is clearly on the other side (by more than R κ), so walking straight away
        // from the middle doesn't flicker. In the middle κ = 0, and the curve is straight there anyway.
        if (middle != 0f && Mathf.Sign(middle) != side && Mathf.Abs(middle) > BendRadius() * kappa)
            side = Mathf.Sign(middle);
        corner = Mathf.PI / 2f;           // GUIDE step 1: θ = atan2(|u1 × u2|, u1 · u2) = 90°, as u2 is at right angles to u1
    }

    // The fade-in (GUIDE steps 2 and 3): t, κ and φ for where you are.
    // SPEED: worked out every frame, along the way you walk, and the curve as shown moves towards it.
    // RESET: straighten = head for a straight curve instead (during a reset)
    void ShapeCurve(Vector3 p, Vector2 half, bool straighten)
    {
        // MIDDLE-OUT (GUIDE step 2): t is your distance from the middle as a fraction of the way to the wall:
        // 0 in the middle, 1 at the walls (more in the corners, clamped)
        float t = Mathf.Clamp01(new Vector2(p.x / half.x, p.z / half.y).magnitude);
        float kappa = straighten ? 0f : Kappa(t);                  // PROFILE: κ(t) for the chosen fade-in. RESET: 0 = straight
        // HEADING: the bend fades out as you head towards the middle, where there is room ahead:
        // outward = +1 walking straight away from the middle, 0 walking around it, -1 walking straight at it
        if (headingFade && !straighten)
        {
            float rho = new Vector2(p.x, p.z).magnitude;
            float outward = rho > 1e-3f ? Vector3.Dot(walkDir, p) / rho : 0f;
            float target = Smootherstep(Mathf.Clamp01(outward + 1f));
            // CHANGED: smoothed over HeadingSmoothing seconds. walkDir is measured every step and jumps a little each time,
            // and without smoothing the fade turned each jump into a quick swing of the curve (jitter between the perspectives)
            headingWeight = headingWeight < 0f ? target : Mathf.Lerp(headingWeight, target, 1f - Mathf.Exp(-Time.deltaTime / HeadingSmoothing));
            kappa *= headingWeight;
        }
        CastL1(p, kappa);
        float d = BendRadius();                                    // MIDDLE-OUT: d = |IP1| = R
        lastP = p;
        lastI = p + d * walkDir;                                   // I, where l1 meets l2
        float phi = corner - 2f * Mathf.Asin(Mathf.Min(1f, Mathf.Sin(corner / 2f) * Mathf.Sqrt(1f - kappa)));   // GUIDE step 3: φ

        // SPEED (replaces the blend): the guide's control points for this curve (steps 4-6) are where the curve is heading.
        // If it bends the other way than the curve as shown, the curve heads for straight first. (Going straight across,
        // the end of a tight curve would shrink to a point on the way, because l2 runs both ways from I.)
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

    // MIDDLE-OUT: R, the radius of the full-bend circle: fullBendRadius × half the play space's width (its narrower side)
    float BendRadius() => fullBendRadius * 0.5f * Mathf.Min(LocationManager.playSpace.x, LocationManager.playSpace.y);

    // PROFILE: κ(t), the share of the full bend at t (0 in the middle, 1 at the walls), for the chosen fade-in
    // (bezier-fade-in-profiles). GUIDE step 3 then turns κ into φ the same way for all of them.
    float Kappa(float t)
    {
        switch (fadeIn)
        {
            case FadeIn.LinearAngle:      // φ = θ t, so κ = (cos θ(1 − t) − cos θ) / (1 − cos θ). With θ = 90° that is sin(90° t)
                return (Mathf.Cos(corner * (1f - t)) - Mathf.Cos(corner)) / (1f - Mathf.Cos(corner));
            case FadeIn.ExponentialStep:  // e^(−1/t) / (e^(−1/t) + e^(−1/(1 − t))), written as 1 / (1 + e^(1/t − 1/(1 − t)))
                if (t <= 0f) return 0f;
                if (t >= 1f) return 1f;
                return 1f / (1f + Mathf.Exp(1f / t - 1f / (1f - t)));
            case FadeIn.WallBand:         // PROFILE: straight until 3R from the wall, full bend from R from the wall, smootherstep in between.
                                          // In t (R / h = fullBendRadius): from t = 1 − 3 fullBendRadius to t = 1 − fullBendRadius
                return Smootherstep(Mathf.InverseLerp(Mathf.Max(0f, 1f - 3f * fullBendRadius), 1f - fullBendRadius, t));
            default:                      // Smootherstep, as in the guide: 6t⁵ − 15t⁴ + 10t³
                return Smootherstep(t);
        }
    }

    // PROFILE: smootherstep, 6u⁵ − 15u⁴ + 10u³ (GUIDE step 2), for Smootherstep and Wall Band
    // CHANGED: Min(1, ...). At full bend, float rounding can make κ 1.0000001, and √(1 − κ) in step 3 is then NaN
    static float Smootherstep(float u) => Mathf.Min(1f, u * u * u * (u * (6f * u - 15f) + 10f));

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
        // TRANSLATION: the warp draws in virtual metres, which go by translationGain times faster than the room's, so it gets
        // the curve that much larger. The bend you see then matches the turn the curvature gain makes you walk.
        // (curvature, for the gain, stays per metre walked in the room.)
        float g = gains != null ? gains.VirtualPerMetre : 1f;
        if (Mathf.Abs(bend) < MinArc)
        {
            // Straight: WarpCalculator gets the same tiny arc as before, so its L = r φ is the length
            curvature = 0f;                                        // NEW
            warp.SetCurve(g * length / MinArc, MinArc, side, Vector3.zero, g * shownB1, g * shownB2, g * shownB3);
        }
        else
        {
            curvature = bend / length;                             // NEW: for the curvature gain (1/r for the guide's arc)
            warp.SetCurve(g / Mathf.Abs(curvature), Mathf.Abs(bend), Mathf.Sign(bend), Vector3.zero, g * shownB1, g * shownB2, g * shownB3);
        }
        Curvature = curvature;                                     // NEW: for DataTracker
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

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // l1 from the player to I (white), I (red) and l2 (magenta), on the play space floor.
    // SPEED: this is where the curve is heading, so it moves on at once; WarpCalculator's yellow curve follows it.
    void OnDrawGizmos()
    {
        if (!hasL1 || rig == null) return;
        Gizmos.color = Color.white;
        Gizmos.DrawLine(rig.TransformPoint(lastP), rig.TransformPoint(lastI));
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(rig.TransformPoint(lastI), 0.05f);
        // MIDDLE-OUT (replaces the C2 sphere): l2, from I towards the side the curve bends to, R long
        Gizmos.color = Color.magenta;
        Vector3 u2 = side * Vector3.Cross(Vector3.up, walkDir);
        Gizmos.DrawLine(rig.TransformPoint(lastI), rig.TransformPoint(lastI + BendRadius() * u2));
    }
}
 