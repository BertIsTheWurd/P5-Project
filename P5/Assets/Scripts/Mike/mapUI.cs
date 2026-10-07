using UnityEngine;
using UnityEngine.InputSystem;

public class MapUI : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public RectTransform mapPanel;
    public RectTransform marker;

    [Header("World bounds (XZ)")]
    public Vector2 worldMin = new Vector2(-50, -50);
    public Vector2 worldMax = new Vector2(50, 50);

    [Header("Input")]
    public InputAction toggleAction = new InputAction("ToggleMap", InputActionType.Button, "<Keyboard>/m");

    void OnEnable()
    {
        toggleAction.Enable();
        toggleAction.performed += Toggle;
    }

    void OnDisable()
    {
        toggleAction.performed -= Toggle;
        toggleAction.Disable();
    }

    void Start() => mapPanel.gameObject.SetActive(false);

    void Toggle(InputAction.CallbackContext _) => SetOpen(!mapPanel.gameObject.activeSelf);

    public void SetOpen(bool open) => mapPanel.gameObject.SetActive(open);

    void Update()
    {
        if (!mapPanel.gameObject.activeSelf || player == null) return;

        // World position -> 0..1 across the map
        float u = Mathf.Clamp01(Mathf.InverseLerp(worldMin.x, worldMax.x, player.position.x));
        float v = Mathf.Clamp01(Mathf.InverseLerp(worldMin.y, worldMax.y, player.position.z));

        // 0..1 -> position on the panel (marker anchored at panel centre)
        Vector2 size = mapPanel.rect.size;
        marker.anchoredPosition = new Vector2((u - 0.5f) * size.x, (v - 0.5f) * size.y);

        // Facing: world +Z is "up" on the map
        marker.localEulerAngles = new Vector3(0, 0, -player.eulerAngles.y);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Vector3 centre = new Vector3((worldMin.x + worldMax.x) / 2, 0, (worldMin.y + worldMax.y) / 2);
        Vector3 size = new Vector3(worldMax.x - worldMin.x, 0.1f, worldMax.y - worldMin.y);
        Gizmos.DrawWireCube(centre, size);
    }
}