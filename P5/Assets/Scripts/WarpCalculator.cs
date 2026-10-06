using UnityEngine;

public class WarpCalculator : BaseMathFormulas // Inherits MonoBehaviour from BaseMathFormulas
{
    [SerializeField] float r; //radius in meters
    [SerializeField, Range(1f, 90f)] float openingAngleDegrees = 90f;
    float thetaRad => openingAngleDegrees * Mathf.Deg2Rad;
    private float h;

    void Awake(){
        h = 4f/3f * r * Mathf.Tan(thetaRad/4f);
        // h is the length of both control point handles
    }

    cubicBezierControlPoints baseBezier = new cubicBezierControlPoints();

    void BaseBezierCirve(){
        baseBezier.p_0 = LocationManager.IRLPos;
        baseBezier.p_1 = baseBezier.p_0 + h * new Vector3(0, 0, -1); // dirion user is looking in camera space times handle length
        baseBezier.p_3 = new Vector3(r*(1-Mathf.Cos(thetaRad)), 0, -r*Mathf.Sin(thetaRad));
        baseBezier.p_2 = baseBezier.p_3 - h * new Vector3(Mathf.Sin(thetaRad), 0, -Mathf.Cos(thetaRad));
    } 

    cubicBezierControlPoints[] BezierPerspectives;
    
    void MakeBezierPerspectives(int i){
        BezierPerspectives = new cubicBezierControlPoints[i]; // every element starts with Vector3.zero
    }
    
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        BaseBezierCirve();
    }
}
