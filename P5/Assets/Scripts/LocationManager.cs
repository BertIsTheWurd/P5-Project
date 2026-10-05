using System.ComponentModel;
using UnityEngine;
using UnityEngine.Serialization;

public class LocationManager : MonoBehaviour
{
    [Header("Stuff you can change :)")]
    [Tooltip("Stored as length and width, not radius. Player can only move half before hitting edge of playspace")]
    public Vector2 playSpace = new Vector2(3.5f, 3.5f);
    public Transform playerTransform;

    [Header("Read only >:(")] 
    public Vector3 IRLPos;
    public Vector3 virtualPos;
    public Vector3 IRLRot, virtualRot;

    private Transform cameraTransform;
    
    public void Start()
    {
        cameraTransform = transform.Find("Camera Offset/Main Camera");
        playerTransform = transform;
    }
    
    public void Update()
    {
        IRLPos = cameraTransform.localPosition;
        IRLRot = cameraTransform.localRotation.eulerAngles;
        
        virtualPos = playerTransform.position + IRLPos;
        virtualRot = playerTransform.rotation.eulerAngles + IRLRot;
    }
}


