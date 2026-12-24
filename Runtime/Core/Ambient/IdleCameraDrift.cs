using System.Collections;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Idle camera life: once the watched transform (usually the player) has stood still for a while,
    /// the camera starts a slow drift or breathing zoom, fading in; any movement fades it out quickly.
    /// The offset is added after whatever moves the camera (follow script, Cinemachine) and removed once the frame is
    /// drawn, so nothing else ever reads it.
    /// </summary>
    // After the CinemachineBrain (100), before ParallaxLayer (300).
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Camera))]
    public class IdleCameraDrift : MonoBehaviour
    {
        /// <summary>Shape of the idle motion.</summary>
        public enum DriftStyle
        {
            /// <summary>Slow vertical bob, like floating.</summary>
            Float,
            /// <summary>Lazy figure-eight drift on both axes.</summary>
            FigureEight,
            /// <summary>Gentle zoom in and out (orthographic size or field of view).</summary>
            Breathe
        }

        [Tooltip("Transform whose movement cancels the idle state (the player). Empty = the camera's parent.")]
        [SerializeField] private Transform _watched;

        [Tooltip("Shape of the idle motion.")]
        [SerializeField] private DriftStyle _style = DriftStyle.Float;

        [Tooltip("Seconds without movement before the idle motion starts.")]
        [SerializeField] private float _idleDelay = 5f;

        [Tooltip("World distance per second below which the watched transform counts as still.")]
        [SerializeField] private float _stillSpeed = 0.05f;

        [Tooltip("Seconds of one full cycle of the motion.")]
        [SerializeField] private float _period = 6f;

        [Tooltip("Drift amplitude in world units (Float and FigureEight).")]
        [SerializeField] private float _amplitude = 0.08f;

        [Tooltip("Zoom amplitude as a fraction of the orthographic size or field of view (Breathe). 0.03 = 3%.")]
        [SerializeField] private float _zoomAmplitude = 0.03f;

        [Tooltip("Seconds for the idle motion to fade in.")]
        [SerializeField] private float _fadeInDuration = 2f;

        [Tooltip("Seconds for the idle motion to fade out once the watched transform moves.")]
        [SerializeField] private float _fadeOutDuration = 0.35f;

        private Camera _camera;
        private Vector3 _lastWatchedPosition;
        private float _stillTime;
        private float _weight;
        private float _phase;
        private Vector3 _appliedOffset;
        private float _appliedZoom;

        private Transform Watched => _watched ? _watched : transform.parent;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void OnEnable()
        {
            if (Watched) _lastWatchedPosition = Watched.position;
            _stillTime = 0f;
            _weight = 0f;
            StartCoroutine(RemoveOnceDrawn());
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            RemoveApplied();
        }

        private void LateUpdate()
        {
            // Already done by RemoveOnceDrawn, except in batch mode where no frame is drawn.
            RemoveApplied();

            // The motion freezes during a pause (time scale 0), but stays applied: the camera must not jump.
            float deltaTime = Time.deltaTime;
            if (deltaTime > 0f) UpdateIdleState(deltaTime);
            if (_weight <= 0f) return;

            _phase += deltaTime * 2f * Mathf.PI / Mathf.Max(_period, Mathf.Epsilon);
            ApplyMotion();
        }

        private IEnumerator RemoveOnceDrawn()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                RemoveApplied();
            }
        }

        private void UpdateIdleState(float deltaTime)
        {
            Transform watched = Watched;
            if (watched)
            {
                Vector3 position = watched.position;
                float speed = (position - _lastWatchedPosition).magnitude / deltaTime;
                _lastWatchedPosition = position;
                _stillTime = speed > _stillSpeed ? 0f : _stillTime + deltaTime;
            }

            bool idle = _stillTime >= _idleDelay;
            float fadeDuration = idle ? _fadeInDuration : _fadeOutDuration;
            float step = fadeDuration > 0f ? deltaTime / fadeDuration : 1f;
            _weight = Mathf.MoveTowards(_weight, idle ? 1f : 0f, step);
            if (_weight <= 0f) _phase = 0f;
        }

        private void ApplyMotion()
        {
            // Smoothstep keeps the start and stop of the motion soft.
            float weight = _weight * _weight * (3f - 2f * _weight);

            switch (_style)
            {
                case DriftStyle.Float:
                    _appliedOffset = new Vector3(0f, Mathf.Sin(_phase) * _amplitude, 0f) * weight;
                    break;
                case DriftStyle.FigureEight:
                    _appliedOffset = new Vector3(Mathf.Sin(_phase), Mathf.Sin(_phase * 2f) * 0.5f, 0f) * (_amplitude * weight);
                    break;
                case DriftStyle.Breathe:
                    float baseSize = _camera.orthographic ? _camera.orthographicSize : _camera.fieldOfView;
                    _appliedZoom = baseSize * _zoomAmplitude * Mathf.Sin(_phase) * weight;
                    break;
            }

            transform.localPosition += _appliedOffset;
            if (_camera.orthographic) _camera.orthographicSize += _appliedZoom;
            else _camera.fieldOfView += _appliedZoom;
        }

        private void RemoveApplied()
        {
            if (_appliedOffset != Vector3.zero) transform.localPosition -= _appliedOffset;
            if (_appliedZoom != 0f)
            {
                if (_camera.orthographic) _camera.orthographicSize -= _appliedZoom;
                else _camera.fieldOfView -= _appliedZoom;
            }
            _appliedOffset = Vector3.zero;
            _appliedZoom = 0f;
        }
    }
}
