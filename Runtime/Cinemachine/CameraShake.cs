using MyUnityPackage.Toolkit;
using Unity.Cinemachine;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Camera shake through Cinemachine Impulse, scaled by one player setting. The shape, duration and direction are
    /// set on the <see cref="CinemachineImpulseSource"/> next to it; the CinemachineCamera needs a
    /// CinemachineImpulseListener extension, otherwise nothing moves.
    /// </summary>
    [RequireComponent(typeof(CinemachineImpulseSource))]
    public class CameraShake : MonoBehaviour
    {
        [Tooltip("Force of Play() called without a value (UnityEvent). 1 = the velocity authored on the impulse source.")]
        [SerializeField, Min(0f)] private float _defaultForce = 1f;

        private static float _intensity = 1f;
        private CinemachineImpulseSource _source;

        /// <summary>
        /// Player setting applied to every shake: 0 = none, 1 = as authored. The game saves and restores it.
        /// </summary>
        public static float Intensity
        {
            get => _intensity;
            set => _intensity = Mathf.Clamp01(value);
        }

        private CinemachineImpulseSource Source => _source != null ? _source : _source = GetComponent<CinemachineImpulseSource>();

        /// <summary>Shakes with the default force.</summary>
        public void Play() => Play(_defaultForce);

        /// <summary>Shakes with the given force (1 = as authored on the impulse source).</summary>
        public void Play(float force)
        {
            float scaled = force * _intensity;
            if (scaled <= 0f) return;

            MUPLogger.Info($"CameraShake '{name}': force {scaled:0.00}.", this, editorOnly: true);
            Source.GenerateImpulseWithForce(scaled);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => _intensity = 1f;
    }
}
