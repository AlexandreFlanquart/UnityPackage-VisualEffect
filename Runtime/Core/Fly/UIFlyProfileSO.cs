using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Shape of the path an icon follows from its burst position to the HUD target.
    /// </summary>
    public enum UIFlyPathMode
    {
        /// <summary>Curved swoop (quadratic Bezier bent sideways).</summary>
        Arc,
        /// <summary>Straight line, meant to be paired with an accelerating ease.</summary>
        Magnet,
        /// <summary>Orbits around the straight line with a shrinking radius.</summary>
        Spiral,
        /// <summary>Floats upward while wobbling, then zips to the target.</summary>
        FloatWobble
    }

    /// <summary>
    /// Tuning of a "collect and fly to HUD" effect played by <see cref="UIFlyService"/>.
    /// Distances are in local units of the service layer (canvas reference resolution pixels).
    /// </summary>
    [CreateAssetMenu(fileName = "FlyProfile", menuName = "MyUnityPackage/Visual Effects/Fly Profile")]
    public class UIFlyProfileSO : ScriptableObject
    {
        private const float FullTurn = 2f * Mathf.PI;

        [Header("Icons")]
        [Tooltip("Maximum icons spawned for one Fly call; the requested count is clamped to it.")]
        [SerializeField, Min(1)] private int _maxIcons = 8;
        [Tooltip("Size of one icon, in layer units.")]
        [SerializeField] private Vector2 _iconSize = new Vector2(64f, 64f);
        [Tooltip("Run on unscaled time so the effect keeps playing while the game is paused.")]
        [SerializeField] private bool _unscaledTime = true;

        [Header("Burst (icons pop out around the origin)")]
        [Tooltip("Distance the icons are thrown from the origin. 0 = they pop in place.")]
        [SerializeField, Min(0f)] private float _burstRadius = 120f;
        [Tooltip("Random shortening of each icon's burst distance (0 = all equal, 0.5 = between 50% and 100%).")]
        [SerializeField, Range(0f, 1f)] private float _burstRadiusJitter = 0.4f;
        [Tooltip("Angle of the fan the icons spread over, in degrees (360 = full circle).")]
        [SerializeField, Range(0f, 360f)] private float _burstSpread = 360f;
        [Tooltip("Center direction of the fan, in degrees (90 = up).")]
        [SerializeField] private float _burstDirection = 90f;
        [Tooltip("Seconds of the burst.")]
        [SerializeField, Min(0f)] private float _burstDuration = 0.3f;
        [Tooltip("Ease of the burst movement.")]
        [SerializeField] private EaseType _burstEase = EaseType.OutCubic;
        [Tooltip("Ease of the pop-in scale (0 to peak scale) during the burst. OutBack gives a soft overshoot.")]
        [SerializeField] private EaseType _popEase = EaseType.OutBack;

        [Header("Hang")]
        [Tooltip("Seconds every icon rests after the burst before flying.")]
        [SerializeField, Min(0f)] private float _hangTime = 0.15f;
        [Tooltip("Extra delay between two icons leaving for the target (icon i waits i x stagger).")]
        [SerializeField, Min(0f)] private float _stagger = 0.06f;

        [Header("Path")]
        [Tooltip("Shape of the path to the target.")]
        [SerializeField] private UIFlyPathMode _pathMode = UIFlyPathMode.Arc;
        [Tooltip("Seconds an icon takes to reach the target.")]
        [SerializeField, Min(0.01f)] private float _pathDuration = 0.6f;
        [Tooltip("Ease of the travel (InCubic accelerates into the target like a magnet).")]
        [SerializeField] private EaseType _pathEase = EaseType.InOutQuad;
        [Tooltip("Arc: sideways bend of the curve, in layer units.")]
        [SerializeField] private float _arcHeight = 180f;
        [Tooltip("Arc: bend each icon randomly left or right instead of always the same side.")]
        [SerializeField] private bool _arcRandomSide = true;
        [Tooltip("Spiral: number of turns around the line.")]
        [SerializeField, Min(0f)] private float _spiralTurns = 1.5f;
        [Tooltip("Spiral: radius of the orbit at the start, shrinking to 0 at the target.")]
        [SerializeField, Min(0f)] private float _spiralRadius = 90f;
        [Tooltip("FloatWobble: share of the path time spent floating up before zipping (0..1).")]
        [SerializeField, Range(0f, 0.9f)] private float _floatPortion = 0.55f;
        [Tooltip("FloatWobble: height risen while floating, in layer units.")]
        [SerializeField] private float _floatRise = 90f;
        [Tooltip("FloatWobble: sideways wobble amplitude, in layer units.")]
        [SerializeField, Min(0f)] private float _wobbleAmplitude = 18f;
        [Tooltip("FloatWobble: wobble cycles during the float.")]
        [SerializeField, Min(0f)] private float _wobbleCycles = 1.5f;

        [Header("Scale and spin")]
        [Tooltip("Scale reached at the end of the burst (icons pop from 0 to this).")]
        [SerializeField, Min(0f)] private float _peakScale = 1f;
        [Tooltip("Scale when entering the target.")]
        [SerializeField, Min(0f)] private float _endScale = 0.6f;
        [Tooltip("Rotation speed in degrees per second. 0 = no spin.")]
        [SerializeField] private float _spinSpeed;
        [Tooltip("Spin each icon randomly clockwise or counter-clockwise.")]
        [SerializeField] private bool _spinRandomDirection = true;

        [Header("Ghost trail")]
        [Tooltip("Number of fading copies following each icon. 0 = no trail.")]
        [SerializeField, Range(0, 6)] private int _ghostCount;
        [Tooltip("Lag between two ghosts, in seconds of travel.")]
        [SerializeField, Min(0f)] private float _ghostSpacing = 0.04f;
        [Tooltip("Opacity of the first ghost; the next ones fade linearly.")]
        [SerializeField, Range(0f, 1f)] private float _ghostAlpha = 0.45f;
        [Tooltip("Scale of the last ghost relative to the icon (the first one is full size).")]
        [SerializeField, Range(0f, 1f)] private float _ghostTailScale = 0.6f;

        [Header("Arrival")]
        [Tooltip("Scale multiplier of the target punch when an icon arrives (1 = no punch).")]
        [SerializeField, Min(1f)] private float _punchScale = 1.15f;
        [Tooltip("Seconds of the target punch.")]
        [SerializeField, Min(0f)] private float _punchDuration = 0.18f;
        [Tooltip("Sound played through the Toolkit SFXManager (UI group) on each arrival. Its own pitch randomisation applies.")]
        [SerializeField] private SoundSO _arrivalSound;
        [Tooltip("Alternative raw clip played on the service AudioSource, with a rising pitch per icon. Used instead of the SoundSO when both the clip and the service AudioSource are set.")]
        [SerializeField] private AudioClip _arrivalClip;
        [Tooltip("Volume of the arrival clip.")]
        [SerializeField, Range(0f, 1f)] private float _arrivalClipVolume = 0.8f;
        [Tooltip("Pitch added per arrived icon to the arrival clip (rising 'ding ding ding').")]
        [SerializeField, Min(0f)] private float _pitchStep = 0.05f;
        [Tooltip("Highest pitch the arrival clip can reach.")]
        [SerializeField, Min(0.1f)] private float _maxPitch = 1.6f;

        public Vector2 IconSize => _iconSize;
        public bool UnscaledTime => _unscaledTime;
        public float BurstRadius => _burstRadius;
        public float BurstRadiusJitter => _burstRadiusJitter;
        public float BurstSpread => _burstSpread;
        public float BurstDirection => _burstDirection;
        public float BurstDuration => _burstDuration;
        public EaseType BurstEase => _burstEase;
        public EaseType PopEase => _popEase;
        public float HangTime => _hangTime;
        public float Stagger => _stagger;
        public UIFlyPathMode PathMode => _pathMode;
        public float PathDuration => _pathDuration;
        public float PeakScale => _peakScale;
        public float EndScale => _endScale;
        public float SpinSpeed => _spinSpeed;
        public bool SpinRandomDirection => _spinRandomDirection;
        public bool ArcRandomSide => _arcRandomSide;
        public int GhostCount => _ghostCount;
        public float GhostSpacing => _ghostSpacing;
        public float GhostAlpha => _ghostAlpha;
        public float GhostTailScale => _ghostTailScale;
        public float PunchScale => _punchScale;
        public float PunchDuration => _punchDuration;
        public SoundSO ArrivalSound => _arrivalSound;
        public AudioClip ArrivalClip => _arrivalClip;
        public float ArrivalClipVolume => _arrivalClipVolume;

        /// <summary>
        /// Number of icons actually spawned for a requested count (at least 1, at most the profile maximum).
        /// Use it to split a gain across the per-icon arrival callbacks.
        /// </summary>
        public int ClampCount(int requested) => Mathf.Clamp(requested, 1, _maxIcons);

        /// <summary>Pitch of the arrival clip for the n-th arrived icon (0-based).</summary>
        public float ArrivalPitch(int arrivalIndex) => Mathf.Min(1f + arrivalIndex * _pitchStep, _maxPitch);

        /// <summary>
        /// Position along the path at raw (non-eased) progress <paramref name="t"/> in 0..1.
        /// <paramref name="side"/> is +1/-1 (arc bend side), <paramref name="phase"/> a per-icon angle in radians.
        /// </summary>
        public Vector2 EvaluatePath(Vector2 start, Vector2 end, float t, float side, float phase)
        {
            switch (_pathMode)
            {
                case UIFlyPathMode.Magnet:
                    return Vector2.LerpUnclamped(start, end, UITween.Evaluate(_pathEase, t));

                case UIFlyPathMode.Spiral:
                {
                    float e = UITween.Evaluate(_pathEase, t);
                    float angle = phase + side * _spiralTurns * FullTurn * e;
                    float radius = _spiralRadius * (1f - e);
                    // Relative to the first angle, so the icon leaves from its place
                    var turn = new Vector2(Mathf.Cos(angle) - Mathf.Cos(phase), Mathf.Sin(angle) - Mathf.Sin(phase));
                    return Vector2.LerpUnclamped(start, end, e) + turn * radius;
                }

                case UIFlyPathMode.FloatWobble:
                {
                    Vector2 floatEnd = start + Vector2.up * _floatRise;
                    if (t < _floatPortion)
                    {
                        float u = t / _floatPortion;
                        return Vector2.LerpUnclamped(start, floatEnd, UITween.Evaluate(EaseType.OutQuad, u)) + Wobble(u, phase);
                    }

                    // The wobble ends where the zip starts so the hand-off has no jump
                    Vector2 zipStart = floatEnd + Wobble(1f, phase);
                    float zip = (t - _floatPortion) / (1f - _floatPortion);
                    return Vector2.LerpUnclamped(zipStart, end, UITween.Evaluate(_pathEase, zip));
                }

                default:
                {
                    float e = UITween.Evaluate(_pathEase, t);
                    Vector2 delta = end - start;
                    Vector2 normal = new Vector2(-delta.y, delta.x).normalized;
                    Vector2 control = (start + end) * 0.5f + normal * (_arcHeight * side);
                    float inv = 1f - e;
                    return inv * inv * start + 2f * inv * e * control + e * e * end;
                }
            }
        }

        // Sideways offset at progress u of the float phase, zero at the start whatever the phase
        private Vector2 Wobble(float u, float phase) =>
            Vector2.right * ((Mathf.Sin(phase + u * _wobbleCycles * FullTurn) - Mathf.Sin(phase)) * _wobbleAmplitude);

        /// <summary>Icon scale at raw path progress <paramref name="t"/>.</summary>
        public float EvaluatePathScale(float t) => Mathf.LerpUnclamped(_peakScale, _endScale, UITween.Evaluate(_pathEase, t));
    }
}
