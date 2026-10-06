using UnityEngine;

public class ExampleCScript : MonoBehaviour
{
    Material myMaterial;
    private Vector4 newScale = Vector4.one;
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    { 
        myMaterial = GetComponent<Renderer>().material;
        Debug.Log("Found Material");
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Q))
        {
            newScale.x = 1f;
        }

        if (Input.GetKeyDown(KeyCode.A))
        {
            newScale.x = 0.5f;
        }

        if (Input.GetKeyDown(KeyCode.Z))
        {
            newScale.x = 0f;
        }

        if (Input.GetKeyDown(KeyCode.W))
        {
            newScale.y = 1f;
        }

        if (Input.GetKeyDown(KeyCode.S))
        {
            newScale.y = 0.5f;
        }

        if (Input.GetKeyDown(KeyCode.X))
        {
            newScale.y = 0f;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            newScale.z = 1f;
        }

        if (Input.GetKeyDown(KeyCode.D))
        {
            newScale.z = 0.5f;
        }

        if (Input.GetKeyDown(KeyCode.C))
        {
            newScale.z = 0f;
        }
        
        myMaterial.SetVector("_Scales", newScale);
    }
}
