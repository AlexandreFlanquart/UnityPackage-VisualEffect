using System;
using System.Threading;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Drag feedback for a uGUI element: it grows when picked up, tilts with the drag speed while held,
    /// and eases back to its rest scale and rotation when released. Add it next to the component that
    /// handles the drag itself (both receive the drag events). No DOTween needed.
    /// The rest pose is captured on the first drag move, after the drag handler may have reparented the
    /// element; once the element changes parent again (snapped back, dropped), this component stops
    /// writing so the owner's own reset wins.
    /// </summary>
    public class UIDragFeedback : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Tooltip("Transform that is scaled and tilted. Leave empty to animate this object.")]
        [SerializeField] private Transform _target;

        [Tooltip("Scale multiplier while the element is held (1.25 = 25% bigger).")]
        [SerializeField] private float _liftScale = 1.25f;

        [Tooltip("Seconds to reach the held scale.")]
        [SerializeField] private float _liftDuration = 0.18f;

        [Tooltip("Ease of the pick-up; OutBack gives a small overshoot.")]
        [SerializeField] private EaseType _liftEase = EaseType.OutBack;

        [Tooltip("Seconds to come back to the rest scale and rotation on release.")]
        [SerializeField] private float _releaseDuration = 0.15f;

        [Tooltip("Degrees of tilt per screen pixel moved during one frame (0 = no tilt).")]
        [SerializeField] private float _tiltPerPixel = 0.6f;

        [Tooltip("Maximum tilt in degrees, both sides.")]
        [SerializeField] private float _maxTilt = 12f;

        [Tooltip("How fast the tilt follows the drag (higher = snappier).")]
        [SerializeField] private float _tiltResponsiveness = 12f;

        private Vector3 _restScale;
        private Quaternion _restRotation;
        private Transform _restParent;
        private bool _captured;
        private bool _dragging;
        private float _tilt;
        private float _targetTilt;
        private float _scaleFactor = 1f;
        private CancellationTokenSource _scaleCts;

        private Transform Target => _target ? _target : transform;

        // False once someone else reparented the element: its pose is no longer ours to write.
        private bool OwnsPose => _captured && Target.parent == _restParent;

        public void OnBeginDrag(PointerEventData eventData)
        {
            _dragging = true;
            _captured = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            if (!_captured)
            {
                _captured = true;
                _restScale = Target.localScale;
                _restRotation = Target.localRotation;
                _restParent = Target.parent;
                _scaleFactor = 1f;
                _tilt = 0f;
                _ = AnimateScale(_liftScale, _liftDuration, _liftEase);
            }

            // Dragging right leans the element clockwise, like an object swinging under the finger.
            _targetTilt = Mathf.Clamp(-eventData.delta.x * _tiltPerPixel, -_maxTilt, _maxTilt);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            _dragging = false;
            _targetTilt = 0f;
            if (OwnsPose) _ = AnimateScale(1f, _releaseDuration, EaseType.OutCubic);
            else Release();
        }

        private void Update()
        {
            if (!_captured) return;
            if (!OwnsPose)
            {
                Release();
                return;
            }
            if (!_dragging && Mathf.Approximately(_tilt, 0f)) return;

            // Without new drag deltas the tilt settles back to upright.
            _tilt = Mathf.Lerp(_tilt, _targetTilt, 1f - Mathf.Exp(-_tiltResponsiveness * Time.unscaledDeltaTime));
            _targetTilt = Mathf.Lerp(_targetTilt, 0f, 1f - Mathf.Exp(-_tiltResponsiveness * Time.unscaledDeltaTime));
            if (!_dragging && Mathf.Abs(_tilt) < 0.01f) _tilt = 0f;
            Target.localRotation = _restRotation * Quaternion.Euler(0f, 0f, _tilt);
        }

        private async Awaitable AnimateScale(float goal, float duration, EaseType ease)
        {
            _scaleCts?.Cancel();
            _scaleCts?.Dispose();
            _scaleCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);

            float from = _scaleFactor;
            try
            {
                await UITween.Run(duration, t =>
                {
                    if (!OwnsPose) return;
                    _scaleFactor = Mathf.LerpUnclamped(from, goal, t);
                    Target.localScale = _restScale * _scaleFactor;
                }, ease, cancellationToken: _scaleCts.Token);
            }
            catch (OperationCanceledException)
            {
                // A newer transition took over, or the object was destroyed.
            }
        }

        // Stops animating without touching the pose (the owner resets it).
        private void Release()
        {
            _scaleCts?.Cancel();
            _captured = false;
            _dragging = false;
            _scaleFactor = 1f;
            _tilt = 0f;
            _targetTilt = 0f;
        }

        private void OnDisable()
        {
            // A hidden element never stays enlarged or tilted.
            if (OwnsPose)
            {
                Target.localScale = _restScale;
                Target.localRotation = _restRotation;
            }
            Release();
        }

        private void OnDestroy()
        {
            _scaleCts?.Dispose();
        }
    }
}
