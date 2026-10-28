using UnityEngine;

[DefaultExecutionOrder(-100)] // update positions before any other script reads them
public class LocationManager : MonoBehaviour
{
    [Header("Stuff you can change :)")]
    [Tooltip("Length and width of the physical playspace in metres (not radius). " +
             "Player can only move half of this from the centre before hitting the edge.")]
    [SerializeField] Vector2 playSpaceSize = new Vector2(3.5f, 3.5f);
    public Transform playerTransform;

    // Static so other scripts can keep using LocationManager.playSpace.
    // Set from the Inspector value above in Awake.
    public static Vector2 playSpace = new Vector2(3.5f, 3.5f);

    [Header("Read only >:(")]
    public static Vector3 IRLPos;                 // real position in the room (metres, relative to rig origin)
    public static Vector3 IRLRot;                 // real rotation in the room (euler, relative to rig)
    public static Vector3 virtualPos, virtualRot; // rig position/rotation in the virtual world
    public static Vector3 combinedPos, combinedRot; // player's actual position/rotation in the virtual world

    private Transform cameraTransform;

    void Awake()
    {
        playSpace = playSpaceSize;
        playerTransform = transform;
        cameraTransform = transform.Find("Camera Offset/Main Camera");
    }

    void OnValidate() => playSpace = playSpaceSize; // live-update when changed in the Inspector

    void Update()
    {
        // Real-world values: camera relative to the rig itself (not to Camera Offset),
        // so they stay correct no matter how the rig is moved or rotated.
        IRLPos = playerTransform.InverseTransformPoint(cameraTransform.position);
        IRLRot = (Quaternion.Inverse(playerTransform.rotation) * cameraTransform.rotation).eulerAngles;

        // Where the rig (playspace) sits in the virtual world
        virtualPos = playerTransform.position;
        virtualRot = playerTransform.rotation.eulerAngles;

        // Player's exact pose in the virtual world. Unity already combines rig + real offset
        // correctly (including rotation), so read it straight from the camera.
        combinedPos = cameraTransform.position;
        combinedRot = cameraTransform.eulerAngles;
    }
}