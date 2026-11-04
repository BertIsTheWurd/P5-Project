using UnityEngine;

[ExecuteAlways]
public class WarpCalculator : BaseMathFormulas// Inherits MonoBehaviour from BaseMathFormulas
{
    public float r = 10f; //radius in meters
    [SerializeField, Range(1f, 90f)] float circularArchAngle = 90f; // angle  of circular arch
    [SerializeField, Min(1)] int perspectiveCount = 8;

    [SerializeField] public bool verticalBend = false;   // off until the horizontal warp checks out
    [SerializeField] float verticalRadius = 100f;             // paper's r = 100
    [SerializeField, Range(1f, 90f)] float verticalArchAngle = 45f;
    [SerializeField] float bendStartDistance = 30f;           // metres
    cubicBezierControlPoints verticalBezier;

    float verticalThetaRad => verticalArchAngle * Mathf.Deg2Rad;
    float verticalH => 4f/3f * verticalRadius * Mathf.Tan(verticalThetaRad / 4f);
    public float T => bendStartDistance / L; 
    public float LVertical => verticalThetaRad * verticalRadius;  

    static readonly Vector3 CameraOrigin = Vector3.zero; // just the camera origin
    public float thetaRad => circularArchAngle * Mathf.Deg2Rad; // in radians
    private float h; // h is the length of both control point handles
    public float L => thetaRad * r;
    public cubicBezierControlPoints baseBezier; // the bezier all others are defined by
    float turnSide = 1f;   // NEW: +1 bends the curve to the right, -1 to the left (set by PlaySpaceCurve)
    [System.NonSerialized] public Vector3 walkDirection;   // NEW: world-space walking direction from PlaySpaceCurve; zero = use the gaze

    public Camera cam;
    public Matrix4x4 levelToWorld; // the camera's level plane in world space
    public bool previewWarpInEditMode = true; //Show the warp in Scene view while editing

    [Range(0.5f, 12f)]
    [Tooltip("Exponent of the multiperspective weights (1 + cos)^p. 2 = original, lower = wider/softer blend.")]
    public float weightExponent = 6f;
    
    //stuff for MakeBezierPerspectives():
    //cubicBezierControlPoints[] bezierPerspectives; // array of bezier control point struct
    [Header("Do not change!")] public Vector3[] perspectiveDirections;   // v_i
    public float[] perspectiveWeights;        // w_i
    public float weightSum;                   // sum of w_i

	// Runs in the editor when you change a value in the Inspector (e.g. radius),
	// so the Scene view updates live.
	void OnEnable(){ Setup(); }

    void Setup()
	{
 		RebuildCurves();
        MakeBezierPerspectives(perspectiveCount);
        // Sharpness of the multiperspective weights, read by Fusing in FuseVertex.hlsl
        Shader.SetGlobalFloat("_WeightExponent", weightExponent);
	}

    // Rebuilds everything that depends on r and the arch angle.
    // Needed because h and baseBezier are cached values, not computed properties.
    void RebuildCurves()
    {
        if (cam == null) cam = Camera.main; // falls back to the camera tagged "MainCamera"
        // h is the length of both control point handles
        h = 4f/3f * r * Mathf.Tan(thetaRad/4f);
        BaseBezierCurve();
        BuildVerticalCurve();
		if (cam != null) UpdatelevelToWorld();
    }
    void OnValidate()
    {
		if (isActiveAndEnabled) Setup();
        // Runs when a value is changed in the inspector.
        // Lets us adjust r and arch angle live in play mode (pilot testing).
        if (Application.isPlaying)
        {
            RebuildCurves();
            MakeBezierPerspectives(perspectiveCount);
        }
    }


    void BaseBezierCurve(){
        baseBezier.p_0 = CameraOrigin; // camera sits at the origin of camera space
        baseBezier.p_1 = baseBezier.p_0 + h * new Vector3(0, 0, -1); // dirion user is looking in camera space times handle length
        baseBezier.p_3 = new Vector3(turnSide * r*(1-Mathf.Cos(thetaRad)), 0, -r*Mathf.Sin(thetaRad));   // CHANGED: turnSide mirrors a left turn
        baseBezier.p_2 = baseBezier.p_3 - h * new Vector3(turnSide * Mathf.Sin(thetaRad), 0, -Mathf.Cos(thetaRad));
        Matrix4x4 mBaseBezier = new Matrix4x4(baseBezier.p_0, baseBezier.p_1, baseBezier.p_2, baseBezier.p_3);
        Shader.SetGlobalMatrix("_BaseBezier", mBaseBezier);
    } 

