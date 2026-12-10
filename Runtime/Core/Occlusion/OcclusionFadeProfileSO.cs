using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Shared settings of <see cref="OcclusionFader"/>: how transparent and tinted an occluder gets and how fast,
    /// when an <see cref="OcclusionRevealTarget"/> walks behind it.
    /// </summary>
    [CreateAssetMenu(fileName = "OcclusionFadeProfile", menuName = "MyUnityPackage/Visual Effects/Occlusion Fade Profile")]
    public class OcclusionFadeProfileSO : ScriptableObject
    {
        [Tooltip("Alpha multiplier of the occluder while the target is behind it (0 = invisible, 1 = opaque).")]
        [Range(0f, 1f)]
        [SerializeField] private float _fadedAlpha = 0.4f;
        [Tooltip("Color multiplied into the occluder while the target is behind it (white = unchanged, light grey = slightly darker).")]
        [ColorUsage(false)]
        [SerializeField] private Color _fadedTint = Color.white;
        [Tooltip("Seconds to fade out when the target goes behind the occluder (0 = instant).")]
        [Min(0f)]
        [SerializeField] private float _fadeInDuration = 0.25f;
        [Tooltip("Seconds to become opaque again when the target leaves (0 = instant).")]
        [Min(0f)]
        [SerializeField] private float _fadeOutDuration = 0.35f;
        [Tooltip("Use unscaled time (the fade keeps running while the game is paused).")]
        [SerializeField] private bool _useUnscaledTime;

        public float FadedAlpha => _fadedAlpha;
        public Color FadedTint => _fadedTint;
        public float FadeInDuration => _fadeInDuration;
        public float FadeOutDuration => _fadeOutDuration;
        public bool UseUnscaledTime => _useUnscaledTime;
    }
}
