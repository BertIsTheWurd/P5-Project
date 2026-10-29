#ifndef FUSE_VERTEX_INCLUDED
#define FUSE_VERTEX_INCLUDED

float4x4 _toWarp;
float4x4 _fromWarp;

// Sharpness of the multiperspective weights, set globally from WarpCalculator.
// 2 = original (1 + cos)^2. Lower values = wider weights, softer blend between perspectives.
float _WeightExponent;

struct perspective
{
    float3 perspectiveDirections[8];
    float perspectiveWeights[8];
};

//Data structure for a cubic bezier curve
struct cubicBezierControlPoints
{
    float3 p0;
    float3 p1;
    float3 p2;
    float3 p3;
};

//Standard cubic bezier polynomial, returns the point on the curve at parameter t
float3 CubicPolynomial(float t, cubicBezierControlPoints cbp) 
{
    float3 a = t * (-3 * cbp.p0 + 3 * cbp.p1); //t
    float3 b = t * t * (3 * cbp.p0 - 6 * cbp.p1 + 3 * cbp.p2); //t^2
    float3 c = t * t * t * (-cbp.p0 + 3 * cbp.p1 - 3 * cbp.p2 + cbp.p3); //t^3
    return cbp.p0 + a + b + c;
}

//Standard cubic bezier polynomial in analytical form with one derivative 
float3 CubicPolynomialDerivative(float t, cubicBezierControlPoints cbp) 
{
    float3 b = -3 * cbp.p0 + 3 * cbp.p1;
    float3 c = 3 * cbp.p0 - 6 * cbp.p1 + 3 * cbp.p2;
    float3 d = -cbp.p0 + 3 * cbp.p1 - 3 * cbp.p2 + cbp.p3;
    return b + 2 * t * c + 3 * t * t * d;
}

//Calculated the derivative of the cubic bezier curve at parameter t, which gives the tangent vector at that point
float3 CalculateBezierCubicDerivative(float t, cubicBezierControlPoints cbp)
{
    if (t < 0) t = -t;                                   // d/dt[-b(-t)] = b'(-t)            
    if (t > 1) return CubicPolynomialDerivative(1, cbp); // direction only; it gets normalized
    return CubicPolynomialDerivative(t, cbp);                            
}

//Calculates the point on the bezier curve at parameter t, extrapolating if t is outside [0,1]
float3 CalculateBezierCubicCoordinates(float t, cubicBezierControlPoints cbp, float L)
{
    float s = 1.0f;
    if (t < 0.0f) { s = -1.0f; t = -t; }   // -b(-t)
    if (t > 1.0f) return s * (CubicPolynomial(1.0f, cbp) + (t - 1.0f) * L * normalize(CalculateBezierCubicDerivative(1.0f, cbp)));
    return s * CubicPolynomial(t, cbp);
}

//Translates 2 4x4 Matrixes into the two arrays needed
//Can't wait to learn HLSL has a native version of doing this
perspective unpackMatrix(float4x4 matrix1, float4x4 matrix2)
{
    perspective temp;

    for (int i = 0; i < 8; i++)
    {
        int k = 0;
        int j = i;

        if (i > 3)
        {
            j -= 4;
            k += 1;
        }

        temp.perspectiveDirections[i] = float3(matrix1[j][k], matrix1[j][k+2], matrix2[j][k]);
        temp.perspectiveWeights[i] = matrix2[j][k+2];
    }

    return temp;
}

float4x4 Transpose(float4x4 m)
{
    float4x4 temp;
    for (int i = 0; i < 4; i++)
    {
        for (int j = 0; j < 4; j++)
        {
            temp[i][j] = m[j][i];
        }
    }

    return temp;
}

float LengthSquared(float3 v)
{
    return v.x * v.x + v.y * v.y + v.z * v.z;
}

float4x4 Identity4x4()
{
    float4x4 temp =
    {
        1,0,0,0,
        0,1,0,0,
        0,0,1,0,
        0,0,0,1
    };
    return temp;
}

