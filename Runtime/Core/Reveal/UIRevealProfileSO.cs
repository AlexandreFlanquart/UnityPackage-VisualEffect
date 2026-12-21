using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>How each earned icon enters its slot.</summary>
    public enum RevealEntryStyle
    {
        /// <summary>Grows from nothing past its size while unwinding a spin, then settles.</summary>
        PopSpin,
        /// <summary>Falls from above and bounces, squashing on each landing.</summary>
        DropBounce,
        /// <summary>Starts huge and slams down onto the slot, squashing and shaking on impact.</summary>
        Stamp,
        /// <summary>The empty slot flips on Y and comes back as the earned icon, with a small toss.</summary>
        CoinFlip,
        /// <summary>Swoops in from the side along an arc, then pops into place.</summary>
        SwoopArc
    }

    /// <summary>Looping motion an icon keeps once it has been revealed.</summary>
    public enum RevealIdleStyle
    {
        /// <summary>No idle motion: the icon stays still.</summary>
        None,
        /// <summary>Slow continuous rotation in the screen plane (Z).</summary>
        SpinLoop,
        /// <summary>Continuous rotation on itself around Y, like a turning coin.</summary>
        CoinSpin,
        /// <summary>Gentle scale pulse.</summary>
        Breathe,
        /// <summary>Rocks left and right around Z.</summary>
        Wobble,
        /// <summary>Bobs up and down.</summary>
        Float
    }

    /// <summary>
    /// Look and timing of a <see cref="UIRevealSequence"/>: empty slots appearing, the entry of each
    /// earned icon, the impact feedback (sparkles, sound, shake) and the idle loop afterwards.
    /// One asset per variant, so styles can be compared by swapping the profile.
    /// </summary>
    [CreateAssetMenu(fileName = "RevealProfile", menuName = "MyUnityPackage/Visual Effects/Reveal Profile")]
    public class UIRevealProfileSO : ScriptableObject
    {
        [Header("Empty slots")]
        [Tooltip("Seconds for each empty slot to fade and grow in before the reveal. 0 = slots are shown at once.")]
        [SerializeField, Min(0f)] private float _slotsAppearDuration = 0.25f;
        [Tooltip("Seconds between two empty slots starting to appear.")]
        [SerializeField, Min(0f)] private float _slotsAppearStagger = 0.08f;
        [Tooltip("Scale an empty slot starts from when it appears (1 = no growth, only a fade).")]
        [SerializeField, Min(0f)] private float _slotsStartScale = 0.6f;

        [Header("Entry")]
        [Tooltip("How each earned icon enters its slot.")]
        [SerializeField] private RevealEntryStyle _entryStyle = RevealEntryStyle.PopSpin;
        [Tooltip("Seconds between the empty slots being shown and the first icon starting.")]
        [SerializeField, Min(0f)] private float _startDelay = 0.2f;
        [Tooltip("Seconds of one icon entry, from start to fully settled.")]
        [SerializeField, Min(0f)] private float _entryDuration = 0.4f;
        [Tooltip("Seconds between two icons starting their entry (can be shorter than the entry: they overlap).")]
        [SerializeField, Min(0f)] private float _stagger = 0.3f;
        [Tooltip("Main ease of the entry motion (position and rotation). DropBounce expects OutBounce, Stamp an In ease, CoinFlip OutBack.")]
        [SerializeField] private EaseType _entryEase = EaseType.OutCubic;
        [Tooltip("Normalized time (0-1) of the impact: sparkles, sound and shake fire there, and the scale peaks there.")]
        [SerializeField, Range(0f, 1f)] private float _impactAt = 0.6f;
        [Tooltip("Normalized time (0-1) at which the empty slot graphic is hidden under the icon (CoinFlip: the flip midpoint).")]
        [SerializeField, Range(0f, 1f)] private float _hideSlotAt = 0.6f;
        [Tooltip("Scale the icon starts from (0 = grows from nothing, 3 = Stamp-like slam).")]
        [SerializeField, Min(0f)] private float _startScale;
        [Tooltip("Peak scale reached around the impact before settling to 1 (1.3 = 30% overshoot). For Stamp it is the landing squash (1.2 = 20% wider and flatter).")]
        [SerializeField, Min(1f)] private float _overshootScale = 1.3f;
        [Tooltip("Rotation in degrees the icon starts from: around Z for every style, around Y for CoinFlip (-90 = edge-on, -450 = one extra turn).")]
        [SerializeField] private float _startRotation = -180f;
        [Tooltip("Offset in canvas pixels the icon starts from, relative to its slot (e.g. (0, 300) = from above).")]
        [SerializeField] private Vector2 _startOffset;
        [Tooltip("Height in canvas pixels of the arc (SwoopArc) or of the toss (CoinFlip).")]
        [SerializeField] private float _arcHeight;
        [Tooltip("DropBounce only: how much the icon squashes when it lands (0.25 = 25% wider and flatter).")]
        [SerializeField, Range(0f, 0.6f)] private float _squash = 0.2f;

        [Header("Impact")]
        [Tooltip("Shake strength in canvas pixels applied to the shake target at impact. 0 = no shake.")]
        [SerializeField, Min(0f)] private float _shakeAmount;
        [Tooltip("Seconds the impact shake lasts (it fades out).")]
        [SerializeField, Min(0f)] private float _shakeDuration = 0.15f;
        [Tooltip("Multiplier on overshoot, sparkles and shake for the last icon when every slot is earned (perfect score). 1 = no emphasis.")]
        [SerializeField, Min(1f)] private float _perfectEmphasis = 1.5f;

        [Header("Sparkles (pooled UI Images, no ParticleSystem)")]
        [Tooltip("Sprite of one sparkle. Leave empty to disable sparkles.")]
        [SerializeField] private Sprite _sparkleSprite;
        [Tooltip("Number of sparkles in one burst.")]
        [SerializeField, Min(0)] private int _sparkleCount = 8;
        [Tooltip("Distance in canvas pixels the sparkles travel from the icon centre.")]
        [SerializeField, Min(0f)] private float _sparkleRadius = 120f;
        [Tooltip("Size in canvas pixels of one sparkle at its biggest.")]
        [SerializeField, Min(0f)] private float _sparkleSize = 32f;
        [Tooltip("Seconds a sparkle lives.")]
        [SerializeField, Min(0.01f)] private float _sparkleLifetime = 0.5f;
        [Tooltip("Tint of the sparkles. Prefer warm, soft colours over pure white for young children.")]
        [SerializeField] private Color _sparkleColor = new Color(1f, 0.9f, 0.45f, 1f);
        [Tooltip("Degrees per second each sparkle spins (random sign).")]
        [SerializeField] private float _sparkleSpin = 180f;

        [Header("Sound")]
        [Tooltip("Sound played at each impact. Optional.")]
        [SerializeField] private SoundSO _revealSound;
        [Tooltip("Pitch of the first icon's sound (only when 'Ascending Pitch' is ticked on the sequence; otherwise SFXManager uses the SoundSO pitch).")]
        [SerializeField, Range(0.5f, 2f)] private float _basePitch = 1f;
        [Tooltip("Pitch added for each following icon, for an ascending 'do-re-mi' feel ('Ascending Pitch' only).")]
        [SerializeField, Range(0f, 0.5f)] private float _pitchStep = 0.12f;

        [Header("Idle (after the reveal)")]
        [Tooltip("Looping motion each icon keeps once revealed.")]
        [SerializeField] private RevealIdleStyle _idleStyle = RevealIdleStyle.Breathe;
        [Tooltip("SpinLoop/CoinSpin: degrees per second. Breathe/Wobble/Float: cycles per second.")]
        [SerializeField] private float _idleSpeed = 0.6f;
        [Tooltip("Breathe: scale fraction (0.06 = +/-6%). Wobble: degrees. Float: canvas pixels. Unused by spins.")]
        [SerializeField, Min(0f)] private float _idleAmplitude = 0.06f;
        [Tooltip("Phase shift in cycles (0-1) between two neighbouring icons, so they do not move in sync.")]
        [SerializeField, Range(0f, 1f)] private float _idlePhaseStep = 0.15f;
        [Tooltip("Seconds for the idle motion to ramp in after an icon has settled (avoids a jump).")]
        [SerializeField, Min(0f)] private float _idleBlendIn = 0.3f;

        [Header("Impatience")]
        [Tooltip("Time multiplier applied to the remaining entries and waits when SpeedUp is called (a tap).")]
        [SerializeField, Min(1f)] private float _speedUpFactor = 3f;

        /// <summary>Seconds for each empty slot to appear.</summary>
        public float SlotsAppearDuration => _slotsAppearDuration;
        /// <summary>Seconds between two empty slots starting to appear.</summary>
        public float SlotsAppearStagger => _slotsAppearStagger;
        /// <summary>Scale an empty slot starts from when it appears.</summary>
        public float SlotsStartScale => _slotsStartScale;
        /// <summary>How each earned icon enters its slot.</summary>
        public RevealEntryStyle EntryStyle => _entryStyle;
        /// <summary>Seconds before the first icon starts.</summary>
        public float StartDelay => _startDelay;
        /// <summary>Seconds of one icon entry.</summary>
        public float EntryDuration => _entryDuration;
        /// <summary>Seconds between two icons starting their entry.</summary>
        public float Stagger => _stagger;
        /// <summary>Main ease of the entry motion.</summary>
        public EaseType EntryEase => _entryEase;
        /// <summary>Normalized time of the impact.</summary>
        public float ImpactAt => _impactAt;
        /// <summary>Normalized time at which the empty slot graphic is hidden.</summary>
        public float HideSlotAt => _hideSlotAt;
        /// <summary>Scale the icon starts from.</summary>
        public float StartScale => _startScale;
        /// <summary>Peak scale around the impact (or squash amount for Stamp).</summary>
        public float OvershootScale => _overshootScale;
        /// <summary>Start rotation in degrees (Y for CoinFlip, Z otherwise).</summary>
        public float StartRotation => _startRotation;
        /// <summary>Start offset in canvas pixels relative to the slot.</summary>
        public Vector2 StartOffset => _startOffset;
        /// <summary>Arc (SwoopArc) or toss (CoinFlip) height in canvas pixels.</summary>
        public float ArcHeight => _arcHeight;
        /// <summary>Landing squash for DropBounce.</summary>
        public float Squash => _squash;
        /// <summary>Impact shake strength in canvas pixels.</summary>
        public float ShakeAmount => _shakeAmount;
        /// <summary>Impact shake duration in seconds.</summary>
        public float ShakeDuration => _shakeDuration;
        /// <summary>Emphasis multiplier for the last icon of a perfect score.</summary>
        public float PerfectEmphasis => _perfectEmphasis;
        /// <summary>Sprite of one sparkle (null = no sparkles).</summary>
        public Sprite SparkleSprite => _sparkleSprite;
        /// <summary>Sparkles per burst.</summary>
        public int SparkleCount => _sparkleCount;
        /// <summary>Sparkle travel distance in canvas pixels.</summary>
        public float SparkleRadius => _sparkleRadius;
        /// <summary>Sparkle size in canvas pixels.</summary>
        public float SparkleSize => _sparkleSize;
        /// <summary>Sparkle lifetime in seconds.</summary>
        public float SparkleLifetime => _sparkleLifetime;
        /// <summary>Sparkle tint.</summary>
        public Color SparkleColor => _sparkleColor;
        /// <summary>Sparkle spin in degrees per second.</summary>
        public float SparkleSpin => _sparkleSpin;
        /// <summary>Sound played at each impact (optional).</summary>
        public SoundSO RevealSound => _revealSound;
        /// <summary>Pitch of the first icon's sound.</summary>
        public float BasePitch => _basePitch;
        /// <summary>Pitch added per following icon.</summary>
        public float PitchStep => _pitchStep;
        /// <summary>Idle motion after the reveal.</summary>
        public RevealIdleStyle IdleStyle => _idleStyle;
        /// <summary>Idle speed (degrees per second for spins, cycles per second otherwise).</summary>
        public float IdleSpeed => _idleSpeed;
        /// <summary>Idle amplitude (scale fraction, degrees or pixels depending on the style).</summary>
        public float IdleAmplitude => _idleAmplitude;
        /// <summary>Idle phase shift in cycles between neighbouring icons.</summary>
        public float IdlePhaseStep => _idlePhaseStep;
        /// <summary>Seconds for the idle motion to ramp in.</summary>
        public float IdleBlendIn => _idleBlendIn;
        /// <summary>Time multiplier applied by SpeedUp.</summary>
        public float SpeedUpFactor => _speedUpFactor;
    }
}
