using System;
using Unity.VisualScripting;
using UnityEngine;

public class PosGainCalculator : MonoBehaviour
{
    LocationManager locationManager;
    WarpCalculator warpCalculator;
    
    //VirtualSpaceUpdate Variables
    private Vector3 tangentVector, currentPos;
    private Vector3 previousPos =  Vector3.zero;
    private float physLength;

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
        currentPos = LocationManager.combinedPos; //Real physical pos assigned to currentPos
        
        tangentVector =
            LinearAlgebra.Normalize(warpCalculator.XTarget - previousPos); // Find vector pointing towards Xtarget, normalize it
        physLength = LinearAlgebra.Length(currentPos - previousPos); //Length of vector of physical walk distance between updates |𝑻𝑟|
        
        //Scale unit direction vector (v_t) by step distance (|𝑻𝑟|), added to preiousPos to override currentPos
        currentPos = previousPos + tangentVector * physLength;  
        
        locationManager.playerTransform.position = currentPos;
        
        previousPos = LocationManager.combinedPos; //Current physical coordinate saved as previousPos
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
}
