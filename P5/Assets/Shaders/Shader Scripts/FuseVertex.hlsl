//Basic test function
struct perspective
{
    float3 perspectiveDirections[8];
    float perspectiveWeights[8];
};

float3 sineWave(float3 X)
{
    return float3(X.x, sin(length(X)), X.z);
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

void FuseVertex_float(float3 X, float weightSum, float4x4 perPak1, float4x4 perPak2 , out float3 Warped_X)
{
    perspective pers = unpackMatrix(perPak1, perPak2);
    
    Warped_X = float3(0,0,0);
    for (int j = 0; j < 8; j++)

    Warped_X = Warped_X / weightSum;
}

