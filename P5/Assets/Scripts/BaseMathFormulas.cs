using UnityEngine;
using System;  

public class BaseMathFormulas //Some crude mathematical non matrix and vector operations 
{
    //float stepSize = float.Epsilon; //equivlant to ∆t
//
    //float Deriviative(float x, Func<float, float> mathFunction){ //uses math function with float parameter and return type
    //    float difference = mathFunction(x + stepSize) - mathFunction(x);
    //    return difference/stepSize; //calculates derivative at x    
    //}
    
    float CubicPolynomial(float t, float p_0, float p_1, float p_2, float p_3){ //using polynomial coefficients
        float a = t * (-3 * p_0 + 3 * p_1); //t
        float b = t * t * (3 * p_0 - 6 * p_1 + 3 * p_2); //t^2
        float c = t * t * t * (-p_0 + 3 * p_1 - 3 * p_2 + p_3); //t^3
        return p_0 + a + b + c;
    }

    float CubicPolynomialDerivative(float t, float p_0, float p_1, float p_2, float p_3){ //taking the derivative/velocity of a normal bezier curve
        float b = -3 * p_0 + 3 * p_1;
        float c = 3 * p_0 - 6 * p_1 + 3 * p_2;
        float d = -p_0 + 3 * p_1 - 3 * p_2 + p_3;
        return b + 2 * t * c + 3 * t * t * d;
    }  

    float CubicPolynomialSecondDerivative(float t, float p_0, float p_1, float p_2, float p_3){ //second derivative or acceleration of bezier curve
        float c = 3 * p_0 - 6 * p_1 + 3 * p_2;
        float d = -p_0 + 3 * p_1 - 3 * p_2 + p_3;
        return 2 * c + 6 * t * d;
    }

    float CalculateBezierCubicCoordinates(float t, float p_0, float p_1, float p_2, float p_3){
        if (t < 0){
            return -CubicPolynomial(-t, p_0, p_1, p_2, p_3);
        }
        else if (t > 1){
            return CubicPolynomial(1, p_0, p_1, p_2, p_3) - (t - 1) * CubicPolynomialDerivative(1, p_0, p_1, p_2, p_3);
        }
        else{
            return CubicPolynomial(t, p_0, p_1, p_2, p_3);
        }
    }
}