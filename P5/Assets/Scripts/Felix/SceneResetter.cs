using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Reloads the current scene. Can be triggered by a VR controller button,
/// a UI/XR button (via UnityEvent), or by calling ResetScene() from other scripts.
/// </summary>
public class SceneResetter : MonoBehaviour
{
    [Header("Optional: controller input")]
    [Tooltip("Assign an Input Action (e.g. a controller button) to reset the scene.")]
    [SerializeField] private InputActionReference resetAction;

    [Header("Optional: keyboard shortcut (for testing in the editor)")]
    [SerializeField] private bool enableKeyboardShortcut = true;
    [SerializeField] private Key keyboardKey = Key.R;

    private bool isResetting;

    private void OnEnable()
    {
        if (resetAction != null)
        {
            resetAction.action.performed += OnResetPerformed;
            resetAction.action.Enable();
        }
    }

    private void OnDisable()
    {
        if (resetAction != null)
        {
            resetAction.action.performed -= OnResetPerformed;
        }
    }

    private void Update()
    {
        if (enableKeyboardShortcut &&
            Keyboard.current != null &&
            Keyboard.current[keyboardKey].wasPressedThisFrame)
        {
            ResetScene();
        }
    }

    private void OnResetPerformed(InputAction.CallbackContext context)
    {
        ResetScene();
    }

    /// <summary>
    /// Public so it can be hooked up to a button's OnClick / XR Interactable event.
    /// </summary>
    public void ResetScene()
    {
        if (isResetting) return; // prevent double-triggering
        isResetting = true;

        Scene current = SceneManager.GetActiveScene();
        SceneManager.LoadScene(current.buildIndex);
    }
}