float4x4 RotateXZPlane(float3 v)
{
    float4x4 m =
    {-v.z,0,v.x, 0,
      0,  1,0,   0,
     -v.x,0,-v.z,0,
      0,  0,0,   1};
    return m;
}

float4 MultiplyMatrixVector(float4x4 M, float4 v)
{
    //Order here is the opposite of LinearAlgebra. Hopefully that's right.
    /*
    float x = (M[0][0] * v.x) + (M[1][0] * v.y) + (M[2][0] * v.z) + (M[3][0] * v.w);
    float y = (M[0][1] * v.x) + (M[1][1] * v.y) + (M[2][1] * v.z) + (M[3][1] * v.w);
    float z = (M[0][2] * v.x) + (M[1][2] * v.y) + (M[2][2] * v.z) + (M[3][2] * v.w);
    float w = (M[0][3] * v.x) + (M[1][3] * v.y) + (M[2][3] * v.z) + (M[3][3] * v.w);
    */
    
    //Not opposite version
    float x = (M[0][0] * v.x) + (M[0][1] * v.y) + (M[0][2] * v.z) + (M[0][3] * v.w);
    float y = (M[1][0] * v.x) + (M[1][1] * v.y) + (M[1][2] * v.z) + (M[1][3] * v.w);
    float z = (M[2][0] * v.x) + (M[2][1] * v.y) + (M[2][2] * v.z) + (M[2][3] * v.w);
    float w = (M[3][0] * v.x) + (M[3][1] * v.y) + (M[3][2] * v.z) + (M[3][3] * v.w);

    return float4(x,y,z,w);
}

float3 MultiplyMatrixPoint(float4x4 M, float3 p)
{
    float4 homogenous = float4(p.x, p.y, p.z, 1.0);
    float4 results = MultiplyMatrixVector(M, homogenous);
    return float3(results.x, results.y, results.z);
}

float3 MultiplyMatrixPoint3x4(float4x4 M, float3 p)
{
    float x = M[0][0] * p.x + M[0][1] * p.y + M[0][2] * p.z + M[0][3];
    float y = M[1][0] * p.x + M[1][1] * p.y + M[1][2] * p.z + M[1][3];
    float z = M[2][0] * p.x + M[2][1] * p.y + M[2][2] * p.z + M[2][3];
    return float3(x, y, z);
}

float3 GetCollumn(float4x4 M, int index)
{
    //Another place where row/collumn could be mixed up
    return float3 ( M[0][index], M[1][index], M[2][index] );
}

cubicBezierControlPoints MatrixToControlPoints(float4x4 M)
{
    //This too :D
    cubicBezierControlPoints controlPoints;
    controlPoints.p0 = float3(M[0][0], M[1][0], M[2][0]);
    controlPoints.p1 = float3(M[0][1], M[1][1], M[2][1]);
    controlPoints.p2 = float3(M[0][2], M[1][2], M[2][2]);
    controlPoints.p3 = float3(M[0][3], M[1][3], M[2][3]);
    return controlPoints;
}

float DetermineParameter(float3 vertex, float L)
{
    return -vertex.z / L;
}

float4x4 CalculateJacobian(float t0, cubicBezierControlPoints cbp)
{
    float3 tangent = CalculateBezierCubicDerivative(t0, cbp);
    if (LengthSquared(tangent) < 1e-10f) return Identity4x4();
    
    float3 zb = normalize(-tangent);

    float3 right = cross(float3(0,1,0), zb);
    if (LengthSquared(right) < 1e-10f) return Identity4x4();

    float3 xb = normalize(right);
    float3 yb = cross(zb, xb);

    float4x4 jacobian =
        {xb.x, yb.x, zb.x, 0,
         xb.y, yb.y, zb.y, 0,
         xb.z, yb.z, zb.z, 0,
         0,    0,    0,    1};
    return jacobian;
}

