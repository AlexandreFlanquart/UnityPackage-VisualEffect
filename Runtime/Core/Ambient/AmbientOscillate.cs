using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Oscillates the object back and forth along an axis (sine wave around the start position).
    /// Procedural ambient motion, Update-based. (Formerly LinearMoveObjevt.)
    /// </summary>
    public class AmbientOscillate : MonoBehaviour
    {
        [Tooltip("Direction of movement (default is up)")]
        [SerializeField] private Vector3 _axis = Vector3.up;

        [Tooltip("Maximum distance from the start position (meters)")]
        [SerializeField] private float _amplitude = 0.1f;

        [Tooltip("Oscillation frequency (cycles per second)")]
        [SerializeField] private float _frequency = 1f;

        [Tooltip("Move in local space (true) or world space (false)")]
        [SerializeField] private bool _localSpace = true;

        [Tooltip("Use unscaled time (not affected by time scale, useful for menus or pause)")]
        [SerializeField] private bool _useUnscaledTime;

        [Tooltip("Randomize starting phase to prevent synchronized movement between objects")]
        [SerializeField] private bool _randomStartPhase = true;

        // Stores the initial position of the object
        private Vector3 _startPos;
        private bool _started;
        // Internal time offset (randomized if enabled)
        private float _phase;

        private void Awake()
        {
            if (_randomStartPhase)
            {
                _phase = Random.value * 100f;
            }
        }

        private void Update()
        {
            // Read here, not in Awake: a pool or a spawner places the object after its activation.
            if (!_started)
            {
                _started = true;
                _startPos = _localSpace ? transform.localPosition : transform.position;
            }

            float t = (_useUnscaledTime ? Time.unscaledTime : Time.time) + _phase;
            Vector3 offset = _axis.normalized * (Mathf.Sin(t * Mathf.PI * 2f * _frequency) * _amplitude);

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
