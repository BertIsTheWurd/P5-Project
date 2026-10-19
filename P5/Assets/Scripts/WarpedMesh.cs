using UnityEngine;

public class WarpedMesh : MonoBehaviour
{
    public WarpCalculator warp;   // drag the player object in
    public Camera cam;

    Material material;
    Mesh workingMesh;
    Vector3[] sourceVertices;   // the originals, never modified
    Vector3[] outputVertices;   // reused buffer

    void Start(){
        material = GetComponent<MeshRenderer>().material;
        MeshFilter mf = GetComponent<MeshFilter>();
        sourceVertices = mf.sharedMesh.vertices;
        workingMesh = Instantiate(mf.sharedMesh);
        mf.mesh = workingMesh;
        outputVertices = new Vector3[sourceVertices.Length];
    }

    void LateUpdate(){
        Transform head = cam.transform;
        Vector3 heading = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (heading.sqrMagnitude < 1e-6f) heading = Vector3.ProjectOnPlane(head.up, Vector3.up); // looking straight down
        Quaternion level = Quaternion.LookRotation(heading, Vector3.up);

        // Same construction Unity uses for worldToCameraMatrix; the (1,1,-1) scale makes -z forward
        Matrix4x4 levelToWorld = Matrix4x4.TRS(head.position, level, new Vector3(1f, 1f, -1f));
        Matrix4x4 toWarp   = levelToWorld.inverse * transform.localToWorldMatrix;
        Matrix4x4 fromWarp = toWarp.inverse;

        //Mikkels old code
        for (int i = 0; i < sourceVertices.Length; i++){
            Vector3 p = toWarp.MultiplyPoint3x4(sourceVertices[i]);
            outputVertices[i] = fromWarp.MultiplyPoint3x4(warp.FuseVertex(p));
        }
        workingMesh.vertices = outputVertices;
        workingMesh.RecalculateNormals();
        workingMesh.RecalculateBounds();
        
        // Instead of accessing the vertices here, and handing the variables as arguments. Set those variables on the materials themselves and let URP handle calling each vertices 
        // Everything that varies between vertices needs to be calculated in the shader itself
        
    }
}