using System;
using System.Threading;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Feedback of a drop slot: lights up while a compatible item is held, grows when the item is above it, pops when it is
    /// accepted and shakes when it is refused. The game keeps the rule and calls <see cref="SetCandidate"/>,
    /// <see cref="Accept"/> and <see cref="Reject"/>. The held item must not block raycasts, as for any drop.
    /// </summary>
    [AddComponentMenu("MyUnityPackage/Visual Effects/UI Drop Feedback")]
    public class UIDropFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("Transform that grows and shakes. Leave empty to animate this object.")]
        [SerializeField] private Transform _target;
        [Tooltip("Light around or behind the slot. Optional.")]
        [SerializeField] private UIGlow _glow;

        [Header("While a compatible item is held")]
        [Tooltip("Color of the light.")]
        [SerializeField] private Color _color = new Color(1f, 0.85f, 0.4f);
        [Tooltip("Strength of the light while the item is held elsewhere.")]
        [SerializeField, Min(0f)] private float _candidateIntensity = 0.5f;
        [Tooltip("Strength of the light while the item is above the slot.")]
        [SerializeField, Min(0f)] private float _hoverIntensity = 1.1f;
        [Tooltip("Scale while the item is above the slot.")]
        [SerializeField, Min(0f)] private float _hoverScale = 1.08f;
        [Tooltip("Seconds between two of these states.")]
        [SerializeField, Min(0f)] private float _fadeDuration = 0.15f;

        [Header("Accepted")]
        [Tooltip("Scale at the impact.")]
        [SerializeField, Min(0f)] private float _acceptScale = 1.2f;
        [Tooltip("Seconds to settle back.")]
        [SerializeField, Min(0f)] private float _acceptDuration = 0.5f;
        [Tooltip("Ease of the way back. OutElastic wobbles, OutCubic does not.")]
        [SerializeField] private EaseType _acceptEase = EaseType.OutElastic;

        [Header("Refused")]
        [Tooltip("Color of the light.")]
        [SerializeField] private Color _rejectColor = new Color(1f, 0.4f, 0.35f);
        [Tooltip("Distance of the shake, in pixels of the canvas.")]
        [SerializeField, Min(0f)] private float _shakeDistance = 14f;
        [Tooltip("Number of swings.")]
        [SerializeField, Min(0f)] private float _shakes = 3f;
        [Tooltip("Seconds the shake lasts.")]
        [SerializeField, Min(0f)] private float _rejectDuration = 0.35f;

        private bool _candidate;
        private bool _hovered;
        private bool _captured;
        private bool _shaking;
        private RestScale _restScale;
        private Vector3 _restPosition;
        private float _scale = 1f;
        private float _intensity;
        private CancellationTokenSource _cts;

        private Transform Target => _target ? _target : transform;

        private void Awake() => SetLight(0f);

        // A slot can become a candidate while it is still hidden.
        private void OnEnable()
        {
            if (_candidate) PlayState();
        }

        /// <summary>
        /// On: the slot lights up, because it could take the item being held. Off: it goes back to rest. Light every slot
        /// instead of the right one when finding it is the player's task.
        /// </summary>
        public void SetCandidate(bool candidate)
        {
            if (_candidate == candidate) return;
            _candidate = candidate;
            PlayState();
        }

        /// <summary>Impact of an accepted item. Call it when the item lands.</summary>
        public void Accept()
        {
            _candidate = false;
            _ = Animate(_color, _hoverIntensity, _acceptScale, _acceptDuration, _acceptEase, 0f);
        }

        /// <summary>Shake of a refused item.</summary>
        public void Reject()
        {
            _candidate = false;
            _ = Animate(_rejectColor, _hoverIntensity, _scale, _rejectDuration, EaseType.OutCubic, _shakeDistance);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (_candidate) PlayState();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            if (_candidate) PlayState();
        }

        private void PlayState() => _ = Animate(_color, _intensity, _scale, _fadeDuration, EaseType.OutCubic, 0f);

        // Goes from the given light and scale to those of the current state. One animation owns the slot at a time.
        private async Awaitable Animate(Color color, float fromIntensity, float fromScale, float duration, EaseType ease, float shake)
        {
            if (!isActiveAndEnabled) return;
            _cts?.Cancel();
            RestorePosition();
            if (!_captured)
            {
                _captured = true;
                _restScale = RestScale.Share(Target);
            }
            _restPosition = Target.localPosition;

            float toIntensity = !_candidate ? 0f : _hovered ? _hoverIntensity : _candidateIntensity;
            float toScale = _candidate && _hovered ? _hoverScale : 1f;
            if (_glow != null) _glow.color = color;

            var cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            _cts = cts;
            _shaking = shake > 0f;
            try
            {
                await UITween.Run(duration, t =>
                {
                    SetLight(Mathf.Lerp(fromIntensity, toIntensity, t));
                    _scale = Mathf.LerpUnclamped(fromScale, toScale, UITween.Evaluate(ease, t));
                    _restScale.Apply(_scale);
                    if (shake > 0f)
                        Target.localPosition = _restPosition + Vector3.right * (shake * (1f - t) * Mathf.Sin(2f * Mathf.PI * _shakes * t));
                }, EaseType.Linear, cancellationToken: cts.Token);
                _shaking = false;
                // At rest, the scale belongs to the game again.
                if (Mathf.Approximately(toScale, 1f)) ReleaseScale();
            }
            catch (OperationCanceledException)
            {
                // Replaced by a newer state, or disabled: both take care of the pose.
            }
            finally
            {
                if (_cts == cts) _cts = null;
                cts.Dispose();
            }
        }

        private void RestorePosition()
        {
            if (_shaking) Target.localPosition = _restPosition;
            _shaking = false;
        }

        private void ReleaseScale()
        {
            _captured = false;
            _restScale.Release();
        }

        private void SetLight(float intensity)
        {
            _intensity = intensity;
            if (_glow == null) return;
            _glow.Intensity = intensity;
            _glow.enabled = intensity > 0f;
        }

        private void OnDisable()
        {
            _cts?.Cancel();
            RestorePosition();
            if (_captured)
            {
                _restScale.Apply(1f);
                ReleaseScale();
            }
            _candidate = false;
            _hovered = false;
            _scale = 1f;
            SetLight(0f);
        }
    }
}
