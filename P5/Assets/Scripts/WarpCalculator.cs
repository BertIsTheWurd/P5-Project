using UnityEngine;

public class WarpCalculator : BaseMathFormulas // Inherits MonoBehaviour from BaseMathFormulas
{
    [SerializeField] float r; //radius in meters
    [SerializeField, Range(1f, 90f)] float circularArchAngle = 90f; // angle  of circular arch
    float thetaRad => circularArchAngle * Mathf.Deg2Rad; // in radians
    private float h; // h is the length of both control point handles
    float L => thetaRad * r;
    cubicBezierControlPoints baseBezier; // the bezier all others are defined by
    
    //stuff for MakeBezierPerspectives():
    cubicBezierControlPoints[] bezierPerspectives; // array of bezier control point struct
    Vector3[] perspectiveDirections;   // v_i
    float[] perspectiveWeights;        // w_i
    float weightSum;                   // sum of w_i

    void Awake(){
        h = 4f/3f * r * Mathf.Tan(thetaRad/4f);
        // h is the length of both control point handles
    }


    void BaseBezierCurve(){
        baseBezier.p_0 = Vector3.zero; // camera sits at the origin of camera space
        baseBezier.p_1 = baseBezier.p_0 + h * new Vector3(0, 0, -1); // dirion user is looking in camera space times handle length
        baseBezier.p_3 = new Vector3(r*(1-Mathf.Cos(thetaRad)), 0, -r*Mathf.Sin(thetaRad));
        baseBezier.p_2 = baseBezier.p_3 - h * new Vector3(Mathf.Sin(thetaRad), 0, -Mathf.Cos(thetaRad));
    } 

    void MakeBezierPerspectives(int m){
        bezierPerspectives   = new cubicBezierControlPoints[m];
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

            bezierPerspectives[i] = new cubicBezierControlPoints(
                yaw * baseBezier.p_0,
                yaw * baseBezier.p_1,
                yaw * baseBezier.p_2,
                yaw * baseBezier.p_3);
        }
    }

    void CalculateJacobian(float t0, cubicBezierControlPoints cp){ //work in progress
        Vector3 zb = -CalculateBezierCubicDerivative(t0, cp).normalized;
        Vector3 xb = Vector3.Cross(zb, Vector3.up).normalized;
        Vector3 yb = Vector3.Cross(zb, xb);


    }
    
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        BaseBezierCurve();
    }
}
