using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Makes the object float around its start position (sine wave + optional noise),
    /// with an optional continuous rotation. Procedural ambient motion, Update-based.
    /// </summary>
    public class AmbientFloat : MonoBehaviour
    {
        [Header("Float Settings")]
        [Tooltip("Direction of the floating motion")]
        [SerializeField] private Vector3 _floatAxis = Vector3.up;
        [Tooltip("Peak offset from the start position (meters)")]
        [SerializeField] private float _floatAmplitude = 0.1f;
        [Tooltip("Oscillation frequency (cycles per second)")]
        [SerializeField] private float _floatFrequency = 0.8f;
        [Tooltip("Use unscaled time (not affected by time scale, useful for menus or pause)")]
        [SerializeField] private bool _useUnscaledTime;
        [Tooltip("Move in local space (true) or world space (false)")]
        [SerializeField] private bool _localSpace = true;
        [Tooltip("Randomize starting phase to prevent synchronized movement between objects")]
        [SerializeField] private bool _randomStartPhase = true;
        [Tooltip("Optional variation of the amplitude (Perlin noise)")]
        [Range(0f, 1f)]
        [SerializeField] private float _noise = 0.25f;
        [SerializeField] private float _noiseSpeed = 0.25f;

        [Header("Rotation Settings")]
        [SerializeField] private bool _enableRotation = true;
        [SerializeField] private Vector3 _degreesPerSecond = new Vector3(0f, 30f, 0f);
        [SerializeField] private Space _rotationSpace = Space.Self;
        [Range(0f, 1f)]
        [SerializeField] private float _rotationJitter;

        private Vector3 _startPos;
        private bool _started;
        private float _phase;
        private float _noiseSeed;

        private void Awake()
        {
            if (_randomStartPhase)
            {
                _phase = Random.value * Mathf.PI * 2f;
            }
            _noiseSeed = Random.value * 999f;
        }

        private void Update()
        {
            // Read here, not in Awake: a pool or a spawner places the object after its activation.
            if (!_started)
            {
                _started = true;
                _startPos = _localSpace ? transform.localPosition : transform.position;
            }

            float t = _useUnscaledTime ? Time.unscaledTime : Time.time;
            float dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

            // Rotation
            if (_enableRotation && _degreesPerSecond.sqrMagnitude > 0f)
            {
                Vector3 speed = _degreesPerSecond;
                if (_rotationJitter > 0f)
                {
                    float noiseTime = t + _noiseSeed;
                    speed += new Vector3(
                        (Mathf.PerlinNoise(noiseTime, 0f) - 0.5f) * 2f * speed.x * _rotationJitter,
                        (Mathf.PerlinNoise(0f, noiseTime) - 0.5f) * 2f * speed.y * _rotationJitter,
                        (Mathf.PerlinNoise(noiseTime, noiseTime) - 0.5f) * 2f * speed.z * _rotationJitter
                    );
                }

                transform.Rotate(speed * dt, _rotationSpace);
            }

            // Floating
            float perlin = (Mathf.PerlinNoise(_noiseSeed, t * _noiseSpeed) - 0.5f) * 2f;
            float amplitude = _floatAmplitude * (1f + perlin * _noise);
            float sine = Mathf.Sin((t + _phase) * Mathf.PI * 2f * _floatFrequency);
            Vector3 offset = _floatAxis.normalized * (sine * amplitude);

            if (_localSpace)
            {
                transform.localPosition = _startPos + offset;
            }
            else
            {
                transform.position = _startPos + offset;
            }
        }

        private void OnDisable()
        {
            if (!_started) return;
            _started = false;

            // Reset to start position to avoid drifting when re-enabled
            if (_localSpace)
            {
                transform.localPosition = _startPos;
            }
            else
            {
                transform.position = _startPos;
            }
        }
    }
}
