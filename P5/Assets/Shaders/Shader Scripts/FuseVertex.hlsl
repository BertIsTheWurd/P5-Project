struct perspective
{
    float3 perspectiveDirections[8];
    float perspectiveWeights[8];
};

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
    float x = (M[0][0] * v.x) + (M[1][0] * v.y) + (M[2][0] * v.z) + (M[3][0] * v.w);
    float y = (M[0][1] * v.x) + (M[1][1] * v.y) + (M[2][1] * v.z) + (M[3][1] * v.w);
    float z = (M[0][2] * v.x) + (M[1][2] * v.y) + (M[2][2] * v.z) + (M[3][2] * v.w);
    float w = (M[0][3] * v.x) + (M[1][3] * v.y) + (M[2][3] * v.z) + (M[3][3] * v.w);

    return float4(x,y,z,w);
}

//Not opposite version
/*
    float x = (M[0][0] * v.x) + (M[0][1] * v.y) + (M[0][2] * v.z) + (M[0][3] * v.w);
    float y = (M[1][0] * v.x) + (M[1][1] * v.y) + (M[1][2] * v.z) + (M[1][3] * v.w);
    float z = (M[2][0] * v.x) + (M[2][1] * v.y) + (M[2][2] * v.z) + (M[2][3] * v.w);
    float w = (M[3][0] * v.x) + (M[3][1] * v.y) + (M[3][2] * v.z) + (M[3][3] * v.w);
*/
float3 MultiplyMatrixPoint(float4x4 M, float3 p)
{
    float4 homogenous = float4(p.x, p.y, p.z, 1.0);
    float4 results = MultiplyMatrixVector(M, homogenous);
    return float3(results.x, results.y, results.z);
}

float3 MultiplyMatrixPoint3x4(float4x4 M, float3 p)
{
    //Might be wrong, maybe change later
    float x = M[0][0] * p.x + M[1][0] * p.y + M[2][0] * p.z + M[3][0];
    float y = M[0][1] * p.x + M[1][1] * p.y + M[2][1] * p.z + M[3][1];
    float z = M[0][2] * p.x + M[1][2] * p.y + M[2][2] * p.z + M[3][2];
    return float3(x,y,z);
}

float3 SweepVertex(float3 X)
{
    return X;
}

float3 Fusing(perspective pers, float3 p, float weightSum)
{
    float3 sum = float3(0,0,0);
    for (int j = 0; j < 8; j++)
    {
        float4x4 R = RotateXZPlane(pers.perspectiveDirections[j]);
        float3 warped = SweepVertex(MultiplyMatrixPoint(R, p));
        sum += pers.perspectiveWeights[j] * MultiplyMatrixPoint(Transpose(R), warped);
    }

    return sum / weightSum;
}

void FuseVertex_float(float3 X, float weightSum, float4x4 perPak1, float4x4 perPak2, float4x4 toWarp, float4x4 fromWarp, out float3 Warped_X)
{
    perspective pers = unpackMatrix(perPak1, perPak2);
    float3 p = MultiplyMatrixPoint3x4(toWarp, X);
    Warped_X = MultiplyMatrixPoint3x4(fromWarp, Fusing(pers, p, weightSum));
}



