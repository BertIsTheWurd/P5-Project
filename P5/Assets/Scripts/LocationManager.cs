using System.ComponentModel;
using UnityEngine;
using UnityEngine.Serialization;

public class LocationManager : MonoBehaviour
{
    [Header("Stuff you can change :)")]
    [Tooltip("Stored as length and width, not radius. Player can only move half before hitting edge of playspace")]
    public Vector2 playSpace = new Vector2(3.5f, 3.5f); //hardcoded dimensions of playspace
    public Transform playerTransform;

    [Header("Read only >:(")] 
    public Vector3 IRLPos;
    public Vector3 virtualPos;
    public Vector3 IRLRot, virtualRot;

    private Transform temp;
    
    public void Start()
    {
        temp = transform.Find("Camera Offset/Main Camera");
        playerTransform = transform;
    }
    
    public void Update()
    {
        IRLPos = temp.localPosition; //takes position of the real position of the camera in meters. One Unity "unit" is 1 meter.
        IRLRot = temp.localRotation.eulerAngles; //same but for angles
        
        virtualPos = playerTransform.position + IRLPos; //position of the player in virtual space
        virtualRot = playerTransform.rotation.eulerAngles + IRLRot; //same but for angles
    }
}


