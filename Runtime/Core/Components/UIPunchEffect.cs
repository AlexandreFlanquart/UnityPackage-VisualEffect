using System;
using System.Threading;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Light impact on a UI element (or any transform): squashes it as if something landed on it,
    /// then springs back to its rest scale with a small optional rotation kick. Call <see cref="Play"/>
    /// from code or a UnityEvent (e.g. when an item is dropped on a slot). No DOTween needed.
    /// </summary>
    public class UIPunchEffect : MonoBehaviour
    {
        [Tooltip("Transform that is punched. Leave empty to punch this object.")]
        [SerializeField] private Transform _target;

        [Tooltip("Squash at impact: width grows and height shrinks by this fraction (0.15 = 15%).")]
        [SerializeField] private float _squash = 0.15f;

        [Tooltip("Uniform pop added at impact on top of the squash (0.1 = 10% bigger).")]
        [SerializeField] private float _pop = 0.1f;

        [Tooltip("Rotation kick in degrees at impact, alternating sides between plays (0 = none).")]
        [SerializeField] private float _rotationKick = 6f;

        [Tooltip("Seconds to settle back to rest.")]
        [SerializeField] private float _duration = 0.4f;

        [Tooltip("Ease of the settle; OutElastic gives a jelly wobble, OutBack a single rebound.")]
        [SerializeField] private EaseType _ease = EaseType.OutElastic;

        private Vector3 _restScale;
        private Quaternion _restRotation;
        private bool _playing;
        private float _kickSign = 1f;
        private CancellationTokenSource _cts;

        private Transform Target => _target ? _target : transform;

        private void OnEnable()
        {
            _restScale = Target.localScale;
            _restRotation = Target.localRotation;
        }

        /// <summary>Plays the impact; a new call restarts it from the rest pose.</summary>
        public void Play() => _ = PlayAsync();

        /// <summary>Plays the impact and completes when the element is back at rest.</summary>
        public async Awaitable PlayAsync(CancellationToken cancellationToken = default)
        {
            if (!isActiveAndEnabled) return;

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken, cancellationToken);

            if (!_playing)
            {
                _restScale = Target.localScale;
                _restRotation = Target.localRotation;
            }
            _playing = true;
            _kickSign = -_kickSign;

            var impactScale = new Vector3(1f + _squash + _pop, 1f - _squash + _pop, 1f);
            float kick = _rotationKick * _kickSign;
            try
            {
                await UITween.Run(_duration, t =>
                {
                    Vector3 factor = Vector3.LerpUnclamped(impactScale, Vector3.one, t);
                    Target.localScale = Vector3.Scale(_restScale, factor);
                    Target.localRotation = _restRotation * Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(kick, 0f, t));
                }, _ease, cancellationToken: _cts.Token);
                _playing = false;
            }
            catch (OperationCanceledException)
            {
                // Restarted by a newer play (which keeps the captured rest pose) or destroyed.
                if (cancellationToken.IsCancellationRequested) RestoreRest();
            }
        }

        private void RestoreRest()
        {
            if (!_playing) return;
            Target.localScale = _restScale;
            Target.localRotation = _restRotation;
            _playing = false;
        }

        private void OnDisable()
        {
            _cts?.Cancel();
            RestoreRest();
        }

        private void OnDestroy()
        {
            _cts?.Dispose();
        }
    }
}
