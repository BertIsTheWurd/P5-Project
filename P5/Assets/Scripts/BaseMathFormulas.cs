using UnityEngine;
using System;  

public class BaseMathFormulas : MonoBehaviour //Some crude mathematical non matrix and vector operations 
{
    float stepSize = float.Epsilon; //equivlant to ∆t

    float Deriviative(float x, Func<float, float> mathFunction){ //uses math function with float parameter and return type
        float difference = mathFunction(x + stepSize) - mathFunction(x);
        return difference/stepSize; //calculates derivative at x    
    }
    
    float CalculateBezierCubicCoordinate(float t, float p_0, float p_1, float p_2, float p_3){ //using polynomial coefficients
        float a = t * (-3 * p_0 + 3 * p_1); //t
        float b = t * t * (3 * p_0 - 6 * p_1 + 3 * p_2); //t^2
        float c = t * t * t * (-p_0 + 3 * p_1 - 3 * p_2 + p_3); //t^3
        return p_0 + a + b + c;
    }
}
