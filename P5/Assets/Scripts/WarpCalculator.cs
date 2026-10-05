using UnityEngine;

public class WarpCalculator : BaseMathFormulas // Inherits MonoBehaviour from BaseMathFormulas
{
    //[SerializeField] private LocationManager locationManager; // drag the GameObject with LocationManager here in the Inspector
    cubicBezierControlPoints baseBezier = new cubicBezierControlPoints();
    void BaseBezierCirve(){
        
        baseBezier.p_0 = LocationManager.IRLPos;
        //baseBezier.p_1 = 1;
        //baseBezier.p_2 = 1;
        //baseBezier.p_3 = 1;
    } 

    //cubicBezierControlPoints yeetus(){
    //    
    //}
    
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
