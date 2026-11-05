using UnityEngine;
using LSL4Unity.Utils.Components;

namespace LSL4Unity.Samples.Tutorial
{
    /// <summary>
    /// Feeds a single channel of sin(2π·t) at the configured frequency into
    /// a generic outlet sender on the same GameObject. Lets the tutorial run
    /// offline with zero external setup.
    /// </summary>
    [AddComponentMenu("LSL Tutorial/Sine Wave Source")]
    public class SineWaveSource : MonoBehaviour, ISampleSource<float>
    {
        [Tooltip("Frequency of the sine wave in Hz (relative to wall clock, not the outlet's tick rate).")]
        public float frequencyHz = 1.0f;

        [Tooltip("Peak amplitude of the sine wave.")]
        public float amplitude = 1.0f;

        public bool TryGetSample(float[] buffer)
        {
            if (buffer == null || buffer.Length == 0) return false;
            float t = Time.timeSinceLevelLoad;
            buffer[0] = amplitude * Mathf.Sin(2f * Mathf.PI * frequencyHz * t);
            return true;
        }
    }
}
