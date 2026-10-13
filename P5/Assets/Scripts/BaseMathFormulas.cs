using UnityEngine;
using System;  

public class BaseMathFormulas : MonoBehaviour //Some crude mathematical non matrix and vector operations 
{
    //float stepSize = float.Epsilon; //equivlant to ∆t
//
    //float Deriviative(float x, Func<float, float> mathFunction){ //uses math function with float parameter and return type
    //    float difference = mathFunction(x + stepSize) - mathFunction(x);
    //    return difference/stepSize; //calculates derivative at x    
    //}
        
    protected struct cubicBezierControlPoints //Can be used for both x, y and z control points for a cubic bezier 
    {
        public Vector3 p_0 { get; set; }
        public Vector3 p_1 { get; set; }
        public Vector3 p_2 { get; set; }
        public Vector3 p_3 { get; set; }

        public cubicBezierControlPoints(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) //control points as vector3 coordinates
        {
            p_0 = p0; 
            p_1 = p1;
            p_2 = p2;
            p_3 = p3;
        }
    }

    protected Vector3 CubicPolynomial(float t, cubicBezierControlPoints cp){ //using polynomial coefficients
        Vector3 a = t * (-3 * cp.p_0 + 3 * cp.p_1); //t
        Vector3 b = t * t * (3 * cp.p_0 - 6 * cp.p_1 + 3 * cp.p_2); //t^2
        Vector3 c = t * t * t * (-cp.p_0 + 3 * cp.p_1 - 3 * cp.p_2 + cp.p_3); //t^3
        return cp.p_0 + a + b + c;
    }

    protected Vector3 CubicPolynomialDerivative(float t, cubicBezierControlPoints cp){ //taking the derivative/velocity of a normal bezier curve
        Vector3 b = -3 * cp.p_0 + 3 * cp.p_1;
        Vector3 c = 3 * cp.p_0 - 6 * cp.p_1 + 3 * cp.p_2;
        Vector3 d = -cp.p_0 + 3 * cp.p_1 - 3 * cp.p_2 + cp.p_3;
        return b + 2 * t * c + 3 * t * t * d;
    }  

    protected Vector3 CubicPolynomialSecondDerivative(float t, cubicBezierControlPoints cp){ //second derivative or acceleration of bezier curve
        Vector3 c = 3 * cp.p_0 - 6 * cp.p_1 + 3 * cp.p_2;
        Vector3 d = -cp.p_0 + 3 * cp.p_1 - 3 * cp.p_2 + cp.p_3;
        return 2 * c + 6 * t * d;
    }

    //protected Vector3 CalculateBezierCubicCoordinates(float t, cubicBezierControlPoints cp){ //the entire b(t) mathematical function for its three periods
    //    if (t < 0){
    //        return -CubicPolynomial(-t, cp);
    //    }
    //    else if (t > 1){
    //        return CubicPolynomial(1, cp) - (t - 1) * CubicPolynomialDerivative(1, cp);
    //    }
    //    else{
    //        return CubicPolynomial(t, cp);
    //    }
    //}

    protected Vector3 CalculateBezierCubicCoordinates(float t, cubicBezierControlPoints cp, float L){
        if (t < 0) return -CalculateBezierCubicCoordinates(-t, cp, L);

        if (t > 1) return CubicPolynomial(1f, cp) + (t - 1f) * L * LinearAlgebra.Normalize(CubicPolynomialDerivative(1f, cp));

        return CubicPolynomial(t, cp);
    }

    //protected Vector3 CalculateBezierCubicDerivative(float t, cubicBezierControlPoints cp){ //the entire b'(t) mathematical function for its three periods
    //    if (t < 0){
    //        // d/dt [ -b(-t) ] = +b'(-t)
    //        return CubicPolynomialDerivative(-t, cp);
    //    }
    //    else if (t > 1){
    //        // d/dt [ b(1) - (t-1)·b'(1) ] = -b'(1)   (constant)
    //        return -CubicPolynomialDerivative(1f, cp);
    //    }
    //    else{
    //        return CubicPolynomialDerivative(t, cp);
    //    }
    //}

    protected Vector3 CalculateBezierCubicDerivative(float t, cubicBezierControlPoints cp){
        if (t < 0) return CalculateBezierCubicDerivative(-t, cp);   // d/dt[-b(-t)] = b'(-t)

        if (t > 1) return CubicPolynomialDerivative(1f, cp);        // direction only; it gets normalized
        
        return CubicPolynomialDerivative(t, cp);
    }
}