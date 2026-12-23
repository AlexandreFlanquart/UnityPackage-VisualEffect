using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>What appears in one go in a <see cref="UITextReveal"/>.</summary>
    public enum UITextRevealUnit
    {
        /// <summary>One letter after the other.</summary>
        Character,
        /// <summary>One word after the other.</summary>
        Word
    }

    /// <summary>
    /// Style of a text appearance played by <see cref="UITextReveal"/>: typewriter, fade, rise, pop, wave... One asset per
    /// style. Lengths are in font sizes (1 = the height of the text), so a style works on a title and on a small label.
    /// </summary>
    [CreateAssetMenu(fileName = "Text_", menuName = "MyUnityPackage/Visual Effects/UI Text Reveal Profile")]
    public class UITextRevealProfileSO : ScriptableObject
    {
        [Header("Rhythm")]
        [Tooltip("What appears in one go: a letter or a word.")]
        [SerializeField] private UITextRevealUnit _unit = UITextRevealUnit.Character;
        [Tooltip("Seconds between two letters, or two words.")]
        [SerializeField, Min(0f)] private float _interval = 0.03f;
        [Tooltip("Seconds added after a punctuation mark. 0 = steady rhythm.")]
        [SerializeField, Min(0f)] private float _punctuationPause;

        [Header("Appearance of one letter or word")]
        [Tooltip("Seconds each one takes to appear. 0 = at once (typewriter).")]
        [SerializeField, Min(0f)] private float _duration = 0.3f;
        [Tooltip("Ease of the offset, scale and rotation. OutBack gives a small overshoot.")]
        [SerializeField] private EaseType _ease = EaseType.OutCubic;
        [Tooltip("Share of the duration spent fading in. 0 = no fade, 1 = fades during the whole appearance.")]
        [SerializeField, Range(0f, 1f)] private float _fade = 0.6f;
        [Tooltip("Where it comes from, in font sizes. (0, -0.5) = rises from half a line below.")]
        [SerializeField] private Vector2 _offset;
        [Tooltip("Height of a hop during the appearance, in font sizes. Gives a wave running along the text.")]
        [SerializeField] private float _hop;
        [Tooltip("Scale at the start. 1 = no scaling, 0 = grows from nothing.")]
        [SerializeField, Min(0f)] private float _startScale = 1f;
        [Tooltip("Degrees of rotation at the start.")]
        [SerializeField] private float _startRotation;

        /// <summary>What appears in one go.</summary>
        public UITextRevealUnit Unit => _unit;
        /// <summary>Seconds between two letters, or two words.</summary>
        public float Interval => _interval;
        /// <summary>Seconds added after a punctuation mark.</summary>
        public float PunctuationPause => _punctuationPause;
        /// <summary>Seconds each letter or word takes to appear.</summary>
        public float Duration => _duration;
        /// <summary>Ease of the offset, scale and rotation.</summary>
        public EaseType Ease => _ease;
        /// <summary>Share of the duration spent fading in, 0 to 1.</summary>
        public float Fade => _fade;
        /// <summary>Start offset, in font sizes.</summary>
        public Vector2 Offset => _offset;
        /// <summary>Height of the hop, in font sizes.</summary>
        public float Hop => _hop;
        /// <summary>Scale at the start.</summary>
        public float StartScale => _startScale;
        /// <summary>Degrees of rotation at the start.</summary>
        public float StartRotation => _startRotation;
    }
}
