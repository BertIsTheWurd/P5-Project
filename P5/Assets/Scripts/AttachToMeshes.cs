using UnityEngine;

public class AttachToMeshes : MonoBehaviour
{
    private void Awake()
    {
        //Search scene for every mesh filter. Gives back an array of MeshFilter Components
        MeshFilter[] allMeshes = FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        // Loop through the MeshFilters
        foreach (MeshFilter mf in allMeshes)
        {
            GameObject targetObject = mf.gameObject; // Get game object that owns current MeshFilter
            
            // Check if script already is attached
            if (targetObject.GetComponent <WarpCalculator> () == null)
            {
                targetObject.AddComponent <WarpCalculator> (); // Attach script
            }
        }
        Debug.Log("Script is attached to meshes");
    }
}
