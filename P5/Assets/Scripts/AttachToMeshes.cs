using UnityEngine;

public class AttachToMeshes : MonoBehaviour
{
    private void Awake()
    {
		Camera mainCam = Camera.main;
		WarpCalculator warpCalc = Object.FindAnyObjectByType<WarpCalculator> ();
        //Search scene for every mesh filter. Gives back an array of MeshFilter Components
        MeshFilter[] allMeshes = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        // Loop through the MeshFilters
        foreach (MeshFilter mf in allMeshes)
        {
            GameObject targetObject = mf.gameObject; // Get game object that owns current MeshFilter
            
            // Check if script already is attached
            if (targetObject.GetComponent <WarpedMesh> () == null)
            {
				WarpedMesh newWarp = targetObject.AddComponent<WarpedMesh> ();

				//newWarp.cam =mainCam;
				newWarp.warp = warpCalc;
            }
        }
        Debug.Log("Script is attached to meshes");
    }
}
