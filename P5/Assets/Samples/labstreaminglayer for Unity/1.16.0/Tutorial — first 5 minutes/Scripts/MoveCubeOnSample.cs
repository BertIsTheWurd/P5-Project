using UnityEngine;
using UnityEngine.Events;

namespace LSL4Unity.Samples.Tutorial
{
    /// <summary>
    /// Wires up to a <c>FloatInletReceiver.OnSample(float[], double)</c>
    /// UnityEvent and translates the cube's local X by the first channel value.
    /// </summary>
    [AddComponentMenu("LSL Tutorial/Move Cube On Sample")]
    public class MoveCubeOnSample : MonoBehaviour
    {
        [Tooltip("How far the cube travels at sample value 1.0.")]
        public float gainMeters = 0.5f;

        private Vector3 _origin;

        private void Awake() { _origin = transform.localPosition; }

        // Hook this method up via the FloatInletReceiver's OnSample event in
        // the inspector — signature matches UnityEvent<float[], double>.
        public void OnSample(float[] sample, double timestamp)
        {
            if (sample == null || sample.Length == 0) return;
            transform.localPosition = _origin + new Vector3(sample[0] * gainMeters, 0, 0);
        }
    }
}
