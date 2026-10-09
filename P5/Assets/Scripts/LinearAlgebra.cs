using UnityEngine;


//Global math method toolbox, static class for this
public static class LinearAlgebra
{
    // VECTOR METHODS
    // 3D Vector Length: sqrt(x^2 + y^2 + z^2)
    public static float Length(Vector3 v)
    {
        return Mathf.Sqrt((v.x * v.x) + (v.y * v.y) + (v.z * v.z));
    }

    public static float LengthSquared(Vector3 v) => (v.x*v.x) + (v.y*v.y) + (v.z*v.z); // more effective than Length()
    
    // Normalize Vector: Returns a vector with the same direction as v, but with a length of 1.
    public static Vector3 Normalize(Vector3 v)
    {
        //float len = Length(v);
        float len = LengthSquared(v); // Length() uses Mathf.Sqrt which is unnecesary
        
        // Avoid dividing by zero if the vector has no length
        if (len > 0.00001f)
        {
            return new Vector3(v.x / len, v.y / len, v.z /len);
        }
        return Vector3.zero;
    }

    // Calculates dot product between vector a and b
    public static float Dot(Vector3 a,Vector3 b)
    {
        return (a.x * b.x) + (a.y * b.y) + (a.z * b.z);
    }

    //Calculates crossproduct (a x b), returns vector perpendicular on both a and b 
    public static Vector3 Cross(Vector3 a, Vector3 b)
    {
        float x = (a.y * b.z) - (a.z * b.y);
        float y = (a.z * b.x) - (a.x * b.z);
        float z = (a.x * b.y) - (a.y * b.x);

        return new Vector3(x, y, z);
    }

    // MATRIX METHODS
    // Multiplies 4x4 matrix M with homogenous vector c (4x1)
    public static Vector4 MultiplyMatrixVector(Matrix4x4 M, Vector4 v)
    {
        float x = (M.m00 * v.x) + (M.m01 * v.y) + (M.m02 * v.z) + (M.m03 * v.w);
        float y = (M.m10 * v.x) + (M.m11 * v.y) + (M.m12 * v.z) + (M.m13 * v.w);
        float z = (M.m20 * v.x) + (M.m21 * v.y) + (M.m22 * v.z) + (M.m23 * v.w);
        float w = (M.m30 * v.x) + (M.m31 * v.y) + (M.m32 * v.z) + (M.m33 * v.w);
        
        return new Vector4(x, y, z, w);
    }
    
    // Transform 3D point 
    public static Vector3 MultiplyMatrixPoint(Matrix4x4 M, Vector3 point)
    {
        Vector4 homogeneous = new Vector4(point.x, point.y, point.z, 1.0f); //take 3D vector and adds 4th value w=1
        Vector4 result = MultiplyMatrixVector(M, homogeneous); // takes 4x4 Matrix and 4D vector into multiplication method
        return new Vector3(result.x, result.y, result.z); //Converts result back to 3D vector
    }

    //Multiplies two 4x4 Matrices A and B. C = A * B
    public static Matrix4x4 MultiplyMatrixMatrix(Matrix4x4 A, Matrix4x4 B)
    {
        Matrix4x4 result = new Matrix4x4();  // new 4x4 matrix instatiated, filled with zeros
            
            // Loop over every row of A
            for (int row = 0; row < 4; row++)
            {
                // Loop over every row of B
                for (int col = 0; col < 4; col++)
                {
                    //Dot product of row of A and column of B
                    float sum = (A[row, 0] * B[0, col]) 
                                + (A[row, 1] * B[1, col])
                                + (A[row, 2] * B[2, col])
                                + (A[row, 3] * B[3, col]);
                    
                    result [row, col] = sum;
                }
            }
            return result;
    }

    public static Matrix4x4 RotateXZPlane(Vector3 v){ //R_i
        Matrix4x4 m = Matrix4x4.identity;
        m.SetColumn(0, new Vector4(-v.z, 0f,  v.x, 0f));
        m.SetColumn(1, new Vector4( 0f, 1f,   0f, 0f));
        m.SetColumn(2, new Vector4(-v.x, 0f, -v.z, 0f));
        return m;
    }

    public static Matrix4x4 InverseRotateXZPlane(Vector3 v){ //R_i^-1
        Matrix4x4 m = Matrix4x4.identity;
        m.SetColumn(0, new Vector4(-v.z, 0f,  -v.x, 0f));
        m.SetColumn(1, new Vector4( 0f, 1f,   0f, 0f));
        m.SetColumn(2, new Vector4(v.x, 0f, -v.z, 0f));
        return m;
    }
    
}