    // NEW: lets PlaySpaceCurve reshape the base curve every frame, reusing the arc above.
    // The smootherstep corner curve from bezier-fade-in-profiles is a circular arc,
    // so a radius, an arch angle and a side are all it needs. (CHANGED: PlaySpaceCurve now uses the one below.)
    public void SetCurve(float radius, float archAngleRad, float side)
    {
        r = radius;
        circularArchAngle = archAngleRad * Mathf.Rad2Deg;
        turnSide = side;
        RebuildCurves();
    }

    // NEW: as above, but PlaySpaceCurve also hands over the four control points, worked out with the formulas of
    // bezier-smootherstep-guide (steps 4-6) in the level frame, and the warp uses those instead of the arc above.
    // r, the arch angle and the side are still kept, so that L = r φ, T and CurveEnd stay right.
    public void SetCurve(float radius, float archAngleRad, float side, Vector3 b0, Vector3 b1, Vector3 b2, Vector3 b3)
    {
        r = radius;
        circularArchAngle = archAngleRad * Mathf.Rad2Deg;
        turnSide = side;
        baseBezier = new cubicBezierControlPoints(b0, b1, b2, b3);
        Shader.SetGlobalMatrix("_BaseBezier", new Matrix4x4(b0, b1, b2, b3));
        BuildVerticalCurve();
        if (cam != null) UpdatelevelToWorld();
    }

    void Update()
	{
		if (cam == null) cam = Camera.main;
    	if (cam == null) return;   // no camera yet: do nothing instead of crashing
        UpdatelevelToWorld();
    }

    public Vector3 CurveEnd => new Vector3(turnSide * r * (1f - Mathf.Cos(thetaRad)), 0f, -r * Mathf.Sin(thetaRad));   // CHANGED: turnSide

    void UpdatelevelToWorld(){
        Transform head = cam.transform;
        // CHANGED: the frame follows the walking direction once PlaySpaceCurve has one, otherwise the gaze
        Vector3 heading = walkDirection != Vector3.zero ? walkDirection : Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (heading.sqrMagnitude < 1e-6f) heading = Vector3.ProjectOnPlane(head.up, Vector3.up); // looking straight down
        Quaternion level = Quaternion.LookRotation(heading, Vector3.up);

        // Same construction Unity uses for worldToCameraMatrix; the (1,1,-1) scale makes -z forward
        levelToWorld = Matrix4x4.TRS(head.position, level, new Vector3(1f, 1f, -1f));
    }
    
    void MakeBezierPerspectives(int m){
        //bezierPerspectives   = new cubicBezierControlPoints[m];
        perspectiveDirections = new Vector3[m];
        perspectiveWeights    = new float[m];
        weightSum = 0f;

        for (int i = 0; i < m; i++){
            float phiDeg = 360f * i / m;
            Quaternion yaw = Quaternion.AngleAxis(phiDeg, Vector3.up);
            perspectiveDirections[i] = yaw * new Vector3(0, 0, -1);

            // w_i = (1 + v_i · (−z))², and v_i · (−z) = cos φ_i
            float c = Mathf.Cos(phiDeg * Mathf.Deg2Rad);
            perspectiveWeights[i] = (1f + c) * (1f + c);
            weightSum += perspectiveWeights[i];

            //bezierPerspectives[i] = new cubicBezierControlPoints(
            //    yaw * baseBezier.p_0,
            //    yaw * baseBezier.p_1,
            //    yaw * baseBezier.p_2,
            //    yaw * baseBezier.p_3);
        }
    }

    void BuildVerticalCurve(){
        float c = Mathf.Cos(verticalThetaRad), s = Mathf.Sin(verticalThetaRad);

        Vector3 p0 = CameraOrigin;
        Vector3 p1 = p0 + verticalH * new Vector3(0, 0, -1);                       // starts straight ahead
        Vector3 p3 = new Vector3(0, verticalRadius * (1 - c), -verticalRadius * s);
        Vector3 p2 = p3 - verticalH * new Vector3(0, s, -c);                       // arrives tilted up
        verticalBezier = new cubicBezierControlPoints(p0, p1, p2, p3);
        Matrix4x4 mVerticalBezier = new Matrix4x4(p0, p1, p2, p3);
        Shader.SetGlobalMatrix("_MVerticalBezier", mVerticalBezier);
    }

