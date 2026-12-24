using System;
using System.Threading;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>Direction along which <see cref="UIClipReveal"/> uncovers its content.</summary>
    public enum ClipRevealAxis { Horizontal, Vertical }

    /// <summary>Where the revealed area starts: centered (both sides at once) or from one edge.</summary>
    public enum ClipRevealOrigin { Center, Start, End }

    /// <summary>
    /// Unfolds its children by animating the clip area of a RectMask2D: nothing is stretched, only the
    /// visible region grows (scroll, toolbar unfold, screen switching on). Put it on a parent with the same
    /// rect as the content. Negative padding (overflow margin) keeps children that exceed the rect visible.
    /// Interruptible, runs on unscaled time. Start = left (horizontal) or bottom (vertical).
    /// </summary>
    [RequireComponent(typeof(RectMask2D))]
    public class UIClipReveal : MonoBehaviour
    {
        [Tooltip("Horizontal = uncovers left/right, Vertical = uncovers bottom/top.")]
        [SerializeField] private ClipRevealAxis _axis = ClipRevealAxis.Horizontal;

        [Tooltip("Center = grows from the middle towards both sides. Start = from left/bottom. End = from right/top.")]
        [SerializeField] private ClipRevealOrigin _origin = ClipRevealOrigin.Center;

        [Tooltip("Visible fraction of the rect when hidden and when a Show starts (0.06 = a thin strip).")]
        [SerializeField, Range(0f, 1f)] private float _hiddenFraction = 0.06f;

        [Tooltip("Seconds to unfold.")]
        [SerializeField] private float _showDuration = 0.35f;

        [Tooltip("Easing of the unfold.")]
        [SerializeField] private EaseType _showEase = EaseType.OutCubic;

        [Tooltip("Seconds to fold back.")]
        [SerializeField] private float _hideDuration = 0.2f;

        [Tooltip("Easing of the fold.")]
        [SerializeField] private EaseType _hideEase = EaseType.InQuad;

        [Tooltip("Soft edge in pixels on the moving borders (0 = sharp cut).")]
        [SerializeField] private int _edgeSoftness = 16;

        [Tooltip("Pixels the content may overflow this rect (icons, decorations) without being clipped.")]
        [SerializeField] private float _overflowMargin = 80f;

        [Tooltip("Hidden on Awake. Off = shown on Awake.")]
        [SerializeField] private bool _startHidden = true;

        [Tooltip("Deactivates this GameObject once a Hide completes, and reactivates it on Show.")]
        [SerializeField] private bool _deactivateWhenHidden = true;

        [Tooltip("Raised when a Show has fully completed.")]
        [SerializeField] private UnityEvent _onShown = new UnityEvent();

        [Tooltip("Raised when a Hide has fully completed.")]
        [SerializeField] private UnityEvent _onHidden = new UnityEvent();

        private RectMask2D _mask;
        private CancellationTokenSource _cts;
        private float _visible = 1f;
        private bool _isVisible = true;
        // A Show/Hide already set the state: Awake must not override it (the SetActive of a Show may be what runs it).
        private bool _stateRequested;

        /// <summary>Raised when a Show has fully completed.</summary>
        public event Action Shown;

        /// <summary>Raised when a Hide has fully completed.</summary>
        public event Action Hidden;

        /// <summary>True once Show was requested (even while animating), false once Hide was.</summary>
        public bool IsVisible => _stateRequested ? _isVisible : !_startHidden;

        private void Awake()
        {
            if (_stateRequested) return;
            if (_startHidden) HideImmediate(); else ShowImmediate();
        }

        private void OnDestroy()
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }

        /// <summary>
        /// Unfolds the content from the current state. Completes when done or superseded. A cancellation of
        /// <paramref name="cancellationToken"/> leaves it where it is and throws <see cref="OperationCanceledException"/>.
        /// </summary>
        public Awaitable Show(CancellationToken cancellationToken = default) => Animate(true, cancellationToken);

        /// <summary>Folds the content back. Same completion rules as <see cref="Show"/>.</summary>
        public Awaitable Hide(CancellationToken cancellationToken = default) => Animate(false, cancellationToken);

        /// <summary>Plays Show if hidden, Hide otherwise.</summary>
        // async void: an exception of a Shown/Hidden listener reaches the Console, nobody reads the Awaitable here.
        public async void Toggle() => await (IsVisible ? Hide() : Show());

        /// <summary>Fully revealed, no animation nor event.</summary>
        public void ShowImmediate()
        {
            CancelRunning();
            _isVisible = true;
            if (_deactivateWhenHidden) gameObject.SetActive(true);
            SetRaycasts(true);
            Apply(1f);
        }

        /// <summary>Folded, no animation nor event.</summary>
        public void HideImmediate()
        {
            CancelRunning();
            _isVisible = false;
            SetRaycasts(false);
            Apply(_hiddenFraction);
            if (_deactivateWhenHidden) gameObject.SetActive(false);
        }

        private async Awaitable Animate(bool show, CancellationToken externalToken)
        {
            CancelRunning();
            _isVisible = show;

            if (show && !gameObject.activeSelf)
            {
                Apply(_hiddenFraction);
                gameObject.SetActive(true);
            }
            SetRaycasts(show);

            var cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken, destroyCancellationToken);
            _cts = cts;
            float from = _visible;
            float to = show ? 1f : _hiddenFraction;
            try
            {
                await UITween.Run(show ? _showDuration : _hideDuration, t => Apply(Mathf.LerpUnclamped(from, to, t)),
                    show ? _showEase : _hideEase, true, cts.Token);
            }
            catch (OperationCanceledException)
            {
                if (externalToken.IsCancellationRequested) throw;
                // The cancellation resumes this code inside the new call: let it finish before the old caller goes on.
                await Awaitable.NextFrameAsync();
                return;
            }
            finally
            {
                if (_cts == cts) _cts = null;
                cts.Dispose();
            }

            if (show)
            {
                _onShown.Invoke();
                Shown?.Invoke();
            }
            else
            {
                if (_deactivateWhenHidden) gameObject.SetActive(false);
                _onHidden.Invoke();
                Hidden?.Invoke();
            }
        }

        // Shrinks the mask padding on the axis so `fraction` of the rect is visible, plus the overflow margin once open.
        private void Apply(float fraction)
        {
            _visible = fraction;
            if (_mask == null) _mask = GetComponent<RectMask2D>();

            bool horizontal = _axis == ClipRevealAxis.Horizontal;
            Rect rect = _mask.rectTransform.rect;
            float size = horizontal ? rect.width : rect.height;
            float openPad = -_overflowMargin;

            float startPad, endPad;
            switch (_origin)
            {
                case ClipRevealOrigin.Start: startPad = openPad; endPad = Mathf.LerpUnclamped(size, openPad, fraction); break;
                case ClipRevealOrigin.End: startPad = Mathf.LerpUnclamped(size, openPad, fraction); endPad = openPad; break;
                default: startPad = endPad = Mathf.LerpUnclamped(size * 0.5f, openPad, fraction); break;
            }

            // RectMask2D padding = (left, bottom, right, top).
            _mask.padding = horizontal
                ? new Vector4(startPad, -_overflowMargin, endPad, -_overflowMargin)
                : new Vector4(-_overflowMargin, startPad, -_overflowMargin, endPad);
            _mask.softness = horizontal ? new Vector2Int(_edgeSoftness, 0) : new Vector2Int(0, _edgeSoftness);
        }

        private void SetRaycasts(bool on)
        {
            if (!TryGetComponent(out CanvasGroup group)) return;
            group.interactable = on;
            group.blocksRaycasts = on;
        }

        // First step of every Show/Hide.
        private void CancelRunning()
        {
            if (!_stateRequested)
            {
                // Called before Awake: start from the state it would have set.
                _stateRequested = true;
                _visible = _startHidden ? _hiddenFraction : 1f;
            }
            _cts?.Cancel();
            _cts = null;
        }
    }
}
