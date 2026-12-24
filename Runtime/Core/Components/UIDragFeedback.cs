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
    /// writing so the owner's own reset wins. The owner can then call <see cref="SettleFrom"/> so the element glides
    /// to its new place instead of jumping there.
    /// </summary>
    public class UIDragFeedback : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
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

        [Tooltip("Seconds to glide to the final place, when the drag handler calls SettleFrom.")]
        [SerializeField] private float _settleDuration = 0.25f;

        [Tooltip("Ease of the glide. OutBack goes slightly past the place and comes back.")]
        [SerializeField] private EaseType _settleEase = EaseType.OutCubic;

        [Tooltip("Degrees of tilt per screen pixel moved during one frame (0 = no tilt).")]
        [SerializeField] private float _tiltPerPixel = 0.6f;

        [Tooltip("Maximum tilt in degrees, both sides.")]
        [SerializeField] private float _maxTilt = 12f;

        [Tooltip("How fast the tilt follows the drag (higher = snappier).")]
        [SerializeField] private float _tiltResponsiveness = 12f;

        private Vector3 _restPosition;
        private Vector3 _restScale;
        private Quaternion _restRotation;
        private Transform _restParent;
        private bool _captured;
        private bool _dragging;
        private bool _settling;
        private float _tilt;
        private float _targetTilt;
        private float _scaleFactor = 1f;
        private CancellationTokenSource _scaleCts;

        private Transform Target => _target ? _target : transform;

        // False once someone else reparented the element: its pose is no longer ours to write.
        private bool OwnsPose => _captured && Target.parent == _restParent;

        // Sent at the press, before any drag handler: an element caught in flight is back at rest when its owner reads its pose.
        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            if (!_settling && Mathf.Approximately(_scaleFactor, 1f) && Mathf.Approximately(_tilt, 0f)) return;
            RestorePose(true);
            Release();
        }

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

        /// <summary>
        /// Glides from <paramref name="worldPosition"/> (where the element was released) to its current place. Put the element
        /// at its final place first (parent, position, scale), then call this. Works for a return as for a drop. Completes at
        /// the landing, or one frame after the element is moved, caught again or disabled.
        /// Inside a LayoutGroup, assign a visual child as the target: the layout owns the position of the element itself.
        /// </summary>
        public async Awaitable SettleFrom(Vector3 worldPosition)
        {
            if (!isActiveAndEnabled) return;
            float heldScale = _captured ? _scaleFactor : 1f;
            float heldTilt = _captured ? _tilt : 0f;
            // The owner has just placed the element: only the position of a separate target is still ours.
            RestorePose(Target != transform);
            Release();
            // A layout group places its new child now rather than at the end of the frame.
            Canvas.ForceUpdateCanvases();

            _captured = true;
            _settling = true;
            _restParent = Target.parent;
            _restPosition = Target.localPosition;
            _restScale = Target.localScale;
            _restRotation = Target.localRotation;
            Vector3 from = worldPosition + (Target.position - transform.position);
            try
            {
                await UITween.Run(_settleDuration, t =>
                {
                    if (!OwnsPose) return;
                    _scaleFactor = Mathf.LerpUnclamped(heldScale, 1f, t);
                    _tilt = Mathf.LerpUnclamped(heldTilt, 0f, t);
                    // Read again each frame: the place may move, in a scrolling list for example.
                    Vector3 place = _restParent.TransformPoint(_restPosition);
                    Target.position = Vector3.LerpUnclamped(from, place, t);
                    Target.localScale = _restScale * _scaleFactor;
                    Target.localRotation = _restRotation * Quaternion.Euler(0f, 0f, _tilt);
                }, _settleEase, cancellationToken: StartAnimation());
                RestorePose(true);
                Release();
            }
            catch (OperationCanceledException)
            {
                // Moved by its owner, caught again or disabled: the pose is already sorted out. The caller resumes on the next
                // frame, because Unity refuses to reparent an object in the middle of its deactivation.
                await Awaitable.NextFrameAsync();
            }
        }

        private void Update()
        {
            if (!_captured) return;
            if (!OwnsPose)
            {
                Release();
                return;
            }
            if (_settling) return;
            if (!_dragging && Mathf.Approximately(_tilt, 0f))
            {
                // Back at rest: from now on, the pose belongs to the game again.
                if (Mathf.Approximately(_scaleFactor, 1f)) Release();
                return;
            }

            // Without new drag deltas the tilt settles back to upright.
            _tilt = Mathf.Lerp(_tilt, _targetTilt, 1f - Mathf.Exp(-_tiltResponsiveness * Time.unscaledDeltaTime));
            _targetTilt = Mathf.Lerp(_targetTilt, 0f, 1f - Mathf.Exp(-_tiltResponsiveness * Time.unscaledDeltaTime));
            if (!_dragging && Mathf.Abs(_tilt) < 0.01f) _tilt = 0f;
            Target.localRotation = _restRotation * Quaternion.Euler(0f, 0f, _tilt);
        }

        private async Awaitable AnimateScale(float goal, float duration, EaseType ease)
        {
            CancellationToken token = StartAnimation();
            float from = _scaleFactor;
            try
            {
                await UITween.Run(duration, t =>
                {
                    if (!OwnsPose) return;
                    _scaleFactor = Mathf.LerpUnclamped(from, goal, t);
                    Target.localScale = _restScale * _scaleFactor;
                }, ease, cancellationToken: token);
            }
            catch (OperationCanceledException)
            {
                // A newer transition took over, or the object was destroyed.
            }
        }

        private CancellationToken StartAnimation()
        {
            _scaleCts?.Cancel();
            _scaleCts?.Dispose();
            _scaleCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            return _scaleCts.Token;
        }

        private void RestorePose(bool withPosition)
        {
            if (!OwnsPose) return;
            Target.localScale = _restScale;
            Target.localRotation = _restRotation;
            if (_settling && withPosition) Target.localPosition = _restPosition;
        }

        // Stops animating without touching the pose (the owner resets it).
        private void Release()
        {
            _scaleCts?.Cancel();
            _captured = false;
            _dragging = false;
            _settling = false;
            _scaleFactor = 1f;
            _tilt = 0f;
            _targetTilt = 0f;
        }

        private void OnDisable()
        {
            // A hidden element never stays enlarged, tilted or halfway.
            RestorePose(true);
            Release();
        }

        private void OnDestroy()
        {
            _scaleCts?.Dispose();
        }
    }
}
