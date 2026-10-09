using System;
using Unity.VisualScripting;
using UnityEngine;

public class PosGainCalculator : MonoBehaviour
{
    LocationManager locationManager;
    WarpCalculator warpCalculator;

    private void Start()
    {
        locationManager = GetComponent<LocationManager>();
        //Access warpcalculator at some point
    }

    private void Update()
    {
        TPPlayerLmao();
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
