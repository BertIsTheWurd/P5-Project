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

    public static float LengthSquared(Vector3 v) => (v.x*v.x) + (v.y*v.y) + (v.z*v.z); // sometimes it's more effective than Length()
    
    // Normalize Vector: Returns a vector with the same direction as v, but with a length of 1.
    public static Vector3 Normalize(Vector3 v)
    {
        float len = Length(v);
        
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
    public static Vector3  MultiplyMatrixPoint(Matrix4x4 M, Vector3 point)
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

	// identity matrix with the offset stored in the 4th column. Multiplying a point by it moves the point by that offset. 
	public static Matrix4x4 CreateTranslation(Vector3 offset)
	{	
		Matrix4x4 m = Matrix4x4.identity; // Identity matrix (1 on the diagonal, 0 everywhere else)
		
		// Place the translation values into the 4th column
    	m.m03 = offset.x;
		m.m13 = offset.y;
		m.m23 = offset.z;

        return m;
    }
    
    //4x4 Rotation Matrix around the vertical Y-axis by an angle in radians.
    // Y stays unchanged while X and Z are rotated.
    public static Matrix4x4 CreateRotationY(float angleRad)
    {
        Matrix4x4 m = Matrix4x4.identity;

        float cos = Mathf.Cos(angleRad);
        float sin = Mathf.Sin(angleRad);
        
        // Apply 2D rotation to X and Z axes, keeping Y locked
        // Matrix pos and values from Active rotation formula
        m.m00 = cos;
        m.m02 = sin;
        m.m20 = -sin;
        m.m22 = cos;
        
        return m;
    }
    
    // orientation matrix that points along forward, using up as a reference
    // It makes three perpendicular unit vectors: forward (f), right (r = up × f), and a corrected up (u = f × r), and puts them in the matrix columns.
    public static Matrix4x4 LookRotationMatrix(Vector3 forward, Vector3 up)
    {
        Vector3 f = Normalize(forward); //forward vector has a length of 1
        Vector3 r = Normalize(Cross(up, f)); //vector perpendicular to both vectors
        Vector3 u = Cross(f, r); // both vectors above are normalized, we create a 3rd vector perpendicular to both

        Matrix4x4 m = Matrix4x4.identity;
        
        // Right (x-axis)
        m.m00 = r.x;
        m.m10 = r.y;
        m.m20 = r.z;
        // Up (Y-axis)
        m.m01 = u.x;
        m.m11 = u.y;
        m.m21 = u.z;
        // Forward (Z-axis)
        m.m02 = f.x;
        m.m12 = f.y;
        m.m22 = f.z;

        return m;
    }

    // Inverts a rigid transform (rotation + translation)
    // Matrix form: [R t; 0 1] -> inverse
    public static Matrix4x4 InvertRigidMatrix(Matrix4x4 m)
    {
        Matrix4x4 inv = Matrix4x4.identity;
        
        // Transpose the 3x3 rotation block
        // Diagonal elements stay where they are in the matrix. Non-diagonal elements swap (thereby swapping rows and columns)
        inv.m00 = m.m00;
        inv.m01 = m.m10;
        inv.m02 = m.m20;

        inv.m10 = m.m01;
        inv.m11 = m.m11;
        inv.m12 = m.m21;

        inv.m20 = m.m02;
        inv.m21 = m.m12;
        inv.m22 = m.m22;
        
        // extract translation t from 4th column
        Vector3 t = new Vector3(m.m03, m.m13, m.m23);
        
        // Original does "rotate, then move by t", so to undo it we subtract t
        // in the rotated frame. Rows of inv are already R^t, so each line is (row of R^t) · t, negated
        inv.m03 = -(inv.m00 * t.x + inv.m01 * t.y + inv.m02 * t.z);
        inv.m13 = -(inv.m10 * t.x + inv.m11 * t.y + inv.m12 * t.z);
        inv.m23 = -(inv.m20 * t.x + inv.m21 * t.y + inv.m22 * t.z);

        return inv;
    }

    // Transform a direction vector (rotates and scales, ignores translation)
    public static Vector3 MultiplyMatrixDirection(Matrix4x4 m, Vector3 dir)
    {
        Vector4 homogeneous = new Vector4(dir.x, dir.y, dir.z, 0.0f); //Set w=0 so the translation column is ignored
        Vector4 result = MultiplyMatrixVector(m, homogeneous); //Multiply through the 4x4 matrix
        return new Vector3(result.x, result.y, result.z); //Convert back to 3D vector
    }

    // Generates a 4x4 Scale Matrix from an axis-scaling vector (sx, sy, sz)
    public static Matrix4x4 CreateScale(Vector3 scale)
    {
        Matrix4x4 m = Matrix4x4.identity;

        // Override diagonal entries in matrix (the 1s) for each spatial axis
        m.m00 = scale.x;
        m.m11 = scale.y;
        m.m22 = scale.z;
        // m.m33 remains 1.0f from identity so that w is preserved
        
        return m;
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

