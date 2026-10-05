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

    struct cubicBezierControlPoints //Can be used for both x, y and z control points for a cubic bezier 
    {
        public float p_0 { get; set; }
        public float p_1 { get; set; }
        public float p_2 { get; set; }
        public float p_3 { get; set; }

        public cubicBezierControlPoints(float p0, float p1, float p2, float p3)
        {
            p_0 = p0;
            p_1 = p1;
            p_2 = p2;
            p_3 = p3;
        }
    }
    
    float CubicPolynomial(float t, cubicBezierControlPoints cp){ //using polynomial coefficients
        float a = t * (-3 * cp.p_0 + 3 * cp.p_1); //t
        float b = t * t * (3 * cp.p_0 - 6 * cp.p_1 + 3 * cp.p_2); //t^2
        float c = t * t * t * (-cp.p_0 + 3 * cp.p_1 - 3 * cp.p_2 + cp.p_3); //t^3
        return cp.p_0 + a + b + c; 
    }

    float CubicPolynomialDerivative(float t, cubicBezierControlPoints cp){ //taking the derivative/velocity of a normal bezier curve
        float b = -3 * cp.p_0 + 3 * cp.p_1;
        float c = 3 * cp.p_0 - 6 * cp.p_1 + 3 * cp.p_2;
        float d = -cp.p_0 + 3 * cp.p_1 - 3 * cp.p_2 + cp.p_3;
        return b + 2 * t * c + 3 * t * t * d;
    }  

    float CubicPolynomialSecondDerivative(float t, cubicBezierControlPoints cp){ //second derivative or acceleration of bezier curve
        float c = 3 * cp.p_0 - 6 * cp.p_1 + 3 * cp.p_2;
        float d = -cp.p_0 + 3 * cp.p_1 - 3 * cp.p_2 + cp.p_3;
        return 2 * c + 6 * t * d;
    }

    float CalculateBezierCubicCoordinates(float t, cubicBezierControlPoints cp){ //the entire b(t) mathematical function for its three periods
        if (t < 0){
            return -CubicPolynomial(-t, cp);
        }
        else if (t > 1){
            return CubicPolynomial(1, cp) - (t - 1) * CubicPolynomialDerivative(1, cp);
        }
        else{
            return CubicPolynomial(t, cp);
        }
    }
}