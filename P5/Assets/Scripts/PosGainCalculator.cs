using System;
using Unity.VisualScripting;
using UnityEngine;

public class PosGainCalculator : MonoBehaviour
{
    LocationManager locationManager;
    public WarpCalculator warpCalculator;
    
    //VirtualSpaceUpdate Variables
    private Vector2 tangentVector, currentPos;
    private Vector2 previousPos =  Vector2.zero;
    private float physLength; 
    public float minLength = 1;

    public Vector2 testXTarget =  Vector2.zero;

    private void Start()
    {
        locationManager = GetComponent<LocationManager>();
        //Access warpcalculator properly at some point
    }

    private void LateUpdate()
    {
        VirtualSpaceUpdate();
    }

    //Convert physical walking distance into virtual distance traveled along the intended Bézier path
    private void VirtualSpaceUpdate()
    {
        Debug.Log("Starting test");
        currentPos = Vector3to2(LocationManager.combinedPos); //Real physical pos assigned to currentPos
        
        //warpCalculator.XTarget has been replaced with 
        tangentVector = Vector3to2(LinearAlgebra.Normalize(Vector2to3(testXTarget - previousPos))); // Find vector pointing towards Xtarget, normalize it
        physLength = LinearAlgebra.Length(currentPos - previousPos); //Length of vector of physical walk distance between updates |𝑻𝑟|
        
        Debug.Log("CurrentPos: " + currentPos + " PreviousPos: " + previousPos + " TangentVector: " + tangentVector + " PhysLength: " + physLength / Time.deltaTime);

        if (physLength / Time.deltaTime > minLength)
        {
            Debug.Log("Wow, so fast");
        }
        
        //Scale unit direction vector (v_t) by step distance (|𝑻𝑟|), added to preiousPos to override currentPos
        currentPos = previousPos + tangentVector * physLength;
        
        Debug.Log("New Player Position: " + currentPos);
        
        locationManager.playerTransform.position = 
            new Vector3(currentPos.x - LocationManager.IRLPos.x, locationManager.playerTransform.position.y, currentPos.y - LocationManager.IRLPos.z);
        
        previousPos = currentPos; //Current physical coordinate saved as previousPos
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

    //Stupid functions I made cause I got sick of writing it manually each time
    private Vector3 Vector2to3(Vector2 v)
    {
        return new Vector3(v.x, 0, v.y);
    }
    
    private Vector2 Vector3to2(Vector3 v)
    {
        return new Vector2(v.x, v.z);
    }
}
