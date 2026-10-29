using UnityEngine;
using UnityEngine.InputSystem;

/// Fakes physical walking for testing without a headset.
/// Put on the Main Camera. WASD = walk, Q/E = turn your "body".
/// Disables the camera's TrackedPoseDriver while active so it doesn't overwrite the movement.
/// Remove or disable this component before testing in the headset!
public class DebugHeadMover : MonoBehaviour
{
    public float walkSpeed = 1.2f;   // m/s, normal walking pace
    public float turnSpeed = 90f;    // degrees per second
    public float eyeHeight = 1.7f;

    void OnEnable()
    {
        foreach (var b in GetComponents<Behaviour>())
            if (b != this && b.GetType().Name.Contains("TrackedPoseDriver")) b.enabled = false;
        transform.localPosition = new Vector3(0f, eyeHeight, 0f);
        transform.localRotation = Quaternion.identity;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        // Turn (in the room, i.e. local to the rig)
        float turn = (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);
        transform.localRotation *= Quaternion.Euler(0f, turn * turnSpeed * Time.deltaTime, 0f);

        // Walk in the direction you're facing (local to the rig)
        Vector2 input = new Vector2(
            (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f),
            (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f));

        Vector3 fwd = transform.localRotation * Vector3.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
        transform.localPosition += (fwd * input.y + right * input.x) * walkSpeed * Time.deltaTime;
    }
}