using UnityEngine;

public class WarpedMesh : MonoBehaviour
{
    //Get this to work to also display in edit mode
    //[ExecuteAlways]
    
    public WarpCalculator warp;   // drag the player object in
    public Camera cam;

    Material material;
    MaterialPropertyBlock matBlock;
    Renderer renderer;
    Mesh workingMesh;
    Vector3[] sourceVertices;   // the originals, never modified
    Vector3[] outputVertices;   // reused buffer
    
    static int toWarpId =  Shader.PropertyToID("_toWarp");
    static int fromWarpId =  Shader.PropertyToID("_fromWarp");
    

    void Start(){
        material = GetComponent<MeshRenderer>().material;
        renderer = GetComponent<Renderer>();
        matBlock = new MaterialPropertyBlock();
        MeshFilter mf = GetComponent<MeshFilter>();
        sourceVertices = mf.sharedMesh.vertices;
        workingMesh = Instantiate(mf.sharedMesh);
        mf.mesh = workingMesh;
        outputVertices = new Vector3[sourceVertices.Length];
        SendToMaterial();
    }

    void SendToMaterial()
    {
        material.SetFloat("_L", warp.L);
        material.SetFloat("_T", warp.T);
        material.SetFloat("_VerticalBend", warp.verticalBend ? 1f : 0f);
        material.SetFloat("_LVertical", warp.LVertical);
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
        /*for (int i = 0; i < sourceVertices.Length; i++){
            Vector3 p = toWarp.MultiplyPoint3x4(sourceVertices[i]);
            outputVertices[i] = fromWarp.MultiplyPoint3x4(warp.FuseVertex(p));
        }
        workingMesh.vertices = outputVertices;
        workingMesh.RecalculateNormals();
        workingMesh.RecalculateBounds();*/
        
        // Instead of accessing the vertices here, and handing the variables as arguments. Set those variables on the materials themselves and let URP handle calling each vertices 
        // Everything that varies between vertices needs to be calculated in the shader itself
        
        //Apparently needs to access the shader directly with Matrice's
        //material.SetMatrix("_toWarp",  toWarp);
        //material.SetMatrix("_fromWarp", fromWarp);
        //Shader.SetGlobalMatrix("_toWarp", toWarp);
        //Shader.SetGlobalMatrix("_fromWarp", fromWarp);
        
        //renderer.GetPropertyBlock(matBlock);
        //matBlock.SetMatrix("_toWarp", toWarp);
        //matBlock.SetMatrix("_fromWarp", fromWarp);
        //renderer.SetPropertyBlock(matBlock);
        
        material.SetFloat("_WeightSum", warp.weightSum);
        
        Shader.SetGlobalMatrix(toWarpId, toWarp);
        Shader.SetGlobalMatrix(fromWarpId, fromWarp);
        
        packMatrix();
    }

    //Pack arrays into matrix so unity will accept them
    void packMatrix()
    {
        Matrix4x4 matrix1 = new Matrix4x4();
        Matrix4x4 matrix2 = new Matrix4x4();
        
        
        
        Vector3[] directions = warp.perspectiveDirections;
        float[] weights = warp.perspectiveWeights;
        
        /*
        float[] weights = {0.5f, 1.5f, 2.5f, 3.5f, 4.5f, 5.5f, 6.5f, 7.5f};
        Vector3[] directions = {Vector3.zero, Vector3.one,  Vector3.one*2,  Vector3.one*3, Vector3.one*4,  Vector3.one*5, Vector3.one*6, Vector3.one*7};
        */
        
        Vector4[] combined = new Vector4[8];
        
        /*
         xxxx zzzz
         xxxx zzzz
         yyyy wwww
         yyyy wwww
        */
        for (int i = 0; i < combined.Length; i++)
        {
            //j will only ever be either 0 or 4
            int j;
            if (i < 2)
            {
                j = i * 4;
                combined[i] = new Vector4(directions[j].x, directions[j+1].x, directions[j+2].x, directions[j+3].x);
            }else if (i < 4)
            {
                j = (i - 2) * 4;
                combined[i] = new Vector4(directions[j].y, directions[j+1].y, directions[j+2].y, directions[j+3].y);
            } else if (i < 6)
            {
                j = (i - 4) * 4;
                combined[i] = new Vector4(directions[j].z, directions[j+1].z, directions[j+2].z, directions[j+3].z);
            }
            else
            {
                j = (i - 6) * 4;
                combined[i] = new Vector4(weights[j], weights[j + 1], weights[j + 2], weights[j + 3]);
            }
        }
        matrix1 = new Matrix4x4(combined[0], combined[1], combined[2], combined[3]);
        matrix2 = new Matrix4x4(combined[4], combined[5], combined[6], combined[7]);

        /*for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                Debug.Log(matrix1[j,i]);
            }
        }

        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                Debug.Log(matrix2[j,i]);
            }
        }
        
        Debug.Log(matrix1);
        Debug.Log(matrix2);*/
        
        
        //Apparently needs to access the shader directly with Matrice's
        //material.SetMatrix("_PerPak1", matrix1);
        //material.SetMatrix("_PerPak2", matrix2);
        Shader.SetGlobalMatrix("_PerPak1", matrix1);
        Shader.SetGlobalMatrix("_PerPak2", matrix2);
    }
}