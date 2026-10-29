using UnityEngine;

public class DataTracker : MonoBehaviour
{
    public static Vector3 IRLPos;
    public static Vector3 Rot;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;

    }

    // Update is called once per frame
    void FixedUpdate()
    {
        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;
        Debug.Log(IRLPos);
        Debug.Log(Rot);
    }

    void TrackStartReset()
    {
        Debug.Log("2to1 Reset started");
    }

    void TrackEndReset()
    {
        Debug.Log("2to1 Reset stopped");
    }
}
