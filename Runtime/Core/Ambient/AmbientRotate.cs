using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Continuously rotates the object, with optional Perlin noise speed variation.
    /// Procedural ambient motion: intentionally Update-based, not a tween.
    /// </summary>
    public class AmbientRotate : MonoBehaviour
    {
        [Tooltip("Degrees to rotate per second around each axis (X, Y, Z)")]
        [SerializeField] private Vector3 _degreesPerSecond = new Vector3(0f, 30f, 0f);

        [Tooltip("Choose between local (Self) or global (World) rotation")]
        [SerializeField] private Space _space = Space.Self;

        [Tooltip("Use unscaled time (not affected by time scale, useful for menus or pause)")]
        [SerializeField] private bool _useUnscaledTime;

        [Tooltip("Add some noise to the rotation speed (0 = constant speed, 1 = up to 100% variation)")]
        [Range(0f, 1f)]
        [SerializeField] private float _noise;

        [Tooltip("Randomize starting phase to prevent synchronized rotation between objects")]
        [SerializeField] private bool _randomStartPhase = true;

        // Internal time offset (randomized if enabled)
        private float _phase;

        /// <summary>Rotation speed in degrees per second, adjustable at runtime.</summary>
        public Vector3 DegreesPerSecond
        {
            get => _degreesPerSecond;
            set => _degreesPerSecond = value;
        }

        private void Awake()
        {
            if (_randomStartPhase)
            {
                _phase = Random.value * 100f; // random start time to desync noise
            }
        }

        private void Update()
        {
            float dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            Vector3 speed = _degreesPerSecond;

            if (_noise > 0f)
            {
                float t = (_useUnscaledTime ? Time.unscaledTime : Time.time) + _phase;
                speed += new Vector3(
                    (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f * speed.x * _noise,
                    (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * speed.y * _noise,
                    (Mathf.PerlinNoise(t, t) - 0.5f) * 2f * speed.z * _noise
                );
            }

            transform.Rotate(speed * dt, _space);
        }
    }
}