//cubicBezierControlPoints BuildVerticalCurve()
//{
//    float c = cos(verticalThetaRad);
//    float s = sin(verticalThetaRad);
//
//    float3 p0 = float3(0,0,0);
//    float3 p1 = verticalH * float3(0, 0, -1);
//    float3 p3 = float3(0, verticalRadius * (1 - c), -verticalRadius * s);
//    float3 p2 = p3 - verticalH * float3(0, s, -c); 
//
//    return cubicBezierControlPoints(p0, p1, p2, p3);
//}

float3 VerticalOffset(float t0, float L, float T, float LVertical, cubicBezierControlPoints verticalBezier)
{
    float u = (t0 - T) * L / LVertical;
    float3 onCurve = CalculateBezierCubicCoordinates(u, verticalBezier, LVertical);
    float3 straight = float3(0,0,-u * LVertical);
    return onCurve - straight;
}

float3 SweepVertex(float3 X, float L,float T, cubicBezierControlPoints baseBezier, bool verticalBend, float LVertical, cubicBezierControlPoints verticalBezier)
{
    float t0 = DetermineParameter(X, L);
    float4x4 J = CalculateJacobian(t0, baseBezier);
    float3 xb = GetCollumn(J, 0);
    float3 yb = GetCollumn(J, 1);
    float3 result = CalculateBezierCubicCoordinates(t0, baseBezier, L) + X.x * xb + X.y * yb;
    if(t0 > T && verticalBend)
    {
        result += VerticalOffset(t0, L, T, LVertical, verticalBezier);
    }
    return result;
}

float3 Fusing(perspective pers, float3 p, float L, float T, cubicBezierControlPoints baseBezier, bool verticalBend, float LVertical, cubicBezierControlPoints verticalBezier)
{
    //Replaced weightSum with wSum
    float3 sum = float3(0,0,0);
    float3 flat = float3(p.x, 0, p.z); //Newly added
    float3 d = LengthSquared(flat) > 1e-8 ? normalize(flat) : float3(0,0,0); //Newly added
    float weightExp = _WeightExponent > 0 ? _WeightExponent : 2.0;
    float wSum = 0; //Newly added
    for (int j = 0; j < 8; j++)
    {
        float4x4 R = RotateXZPlane(pers.perspectiveDirections[j]);
        float3 warped = SweepVertex(MultiplyMatrixPoint(R, p), L, T, baseBezier, verticalBend, LVertical, verticalBezier);
        float c = max(0, 1 + dot(pers.perspectiveDirections[j], d));
        float w = pow(c, weightExp);   // weight: higher exponent = sharper, lower = wider
        wSum += w; //Newly added
        sum += w * MultiplyMatrixPoint(Transpose(R), warped);
    }

    return sum / wSum; //Changed from weightSum
}

//Removed weightSum parameter
void FuseVertex_float(float3 X, float4x4 perPak1, float4x4 perPak2,
    float L, float T, float4x4 baseBezier, bool verticalBend, float LVertical, float4x4 mVerticalBezier, out float3 Warped_X)
{
    //Debug Lines
    /*
    _toWarp = float4x4 (1,0,0,0,
                        0,1,0,0,
                         0,0,1,0,
                          0,0,0,1);
    _fromWarp = float4x4 (1,0,0,0,
                        0,1,0,0,
                         0,0,1,0,
                          0,0,0,1); 
    */
    
    
    
    perspective pers = unpackMatrix(perPak1, perPak2);
    cubicBezierControlPoints cbp = MatrixToControlPoints(baseBezier);
    cubicBezierControlPoints verticalBezier = MatrixToControlPoints(mVerticalBezier);
    float3 p = MultiplyMatrixPoint3x4(_toWarp, X);
    Warped_X = MultiplyMatrixPoint3x4(_fromWarp, Fusing(pers, p, L, T, cbp, verticalBend, LVertical, verticalBezier));
}

#endif



