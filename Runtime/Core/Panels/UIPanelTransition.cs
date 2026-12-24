using System;
using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Animated show/hide of a panel: the CanvasGroup fades while the content child moves with the
    /// profile's style, its children can cascade in, and an optional backdrop dims behind it.
    /// Interruptible: a Hide during a Show (or the opposite) continues from the current pose, no jump.
    /// Raycasts are blocked as soon as a Hide starts. Runs on unscaled time.
    /// Next to a <see cref="CanvasHelper"/> (a <c>UI_Base</c> screen), it is driven by the screen's own Show/Hide:
    /// do not call this component's Show/Hide directly there.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class UIPanelTransition : MonoBehaviour, ICanvasTransition
    {
        [Tooltip("Look and timing of the show/hide. Can be swapped at runtime; takes effect from the next transition.")]
        [SerializeField] private UIPanelTransitionProfileSO _profile;

        [Tooltip("Child moved, scaled and rotated by the transition (the visual window). Leave empty to animate this object. "
               + "Required on a root canvas, whose own RectTransform is driven by Unity: assign its SafeArea or window. "
               + "No other script may move, scale or rotate it during a transition.")]
        [SerializeField] private RectTransform _content;

        [Tooltip("Optional full-screen image dimmed behind the panel. Keep it outside this object so its fade is not hidden by the CanvasGroup.")]
        [SerializeField] private Image _backdrop;

        [Tooltip("Hidden on Awake (alpha 0, no raycasts). Off = shown on Awake. Ignored next to a CanvasHelper, whose Hide On Start decides.")]
        [SerializeField] private bool _startHidden = true;

        [Tooltip("Raised when a Show has fully completed.")]
        [SerializeField] private UnityEvent _onShown = new UnityEvent();

        [Tooltip("Raised when a Hide has fully completed.")]
        [SerializeField] private UnityEvent _onHidden = new UnityEvent();

        private CanvasGroup _group;
        private RectTransform _target;
        private Vector2 _restPosition;
        // Last position given to the content: a different value means that a layout moved it since.
        private Vector2 _writtenPosition;
        private Vector3 _restScale;
        private Quaternion _restRotation;
        private RectTransform[] _children = Array.Empty<RectTransform>();
        private Vector3[] _childRestScales = Array.Empty<Vector3>();
        private float[] _childValues = Array.Empty<float>();
        private float[] _childFrom = Array.Empty<float>();
        // A cascade wrote the scale of the children: only then is it given back.
        private bool _childrenScaled;
        private bool _initialized;

        private CancellationTokenSource _cts;
        private Action<float> _applyStep;
        private bool _isVisible;
        // A Show/Hide (or the CanvasHelper) already set the state: Awake must not override it.
        private bool _stateRequested;
        // Content at its rest position, where a layout (SafeAreaFitter...) may still move it.
        private bool _atRest = true;
        private Action _onHideEnded;

        // State of the running transition, read by ApplyStep (no closure, no per-frame allocation).
        private bool _showing;
        private float _total;
        private float _duration;
        private EaseType _ease;
        private float _fadeFraction;
        private bool _usePeak;
        private Vector3 _peakScale;
        private float _fromAlpha;
        private float _toAlpha;
        private Vector3 _fromScale;
        private Vector3 _toScale;
        private Vector2 _fromOffset;
        private Vector2 _toOffset;
        private float _fromRotation;
        private float _toRotation;
        private float _fromBackdrop;
        private float _toBackdrop;
        private bool _cascade;

        // Current pose relative to rest, kept so an interrupted transition resumes from it.
        private Vector3 _scale = Vector3.one;
        private Vector2 _offset;
        private float _rotation;
        private float _backdropValue;

        /// <summary>Raised when a Show has fully completed.</summary>
        public event Action Shown;

        /// <summary>Raised when a Hide has fully completed.</summary>
        public event Action Hidden;

        /// <summary>Profile in use. Assigning one takes effect from the next transition.</summary>
        public UIPanelTransitionProfileSO Profile
        {
            get => _profile;
            set => _profile = value;
        }

        /// <summary>True once Show was requested (even while still animating), false once Hide was.</summary>
        public bool IsVisible => _isVisible;

        /// <summary>True while a transition is running.</summary>
        public bool IsAnimating => _cts != null;

        private void Awake()
        {
            EnsureInitialized();
            if (_stateRequested) return;
            if (_startHidden)
            {
                HideImmediate();
            }
            else
            {
                ShowImmediate();
            }
        }

        private void OnDisable()
        {
            // Never leave the panel mid-animation: snap to the end state of the last request.
            CancelTransition();
            ApplyEnd(_isVisible);
            if (!_isVisible) NotifyHideEnded();
        }

        private void OnDestroy()
        {
            CancelTransition();
        }

        #region Public API

        /// <summary>
        /// Animates the panel in. Completes when settled; returns silently if superseded by another
        /// Show/Hide. A cancellation of <paramref name="cancellationToken"/> leaves the pose where it is
        /// and throws <see cref="OperationCanceledException"/>.
        /// </summary>
        public Awaitable Show(CancellationToken cancellationToken = default) => Transition(true, cancellationToken);

        /// <summary>Animates the panel out. Same completion rules as <see cref="Show"/>.</summary>
        public Awaitable Hide(CancellationToken cancellationToken = default) => Transition(false, cancellationToken);

        /// <summary>Shows the panel at rest without animation nor event.</summary>
        public void ShowImmediate()
        {
            EnsureInitialized();
            CancelTransition();
            _stateRequested = true;
            _onHideEnded = null;
            _isVisible = true;
            SetInteractive(true);
            ApplyEnd(true);
        }

        /// <summary>Hides the panel without animation nor event (content back to its rest pose, alpha 0).</summary>
        public void HideImmediate()
        {
            EnsureInitialized();
            CancelTransition();
            _stateRequested = true;
            _isVisible = false;
            SetInteractive(false);
            ApplyEnd(false);
            NotifyHideEnded();
        }

        #endregion

        #region ICanvasTransition (driven by the CanvasHelper)

        void ICanvasTransition.PlayShow()
        {
            if (CanAnimate) Play(true);
            else ShowImmediate();
        }

        void ICanvasTransition.PlayHide(Action onHidden)
        {
            _onHideEnded = onHidden;
            if (CanAnimate) Play(false);
            else HideImmediate();
        }

        void ICanvasTransition.SetImmediate(bool shown)
        {
            if (shown) ShowImmediate();
            else HideImmediate();
        }

        // Not isActiveAndEnabled: it is still false when the Awake of another script shows the screen.
        private bool CanAnimate => enabled && gameObject.activeInHierarchy;

        // async void: an exception of a Shown/Hidden listener reaches the Console, nobody reads the Awaitable here.
        private async void Play(bool show) => await Transition(show, default);

        private void NotifyHideEnded()
        {
            Action callback = _onHideEnded;
            _onHideEnded = null;
            callback?.Invoke();
        }

        #endregion

        #region Transition

        private async Awaitable Transition(bool show, CancellationToken cancellationToken)
        {
            EnsureInitialized();
            if (_profile == null)
            {
                MUPLogger.Warning($"[{name}] UIPanelTransition has no profile, transition applied instantly.", this);
                if (show) ShowImmediate(); else HideImmediate();
                return;
            }

            CancelTransition();
            _stateRequested = true;
            if (show) _onHideEnded = null;
            _isVisible = show;
            SetInteractive(show);
            Prepare(show);

            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _cts = cts;
            try
            {
                await UITween.Run(_total, _applyStep, EaseType.Linear, true, cts.Token);
            }
            catch (OperationCanceledException)
            {
                // Superseded by another Show/Hide: that one owns the panel now.
                if (cancellationToken.IsCancellationRequested) throw;
                // The cancellation resumes this code inside the new call: let it finish before the old caller goes on.
                await Awaitable.NextFrameAsync();
                return;
            }
            finally
            {
                if (_cts == cts)
                {
                    _cts = null;
                }
                cts.Dispose();
            }

            ApplyEnd(show);
            if (!show) NotifyHideEnded();
            if (show)
            {
                _onShown.Invoke();
                Shown?.Invoke();
            }
            else
            {
                _onHidden.Invoke();
                Hidden?.Invoke();
            }
        }

        private void Prepare(bool show)
        {
            UIPanelTransitionProfileSO p = _profile;
            _showing = show;

            if (_atRest) _restPosition = _writtenPosition = _target.anchoredPosition;
            _atRest = false;

            // Starting from fully hidden: snap to the show style's start pose (alpha 0, invisible).
            bool fromHidden = show && _group.alpha <= 0f;
            if (fromHidden)
            {
                GetHiddenPose(p.ShowStyle, out _scale, out _offset, out _rotation);
                ApplyPose();
            }

            _fromAlpha = _group.alpha;
            _fromScale = _scale;
            _fromOffset = _offset;
            _fromRotation = _rotation;
            _fromBackdrop = _backdropValue;
            _toBackdrop = show ? p.BackdropAlpha : 0f;

            if (show)
            {
                _toAlpha = 1f;
                _toScale = Vector3.one;
                _toOffset = Vector2.zero;
                _toRotation = 0f;
                _duration = p.ShowDuration;
                _ease = p.ShowEase;
                _fadeFraction = p.ShowFadeFraction;
                _usePeak = p.OvershootScale > 1f && UsesScale(p.ShowStyle);
                _peakScale = PeakScale(p.ShowStyle, p.OvershootScale);
            }
            else
            {
                _toAlpha = 0f;
                GetHiddenPose(p.HideStyle, out _toScale, out _toOffset, out _toRotation);
                _duration = p.HideDuration;
                _ease = p.HideEase;
                _fadeFraction = p.HideFadeFraction;
                _usePeak = false;
            }

            if (fromHidden && p.CascadeChildren) CollectChildren();
            _cascade = show && p.CascadeChildren && _children.Length > 0;
            float cascadeEnd = 0f;
            if (_cascade)
            {
                Array.Copy(_childValues, _childFrom, _children.Length);
                ApplyChildren();
                cascadeEnd = p.ChildrenDelay + p.ChildrenStagger * (_children.Length - 1) + p.ChildDuration;
            }

            _total = Mathf.Max(_duration, Mathf.Max(_backdrop != null ? p.BackdropDuration : 0f, cascadeEnd));
        }

        private void ApplyStep(float t)
        {
            UIPanelTransitionProfileSO p = _profile;
            float elapsed = t * _total;
            float progress = _duration > 0f ? Mathf.Clamp01(elapsed / _duration) : 1f;
            float k = UITween.Evaluate(_ease, progress);

            if (_usePeak)
            {
                float peakAt = p.OvershootAt;
                _scale = progress < peakAt
                    ? Vector3.LerpUnclamped(_fromScale, _peakScale, UITween.Evaluate(EaseType.OutCubic, progress / peakAt))
                    : Vector3.LerpUnclamped(_peakScale, _toScale, UITween.Evaluate(EaseType.InOutQuad, (progress - peakAt) / (1f - peakAt)));
            }
            else
            {
                _scale = Vector3.LerpUnclamped(_fromScale, _toScale, k);
            }
            _offset = Vector2.LerpUnclamped(_fromOffset, _toOffset, k);
            _rotation = Mathf.LerpUnclamped(_fromRotation, _toRotation, k);
            ApplyPose();

            // Show fades in at the start, hide fades out at the end of the motion.
            float fade = _showing
                ? Mathf.Clamp01(progress / _fadeFraction)
                : Mathf.Clamp01((progress - (1f - _fadeFraction)) / _fadeFraction);
            _group.alpha = Mathf.Lerp(_fromAlpha, _toAlpha, UITween.Evaluate(EaseType.OutQuad, fade));

            if (_backdrop != null)
            {
                float b = p.BackdropDuration > 0f ? Mathf.Clamp01(elapsed / p.BackdropDuration) : 1f;
                _backdropValue = Mathf.Lerp(_fromBackdrop, _toBackdrop, UITween.Evaluate(EaseType.OutQuad, b));
                _backdrop.canvasRenderer.SetAlpha(_backdropValue);
            }

            if (_cascade)
            {
                for (int i = 0; i < _children.Length; i++)
                {
                    float local = p.ChildDuration > 0f
                        ? Mathf.Clamp01((elapsed - p.ChildrenDelay - p.ChildrenStagger * i) / p.ChildDuration)
                        : (elapsed >= p.ChildrenDelay + p.ChildrenStagger * i ? 1f : 0f);
                    _childValues[i] = Mathf.LerpUnclamped(_childFrom[i], 1f, UITween.Evaluate(p.ChildEase, local));
                }
                ApplyChildren();
            }
        }

        private void CancelTransition()
        {
            if (_cts != null)
            {
                _cts.Cancel();
                _cts = null;
            }
        }

        #endregion

        #region Poses

        private void GetHiddenPose(PanelMotionStyle style, out Vector3 scale, out Vector2 offset, out float rotation)
        {
            float s = _profile.StartScale;
            scale = Vector3.one;
            offset = Vector2.zero;
            rotation = 0f;
            switch (style)
            {
                case PanelMotionStyle.Scale: scale = new Vector3(s, s, 1f); break;
                case PanelMotionStyle.ScaleX: scale = new Vector3(s, 1f, 1f); break;
                case PanelMotionStyle.ScaleY: scale = new Vector3(1f, s, 1f); break;
                case PanelMotionStyle.Slide: offset = _profile.HiddenOffset; break;
                case PanelMotionStyle.Swing:
                    scale = new Vector3(s, s, 1f);
                    rotation = _profile.StartRotation;
                    break;
            }
        }

        private static bool UsesScale(PanelMotionStyle style) =>
            style == PanelMotionStyle.Scale || style == PanelMotionStyle.ScaleX ||
            style == PanelMotionStyle.ScaleY || style == PanelMotionStyle.Swing;

        private static Vector3 PeakScale(PanelMotionStyle style, float peak)
        {
            switch (style)
            {
                case PanelMotionStyle.ScaleX: return new Vector3(peak, 1f, 1f);
                case PanelMotionStyle.ScaleY: return new Vector3(1f, peak, 1f);
                default: return new Vector3(peak, peak, 1f);
            }
        }

        private void ApplyPose()
        {
            if (_target.anchoredPosition != _writtenPosition) _restPosition = _target.anchoredPosition;
            _target.anchoredPosition = _writtenPosition = _restPosition + _offset;
            _target.localScale = Vector3.Scale(_restScale, _scale);
            _target.localRotation = _restRotation * Quaternion.Euler(0f, 0f, _rotation);
        }

        // Read at each opening: rows are often added to the panel while it is hidden.
        private void CollectChildren()
        {
            RestoreChildren();
            var children = new List<RectTransform>(_target.childCount);
            foreach (Transform child in _target)
            {
                // At scale 0, it waits for an appearance of its own.
                if (child is RectTransform rect && rect.localScale != Vector3.zero) children.Add(rect);
            }

            _children = children.ToArray();
            _childRestScales = new Vector3[_children.Length];
            _childValues = new float[_children.Length];
            _childFrom = new float[_children.Length];
            for (int i = 0; i < _children.Length; i++)
            {
                _childRestScales[i] = _children[i].localScale;
            }
        }

        private void RestoreChildren()
        {
            if (!_childrenScaled) return;
            _childrenScaled = false;
            for (int i = 0; i < _children.Length; i++)
            {
                _childValues[i] = 1f;
                if (_children[i] != null) _children[i].localScale = _childRestScales[i];
            }
        }

        private void ApplyChildren()
        {
            _childrenScaled = true;
            float start = _profile != null ? _profile.ChildStartScale : 0f;
            for (int i = 0; i < _children.Length; i++)
            {
                if (_children[i] == null) continue;
                _children[i].localScale = _childRestScales[i] * Mathf.LerpUnclamped(start, 1f, _childValues[i]);
            }
        }

        // Content and children at rest; alpha and backdrop at the end value of a show or a hide.
        private void ApplyEnd(bool shown)
        {
            if (!_initialized) return;
            _scale = Vector3.one;
            _offset = Vector2.zero;
            _rotation = 0f;
            if (!_atRest)
            {
                _atRest = true;
                ApplyPose();
                RestoreChildren();
            }
            _group.alpha = shown ? 1f : 0f;
            _backdropValue = shown && _profile != null ? _profile.BackdropAlpha : 0f;
            if (_backdrop != null)
            {
                _backdrop.canvasRenderer.SetAlpha(_backdropValue);
            }
        }

        private void SetInteractive(bool interactive)
        {
            _group.interactable = interactive;
            _group.blocksRaycasts = interactive;
            if (_backdrop != null)
            {
                _backdrop.raycastTarget = interactive;
            }
        }

        #endregion

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _group = GetComponent<CanvasGroup>();
            _target = _content != null ? _content : (RectTransform)transform;
            _restScale = _target.localScale;
            _restRotation = _target.localRotation;
            _applyStep = ApplyStep;

            if (_content == null && TryGetComponent(out Canvas canvas) && canvas.isRootCanvas)
            {
                MUPLogger.Warning($"[{name}] UIPanelTransition: no Content on a root canvas, only the fade will show.", this);
            }
        }
    }
}
