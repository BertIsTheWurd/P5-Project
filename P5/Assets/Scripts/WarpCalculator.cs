using UnityEngine;

public class WarpCalculator : BaseMathFormulas// Inherits MonoBehaviour from BaseMathFormulas
{
    public float r = 10f; //radius in meters
    [SerializeField, Range(1f, 90f)] float circularArchAngle = 90f; // angle  of circular arch
    [SerializeField, Min(1)] int perspectiveCount = 8;

    [SerializeField] bool verticalBend = false;   // off until the horizontal warp checks out
    [SerializeField] float verticalRadius = 100f;             // paper's r = 100
    [SerializeField, Range(1f, 90f)] float verticalArchAngle = 45f;
    [SerializeField] float bendStartDistance = 30f;           // metres
    cubicBezierControlPoints verticalBezier;

    float verticalThetaRad => verticalArchAngle * Mathf.Deg2Rad;
    float verticalH => 4f/3f * verticalRadius * Mathf.Tan(verticalThetaRad / 4f);
    float T => bendStartDistance / L; 
    float LVertical => verticalThetaRad * verticalRadius;  

    static readonly Vector3 CameraOrigin = Vector3.zero; // just the camera origin
    public float thetaRad => circularArchAngle * Mathf.Deg2Rad; // in radians
    private float h; // h is the length of both control point handles
    float L => thetaRad * r;
    public cubicBezierControlPoints baseBezier; // the bezier all others are defined by
    
    //stuff for MakeBezierPerspectives():
    //cubicBezierControlPoints[] bezierPerspectives; // array of bezier control point struct
    Vector3[] perspectiveDirections;   // v_i
    // w_i is now computed per vertex in FuseVertex, so no weight arrays are stored here

    void Awake()
    {
        RebuildCurves();
        MakeBezierPerspectives(perspectiveCount);
    }

    // Rebuilds everything that depends on r and the arch angle.
    // Needed because h and baseBezier are cached values, not computed properties.
    void RebuildCurves()
    {
        // h is the length of both control point handles
        h = 4f/3f * r * Mathf.Tan(thetaRad/4f);
        BaseBezierCurve();
        BuildVerticalCurve();
    }
    void OnValidate()
    {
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
        baseBezier.p_3 = new Vector3(r*(1-Mathf.Cos(thetaRad)), 0, -r*Mathf.Sin(thetaRad));
        baseBezier.p_2 = baseBezier.p_3 - h * new Vector3(Mathf.Sin(thetaRad), 0, -Mathf.Cos(thetaRad));
    } 

    public Vector3 CurveEnd => new Vector3(r * (1f - Mathf.Cos(thetaRad)), 0f, -r * Mathf.Sin(thetaRad));

    void MakeBezierPerspectives(int m){
        //bezierPerspectives   = new cubicBezierControlPoints[m];
        perspectiveDirections = new Vector3[m];

        for (int i = 0; i < m; i++){
            float phiDeg = 360f * i / m;
            Quaternion yaw = Quaternion.AngleAxis(phiDeg, Vector3.up);
            perspectiveDirections[i] = yaw * new Vector3(0, 0, -1);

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
        // d = the vertex's horizontal direction from the head (warp frame, -z forward).
        // Normalize returns zero for a vertex straight above/below the head; then every
        // perspective gets weight 1, which is fine because the warp is ~identity there.
        Vector3 d = LinearAlgebra.Normalize(new Vector3(X.x, 0f, X.z));

        Vector3 sum = Vector3.zero;
        float weightSum = 0f;
        for (int j = 0; j < perspectiveDirections.Length; j++){
            // w_i = (1 + v_i · d)²: the perspective facing the vertex counts most,
            // the one facing away from it counts zero.
            float c = LinearAlgebra.Dot(perspectiveDirections[j], d);
            float w = (1f + c) * (1f + c);
            if (w < 1e-6f) continue;   // skip the work for perspectives that wouldn't contribute

            Matrix4x4 R = LinearAlgebra.RotateXZPlane(perspectiveDirections[j]);
            Vector3 warped = SweepVertex(LinearAlgebra.MultiplyMatrixPoint(R, X));
            sum += w * LinearAlgebra.MultiplyMatrixPoint(R.transpose, warped);
            weightSum += w;
        }
        // Only possible with perspectiveCount = 1 and a vertex directly behind: fall back to one sweep.
        return weightSum > 1e-6f ? sum / weightSum : SweepVertex(X);
    }

    protected float DetermineParameter(Vector3 vertex) => -vertex.z / L;   // signed: negative behind you

    protected Vector3 VerticalOffset(float t0){
        float u = (t0 - T) * L / LVertical;
        Vector3 onCurve  = CalculateBezierCubicCoordinates(u, verticalBezier, LVertical);
        Vector3 straight = new Vector3(0, 0, -u * LVertical);
        return onCurve - straight;
    }
    
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {

    }
}