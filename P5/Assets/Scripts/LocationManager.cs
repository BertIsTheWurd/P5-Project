using System.ComponentModel;
using UnityEngine;

public class LocationManager : MonoBehaviour
{
    public Vector2 playSpace = new Vector2(3.5f, 3.5f);
    
    [Header("Read only >:(")]
    public Vector3 pos;
    public Quaternion rot;

    private Transform temp;
    
    public void Start()
    {
        temp = transform.Find("Camera Offset/Main Camera");
    }
    
    public void Update()
    {
        pos = temp.position;
        rot = temp.rotation;
    }
}


