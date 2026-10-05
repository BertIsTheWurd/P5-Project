using UnityEngine;

public class MathTester : MonoBehaviour
{
    [SerializeField] private Vector3 testVector;
    [SerializeField] private Vector3 vectorA;
    [SerializeField] private Vector3 vectorB;
    
    [SerializeField] private Vector3 pointToTransform;
    
    void Start()
    {
        RunTests();
    }

    public void RunTests()
    {
        //VECTOR TESTS
        //lenght 
        float len = LinearAlgebra.Length(testVector);
        Debug.Log($"[Length of {testVector}] = {len}");
        
        //normalize 
        Vector3 norm = LinearAlgebra.Normalize(testVector);
        float normLen = LinearAlgebra.Length(norm);
        Debug.Log($"[Normalize of {testVector}] Result = {norm}, Normalized Length = {normLen:F4}");
        
        //dot product
        float dotResult = LinearAlgebra.Dot(vectorA, vectorB);
        Debug.Log($"[Dot Product] {vectorA} · {v	ectorB} = {dotResult}");
        
        //cross product
        Vector3 crossResult = LinearAlgebra.Cross(vectorA, vectorB);
        Debug.Log($"[Cross Product] {vectorA} x {vectorB} = {crossResult}");
        
        //MATRIX TESTS
        //Identity matrix (Vector should be unchanged)
        Matrix4x4 identity = Matrix4x4.identity;
        Vector3 unchangedPoint = LinearAlgebra.MultiplyMatrixPoint(identity, pointToTransform);
        Debug.Log($"[Identity Test] Original: {pointToTransform} -> Result: {unchangedPoint}");
        
        //Translation Matrix (shift point by 10, 20 and 30)
        Matrix4x4 translationMatrix = Matrix4x4.Translate(new Vector3(10f, 20f, 30f));
        Vector3 translatedPoint = LinearAlgebra.MultiplyMatrixPoint(translationMatrix, pointToTransform);
        Debug.Log($"[Translate Test (+10, +20, +30)] Original: {pointToTransform} -> Result: {translatedPoint}");
        
       

		// Buildframe
    }

    
}
