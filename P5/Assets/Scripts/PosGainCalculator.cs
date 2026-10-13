using System;
using Unity.VisualScripting;
using UnityEngine;

public class PosGainCalculator : MonoBehaviour
{
    LocationManager locationManager;
    WarpCalculator warpCalculator;
    Transform cameraTransform;
    
    //VirtualSpaceUpdate Variables
    private Vector3 tangentVector, currentPos;
    private Vector3 previousPos =  Vector3.zero;
    private float physLength;

    private void Start()
    {
        locationManager = GetComponent<LocationManager>();
        warpCalculator = GetComponent<WarpCalculator>();
        cameraTransform = transform.Find("Camera Offset/Main Camera");
    }

    private void LateUpdate()
    {
        VirtualSpaceUpdate();
    }


    private void VirtualSpaceUpdate()
    {
        currentPos = LocationManager.combinedPos; //
        
        tangentVector =
            LinearAlgebra.Normalize(CalculateXTarget() - previousPos);
        physLength = LinearAlgebra.Length(currentPos - previousPos); //
        
        currentPos = previousPos + tangentVector * physLength;
        
        locationManager.playerTransform.position = currentPos;
        
        previousPos = LocationManager.combinedPos;
    }
    
    //Not useful function made for testing
    private void TPPlayerLmao()
    {
        if (Mathf.Abs(LocationManager.IRLPos.x) > 1 || Mathf.Abs(LocationManager.IRLPos.z) > 1)
        {
            //locationManager.playerTransform.position = new Vector3(0-LocationManager.IRLPos.x, 5, 0-LocationManager.IRLPos.z);
            locationManager.playerTransform.rotation = Quaternion.AngleAxis(180, Vector3.up);
        }
    }
    private Vector3 CalculateXTarget(){ // Produces a vector from the user to the end of the base bezier curve
        // the same level frame WarpedMesh warps in: head position, heading only, -z forward
        Vector3 heading = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
        if (heading.sqrMagnitude < 1e-6f){ // looking straight down
            heading = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);  
        } 
        Quaternion level = Quaternion.LookRotation(heading, Vector3.up);

        float r = warpCalculator.r;
        float theta = warpCalculator.thetaRad;
        Vector3 curveEnd = new Vector3(r * (1f - Mathf.Cos(theta)), 0f, -r * Mathf.Sin(theta));   // b(1)

        Matrix4x4 levelToWorld = Matrix4x4.TRS(cameraTransform.position, level, new Vector3(1f, 1f, -1f));
        return levelToWorld.MultiplyPoint3x4(curveEnd);   // b(1) as a world position
    }
}