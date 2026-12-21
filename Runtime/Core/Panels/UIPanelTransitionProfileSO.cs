using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>Motion of the panel content while it appears or disappears (the CanvasGroup always fades).</summary>
    public enum PanelMotionStyle
    {
        /// <summary>Fade only: the content does not move.</summary>
        Fade,
        /// <summary>Uniform scale from the start scale (below 1 = grows, above 1 = zooms down).</summary>
        Scale,
        /// <summary>Scale on X only, like a card turning to face the player.</summary>
        ScaleX,
        /// <summary>Scale on Y only, like a sheet unfolding.</summary>
        ScaleY,
        /// <summary>Slides in from the offset direction and distance.</summary>
        Slide,
        /// <summary>Rotates from the start rotation while scaling from the start scale.</summary>
        Swing
    }

    /// <summary>Side the content comes from (and leaves to) with the Slide style.</summary>
    public enum PanelOffsetDirection
    {
        FromBelow,
        FromAbove,
        FromLeft,
        FromRight
    }

    /// <summary>
    /// Look and timing of a <see cref="UIPanelTransition"/>: show and hide motions, eases, overshoot,
    /// optional cascade of the content's children and backdrop dim. One asset per variant.
    /// </summary>
    [CreateAssetMenu(fileName = "PanelTransitionProfile", menuName = "MyUnityPackage/Visual Effects/Panel Transition Profile")]
    public class UIPanelTransitionProfileSO : ScriptableObject
    {
        [Header("Show")]
        [Tooltip("Motion of the content while the panel appears.")]
        [SerializeField] private PanelMotionStyle _showStyle = PanelMotionStyle.Scale;
        [Tooltip("Seconds of the show motion (unscaled time).")]
        [SerializeField, Min(0f)] private float _showDuration = 0.35f;
        [Tooltip("Ease of the show motion. OutBack/OutElastic/OutBounce overshoot on their own.")]
        [SerializeField] private EaseType _showEase = EaseType.OutCubic;
        [Tooltip("Fraction (0-1) of the show duration used by the fade-in, from the start.")]
        [SerializeField, Range(0.01f, 1f)] private float _showFadeFraction = 0.5f;
        [Tooltip("Peak scale reached before settling to 1 (1.08 = 8% bump). 1 = no peak. Used by Scale, ScaleX, ScaleY and Swing on show.")]
        [SerializeField, Min(1f)] private float _overshootScale = 1f;
        [Tooltip("Normalized time (0-1) of the show at which the peak scale is reached.")]
        [SerializeField, Range(0.05f, 0.95f)] private float _overshootAt = 0.6f;

        [Header("Hide")]
        [Tooltip("Motion of the content while the panel disappears. It ends on the same pose parameters as the show starts from.")]
        [SerializeField] private PanelMotionStyle _hideStyle = PanelMotionStyle.Scale;
        [Tooltip("Seconds of the hide motion (unscaled time). Around 70% of the show feels snappy.")]
        [SerializeField, Min(0f)] private float _hideDuration = 0.25f;
        [Tooltip("Ease of the hide motion. In eases (InCubic, InBack) accelerate away.")]
        [SerializeField] private EaseType _hideEase = EaseType.InCubic;
        [Tooltip("Fraction (0-1) of the hide duration used by the fade-out, at the end.")]
        [SerializeField, Range(0.01f, 1f)] private float _hideFadeFraction = 0.6f;

        [Header("Pose (hidden end)")]
        [Tooltip("Scale of the content when hidden: Scale/Swing uniform, ScaleX on X, ScaleY on Y (0 = from nothing, 1.3 = zoom down).")]
        [SerializeField, Min(0f)] private float _startScale = 0.8f;
        [Tooltip("Slide only: side the content comes from and leaves to.")]
        [SerializeField] private PanelOffsetDirection _offsetDirection = PanelOffsetDirection.FromBelow;
        [Tooltip("Slide only: distance in canvas pixels between the hidden and the rest position.")]
        [SerializeField, Min(0f)] private float _offsetDistance = 300f;
        [Tooltip("Swing only: rotation in degrees around Z when hidden (-8 = tilted clockwise).")]
        [SerializeField] private float _startRotation = -8f;

        [Header("Children cascade (show only)")]
        [Tooltip("Pops the direct children of the content one after another on show (buttons, icons...).")]
        [SerializeField] private bool _cascadeChildren;
        [Tooltip("Seconds after the show starts before the first child pops.")]
        [SerializeField, Min(0f)] private float _childrenDelay = 0.15f;
        [Tooltip("Seconds between two children starting their pop.")]
        [SerializeField, Min(0f)] private float _childrenStagger = 0.06f;
        [Tooltip("Seconds of one child pop.")]
        [SerializeField, Min(0f)] private float _childDuration = 0.3f;
        [Tooltip("Scale a child pops from (0 = from nothing).")]
        [SerializeField, Min(0f)] private float _childStartScale;
        [Tooltip("Ease of one child pop. OutBack gives a small bounce.")]
        [SerializeField] private EaseType _childEase = EaseType.OutBack;

        [Header("Backdrop")]
        [Tooltip("Opacity (0-1) of the backdrop image when the panel is shown, multiplied by its authored colour. 0 = no dim.")]
        [SerializeField, Range(0f, 1f)] private float _backdropAlpha = 0.5f;
        [Tooltip("Seconds of the backdrop fade, in and out (independent of the panel motion).")]
        [SerializeField, Min(0f)] private float _backdropDuration = 0.25f;

        /// <summary>Show motion.</summary>
        public PanelMotionStyle ShowStyle => _showStyle;
        /// <summary>Show duration in seconds.</summary>
        public float ShowDuration => _showDuration;
        /// <summary>Show ease.</summary>
        public EaseType ShowEase => _showEase;
        /// <summary>Fraction of the show used by the fade-in.</summary>
        public float ShowFadeFraction => _showFadeFraction;
        /// <summary>Peak scale on show (1 = none).</summary>
        public float OvershootScale => _overshootScale;
        /// <summary>Normalized time of the peak.</summary>
        public float OvershootAt => _overshootAt;
        /// <summary>Hide motion.</summary>
        public PanelMotionStyle HideStyle => _hideStyle;
        /// <summary>Hide duration in seconds.</summary>
        public float HideDuration => _hideDuration;
        /// <summary>Hide ease.</summary>
        public EaseType HideEase => _hideEase;
        /// <summary>Fraction of the hide used by the fade-out.</summary>
        public float HideFadeFraction => _hideFadeFraction;
        /// <summary>Hidden scale.</summary>
        public float StartScale => _startScale;
        /// <summary>Slide side.</summary>
        public PanelOffsetDirection OffsetDirection => _offsetDirection;
        /// <summary>Slide distance in canvas pixels.</summary>
        public float OffsetDistance => _offsetDistance;
        /// <summary>Hidden rotation in degrees (Swing).</summary>
        public float StartRotation => _startRotation;
        /// <summary>Whether the content's children cascade on show.</summary>
        public bool CascadeChildren => _cascadeChildren;
        /// <summary>Delay before the first child pops.</summary>
        public float ChildrenDelay => _childrenDelay;
        /// <summary>Seconds between two children.</summary>
        public float ChildrenStagger => _childrenStagger;
        /// <summary>Seconds of one child pop.</summary>
        public float ChildDuration => _childDuration;
        /// <summary>Scale a child pops from.</summary>
        public float ChildStartScale => _childStartScale;
        /// <summary>Ease of one child pop.</summary>
        public EaseType ChildEase => _childEase;
        /// <summary>Backdrop opacity when shown.</summary>
        public float BackdropAlpha => _backdropAlpha;
        /// <summary>Backdrop fade duration.</summary>
        public float BackdropDuration => _backdropDuration;

        /// <summary>Slide offset in canvas pixels of the hidden pose.</summary>
        public Vector2 HiddenOffset
        {
            get
            {
                switch (_offsetDirection)
                {
                    case PanelOffsetDirection.FromAbove: return Vector2.up * _offsetDistance;
                    case PanelOffsetDirection.FromLeft: return Vector2.left * _offsetDistance;
                    case PanelOffsetDirection.FromRight: return Vector2.right * _offsetDistance;
                    default: return Vector2.down * _offsetDistance;
                }
            }
        }
    }
}
