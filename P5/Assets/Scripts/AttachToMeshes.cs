using UnityEngine;

[ExecuteAlways]
public class AttachToMeshes : MonoBehaviour
{
    // was Awake(). OnEnable also runs after recompiles and play/stop.
    void OnEnable() { Attach(); }
    
    [ContextMenu("Re-attach to meshes")]
    void Attach()
    {
        WarpCalculator warpCalc = Object.FindAnyObjectByType<WarpCalculator>();

        // stop with a warning instead of attaching components with an empty reference
        if (warpCalc == null)
        {
            Debug.LogWarning("AttachToMeshes: no WarpCalculator found in the scene");
            return;
        }

        //Search scene for every mesh filter. Gives back an array of MeshFilter Components
        MeshFilter[] allMeshes = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        // Loop through the MeshFilters
        foreach (MeshFilter mf in allMeshes)
        {
            GameObject targetObject = mf.gameObject; // Get game object that owns current MeshFilter

            // skip objects with no Renderer, WarpedMesh needs one
            if (targetObject.GetComponent<Renderer>() == null) continue;

            // keep the result in 'wm' so we can use it in both cases below
            WarpedMesh wm = targetObject.GetComponent<WarpedMesh>();
            if (wm == null)
            {
                wm = targetObject.AddComponent<WarpedMesh>();

                // In edit mode, don't save this component into the scene file
                if (!Application.isPlaying) wm.hideFlags = HideFlags.DontSaveInEditor;
            }

            // was only set on newly added components. Now also fixes existing ones.
            wm.warp = warpCalc;
        }
        Debug.Log("Script is attached to meshes");
    }
}