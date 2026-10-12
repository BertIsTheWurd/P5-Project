using UnityEngine;

public class MathTester : MonoBehaviour
{
    [Header("Vector Test Inputs")]
    [SerializeField] private Vector3 testVector = new Vector3(3f, 4f, 0f);
    [SerializeField] private Vector3 vectorA = new Vector3(1f, 0f, 0f);
    [SerializeField] private Vector3 vectorB = new Vector3(0f, 1f, 0f);

    [Header("Matrix Test Inputs")]
    [SerializeField] private Vector3 pointToTransform = new Vector3(1f, 2f, 3f);
    [SerializeField] private Vector3 dirToTransform = new Vector3(0f, 0f, 1f);
    [SerializeField] private Vector3 translationOffset = new Vector3(10f, 20f, 30f);
    [SerializeField] private Vector3 scaleVector = new Vector3(2f, 0.5f, 3f);
    [SerializeField] private float rotationAngleDeg = 90f;

    void Start()
    {
        RunTests();
    }

    public void RunTests()
    {
        Debug.Log("================ STARTING LINEAR ALGEBRA TESTS ================");

        // ------------------ 1. VECTOR TESTS ------------------
        float len = LinearAlgebra.Length(testVector);
        float unityLen = testVector.magnitude;
        Debug.Log($"[Length] Mine: {len:F4} | Unity: {unityLen:F4}");

        Vector3 norm = LinearAlgebra.Normalize(testVector);
        Vector3 unityNorm = testVector.normalized;
        Debug.Log($"[Normalize] Mine: {norm} | Unity: {unityNorm}");

        float dot = LinearAlgebra.Dot(vectorA, vectorB);
        float unityDot = Vector3.Dot(vectorA, vectorB);
        Debug.Log($"[Dot Product] Mine: {dot} | Unity: {unityDot}");

        Vector3 cross = LinearAlgebra.Cross(vectorA, vectorB);
        Vector3 unityCross = Vector3.Cross(vectorA, vectorB);
        Debug.Log($"[Cross Product] Mine: {cross} | Unity: {unityCross}");


        // ------------------ 2. TRANSLATION & SCALE TESTS ------------------
        // Test your CreateTranslation
        Matrix4x4 myTransMat = LinearAlgebra.CreateTranslation(translationOffset);
        Vector3 myTransPoint = LinearAlgebra.MultiplyMatrixPoint(myTransMat, pointToTransform);
        Debug.Log($"[CreateTranslation Point] Original: {pointToTransform} -> Result: {myTransPoint}");

        // Test your CreateScale
        Matrix4x4 myScaleMat = LinearAlgebra.CreateScale(scaleVector);
        Vector3 myScaledPoint = LinearAlgebra.MultiplyMatrixPoint(myScaleMat, pointToTransform);
        Debug.Log($"[CreateScale Point] Original: {pointToTransform} -> Result: {myScaledPoint}");


        // ------------------ 3. POINT VS DIRECTION (w=1 vs w=0) ------------------
        // Translating a point should move it; translating a direction should NOT move it
        Vector3 movedPoint = LinearAlgebra.MultiplyMatrixPoint(myTransMat, pointToTransform);
        Vector3 unchangedDir = LinearAlgebra.MultiplyMatrixDirection(myTransMat, dirToTransform);
        Debug.Log($"[Point vs Direction under Translation]");
        Debug.Log($"  Point shifted by offset: {movedPoint} (Expected: {pointToTransform + translationOffset})");
        Debug.Log($"  Direction ignores offset: {unchangedDir} (Expected: {dirToTransform})");


        // ------------------ 4. ROTATION Y TEST ------------------
        float angleRad = rotationAngleDeg * Mathf.Deg2Rad;
        Matrix4x4 myRotY = LinearAlgebra.CreateRotationY(angleRad);
        
        // Rotating (0, 0, 1) by 90 degrees around Y should point along +X (1, 0, 0)
        Vector3 rotatedDir = LinearAlgebra.MultiplyMatrixDirection(myRotY, new Vector3(0f, 0f, 1f));
        Debug.Log($"[Rotation Y ({rotationAngleDeg}°)] (0,0,1) rotated -> {rotatedDir}");


        // ------------------ 5. MATRIX MULTIPLICATION (A * B) ------------------
        // Combine Translation then Scale
        Matrix4x4 combinedMine = LinearAlgebra.MultiplyMatrixMatrix(myTransMat, myScaleMat);
        Matrix4x4 combinedUnity = myTransMat * myScaleMat;
        Vector3 combinedPoint = LinearAlgebra.MultiplyMatrixPoint(combinedMine, pointToTransform);
        Vector3 unityCombinedPoint = combinedUnity.MultiplyPoint3x4(pointToTransform);
        Debug.Log($"[Matrix * Matrix] Mine: {combinedPoint} | Unity: {unityCombinedPoint}");


        // ------------------ 6. LOOK ROTATION MATRIX (Basis) ------------------
        Vector3 forwardTarget = new Vector3(1f, 0f, 1f); // Diagonal forward
        Matrix4x4 lookMat = LinearAlgebra.LookRotationMatrix(forwardTarget, Vector3.up);
        
        // If we transform local forward (0,0,1) through lookMat, it should equal normalized forwardTarget
        Vector3 transformedForward = LinearAlgebra.MultiplyMatrixDirection(lookMat, new Vector3(0f, 0f, 1f));
        Vector3 expectedForward = LinearAlgebra.Normalize(forwardTarget);
        Debug.Log($"[LookRotation] Result Forward: {transformedForward} | Expected: {expectedForward}");


        // ------------------ 7. RIGID INVERSION (M * M^-1 = Identity) ------------------
        // Build a combined transform M = Translation * Rotation
        Matrix4x4 originalM = LinearAlgebra.MultiplyMatrixMatrix(myTransMat, myRotY);
        Matrix4x4 inverseM = LinearAlgebra.InvertRigidMatrix(originalM);

        // Apply forward then backward: original point -> warped point -> restored point
        Vector3 warpedPoint = LinearAlgebra.MultiplyMatrixPoint(originalM, pointToTransform);
        Vector3 restoredPoint = LinearAlgebra.MultiplyMatrixPoint(inverseM, warpedPoint);
        Debug.Log($"[InvertRigidMatrix] Start: {pointToTransform} -> Warped: {warpedPoint} -> Restored: {restoredPoint}");

        Debug.Log("================ ALL TESTS COMPLETED ================");
    }
}