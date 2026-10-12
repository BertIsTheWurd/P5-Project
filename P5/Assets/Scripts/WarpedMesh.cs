using UnityEngine;

public class WarpedMesh : MonoBehaviour
{
    [SerializeField] WarpCalculator warp;   // drag the player object in
    [SerializeField] Camera cam;

    Mesh workingMesh;
    Vector3[] sourceVertices;   // the originals, never modified
    Vector3[] outputVertices;   // reused buffer

    void Start(){
        MeshFilter mf = GetComponent<MeshFilter>();
        sourceVertices = mf.sharedMesh.vertices;
        workingMesh = Instantiate(mf.sharedMesh);
        mf.mesh = workingMesh;
        outputVertices = new Vector3[sourceVertices.Length];
    }

    void LateUpdate(){
        Matrix4x4 toCamera   = cam.worldToCameraMatrix * transform.localToWorldMatrix;
        Matrix4x4 fromCamera = toCamera.inverse;

        warp.SetCameraFrame(cam.worldToCameraMatrix);

        for (int i = 0; i < sourceVertices.Length; i++){
            Vector3 cameraSpace = toCamera.MultiplyPoint3x4(sourceVertices[i]);
            Vector3 warped = warp.FuseVertex(cameraSpace);
            outputVertices[i] = fromCamera.MultiplyPoint3x4(warped);
        }
        workingMesh.vertices = outputVertices;
        workingMesh.RecalculateBounds();
    }
}