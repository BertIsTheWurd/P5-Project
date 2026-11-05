using UnityEngine;
using UnityEngine.Events;
using LSL4Unity.Utils.Components;

namespace LSL4Unity.Samples.Tutorial
{
    /// <summary>
    /// Reference example for sending LSL markers from your own scripts.
    /// Shows the two patterns researchers use most:
    ///
    ///   (1) Keypress-driven from <see cref="Update"/> — same as a stimulus
    ///       button. Good when the experimenter triggers events by hand.
    ///
    ///   (2) Public method called from anywhere — game code, a uGUI Button
    ///       OnClick, a physics callback, a UnityEvent in the inspector.
    ///       Good when stimulus events are produced by the scene itself.
    ///
    /// Both call <see cref="MarkerOutlet.SendMarker(string)"/> — that one
    /// method is the entire API surface you need for marker streams.
    /// </summary>
    [AddComponentMenu("LSL Tutorial/Marker Example")]
    [RequireComponent(typeof(MarkerOutlet))]
    public class MarkerExample : MonoBehaviour
    {
        [Header("Pattern (1) — keypress-driven")]
        public KeyCode triggerKey = KeyCode.Space;
        public string keypressPayload = "space";

        [Header("Pattern (2) — event-driven")]
        [Tooltip("Wire any UnityEvent to FireMarker() and pass a marker string.")]
        public UnityEvent<string> OnExternalMarkerRequested;

        private MarkerOutlet _outlet;

        private void Awake()
        {
            _outlet = GetComponent<MarkerOutlet>();
            // Pattern 2 wiring example: forward inspector-wired requests to the outlet.
            // (You can also call FireMarker(string) directly from any other script.)
            OnExternalMarkerRequested ??= new UnityEvent<string>();
            OnExternalMarkerRequested.AddListener(FireMarker);
        }

        // Pattern 1: stimulus-style keypress.
        private void Update()
        {
            if (Input.GetKeyDown(triggerKey))
                FireMarker(keypressPayload);
        }

        /// <summary>
        /// Pattern 2: call from anywhere.
        /// Examples (copy into your own scripts):
        ///
        ///   <code>
        ///   // From game logic
        ///   markerExample.FireMarker("trial_start");
        ///
        ///   // From a uGUI Button OnClick
        ///   //   1. Drag this GameObject into the Button's OnClick slot
        ///   //   2. Pick MarkerExample → FireMarker(string)
        ///   //   3. Type the payload (e.g. "submit_clicked") in the field
        ///
        ///   // From a physics callback
        ///   void OnTriggerEnter(Collider other) {
        ///       markerExample.FireMarker($"hit:{other.name}");
        ///   }
        ///   </code>
        /// </summary>
        public void FireMarker(string payload)
        {
            if (_outlet == null) _outlet = GetComponent<MarkerOutlet>();
            _outlet.SendMarker(payload);
        }
    }
}