    protected Matrix4x4 CalculateJacobian(float t0, cubicBezierControlPoints cp){
        Vector3 tangent = CalculateBezierCubicDerivative(t0, cp);
        if (LinearAlgebra.LengthSquared(tangent) < 1e-10f) return Matrix4x4.identity; // if length is zero

        Vector3 zb = LinearAlgebra.Normalize(-tangent);

        Vector3 right = LinearAlgebra.Cross(Vector3.up, zb);
        if (LinearAlgebra.LengthSquared(right) < 1e-10f) return Matrix4x4.identity; // if length is zero

        Vector3 xb = LinearAlgebra.Normalize(right);
        Vector3 yb = LinearAlgebra.Cross(zb, xb); // crossproduct of two normalized vectors gives another normalized vector

        Matrix4x4 jacobian = Matrix4x4.identity;
        jacobian.SetColumn(0, new Vector4(xb.x, xb.y, xb.z, 0f));
        jacobian.SetColumn(1, new Vector4(yb.x, yb.y, yb.z, 0f));
        jacobian.SetColumn(2, new Vector4(zb.x, zb.y, zb.z, 0f));
        jacobian.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
        return jacobian;
    }

    Vector3 SweepVertex(Vector3 X){
        float t0 = DetermineParameter(X);
        Matrix4x4 J = CalculateJacobian(t0, baseBezier);
        Vector3 xb = J.GetColumn(0);
        Vector3 yb = J.GetColumn(1);
        Vector3 result = CalculateBezierCubicCoordinates(t0, baseBezier, L) + X.x * xb + X.y * yb;
        if (verticalBend && t0 > T) result += VerticalOffset(t0);   // B_mix
        return result;
    }


    public Vector3 FuseVertex(Vector3 X){
        // Horizontal direction from the head to the vertex (same as d in Fusing)
        Vector3 flat = new Vector3(X.x, 0f, X.z);
        Vector3 d = flat.sqrMagnitude > 1e-8f ? flat.normalized : Vector3.zero;

        Vector3 sum = Vector3.zero;
        float wSum = 0f;
        for (int j = 0; j < perspectiveDirections.Length; j++){
            Matrix4x4 R = LinearAlgebra.RotateXZPlane(perspectiveDirections[j]);
            Vector3 warped = SweepVertex(LinearAlgebra.MultiplyMatrixPoint(R, X));
            float w = Mathf.Pow(Mathf.Max(0f, 1f + Vector3.Dot(perspectiveDirections[j], d)), weightExponent);
            sum += w * LinearAlgebra.MultiplyMatrixPoint(R.transpose, warped);
            wSum += w;
        }
        return sum / wSum;
    }

    protected float DetermineParameter(Vector3 vertex) => -vertex.z / L;   // signed: negative behind you

    protected Vector3 VerticalOffset(float t0){
        float u = (t0 - T) * L / LVertical;
        Vector3 onCurve  = CalculateBezierCubicCoordinates(u, verticalBezier, LVertical);
        Vector3 straight = new Vector3(0, 0, -u * LVertical);
        return onCurve - straight;
    }

        // Draws the base curve where the warp uses it. Yellow is the Bézier (t = 0..1).
    // Grey is the mirror behind you (t < 0) and the straight extension (t > 1).
    // Cyan is the two handles. The yellow sphere at the end is b(1), your XTarget.
    void OnDrawGizmos()
    {
        if (cam == null) return;

        const int stepsPerUnit = 32;
        for (int i = -stepsPerUnit; i < 2 * stepsPerUnit; i++)   // t from -1 to 2
        {
            float t0 = i / (float)stepsPerUnit;
            float t1 = (i + 1) / (float)stepsPerUnit;
            Gizmos.color = (t0 >= 0f && t1 <= 1f) ? Color.yellow : Color.gray;
            Gizmos.DrawLine(levelToWorld.MultiplyPoint3x4(CalculateBezierCubicCoordinates(t0, baseBezier, L)),
                            levelToWorld.MultiplyPoint3x4(CalculateBezierCubicCoordinates(t1, baseBezier, L)));
        }

        Vector3 w0 = levelToWorld.MultiplyPoint3x4(baseBezier.p_0);
        Vector3 w1 = levelToWorld.MultiplyPoint3x4(baseBezier.p_1);
        Vector3 w2 = levelToWorld.MultiplyPoint3x4(baseBezier.p_2);
        Vector3 w3 = levelToWorld.MultiplyPoint3x4(baseBezier.p_3);
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(w0, w1);
        Gizmos.DrawLine(w2, w3);
        Gizmos.DrawSphere(w1, 0.1f);
        Gizmos.DrawSphere(w2, 0.1f);
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(w0, 0.1f);
        Gizmos.DrawSphere(w3, 0.1f);
    }
}
 