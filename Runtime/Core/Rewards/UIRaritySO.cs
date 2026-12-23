using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Look of one rarity level (common, rare, epic, legendary...). One asset per level, shared by every
    /// <see cref="UIRarityFrame"/>. Raise the line, the reach and the sparks with the level, not only the color:
    /// two levels must stay distinct on a small card and for color-blind players.
    /// </summary>
    [CreateAssetMenu(fileName = "Rarity_", menuName = "MyUnityPackage/Visual Effects/UI Rarity")]
    public class UIRaritySO : ScriptableObject
    {
        [Tooltip("Color of the glow, the sparks and the tinted graphics.")]
        [SerializeField] private Color _color = Color.white;
        [Tooltip("Strength of the light. Above 1, the line turns white.")]
        [SerializeField, Min(0f)] private float _intensity = 1f;
        [Tooltip("Width of the glowing line, in pixels.")]
        [SerializeField, Min(0f)] private float _thickness = 4f;
        [Tooltip("Reach of the glow around the card, in pixels.")]
        [SerializeField, Min(0f)] private float _softness = 20f;
        [Tooltip("How much the light flickers and frays. 0 = steady (common), 1 = flames (legendary).")]
        [SerializeField, Range(0f, 1f)] private float _turbulence = 0.2f;
        [Tooltip("Looping particle profile around the card. Empty = none.")]
        [SerializeField] private UIParticleBurstProfileSO _sparks;

        /// <summary>Color of the glow, the sparks and the tinted graphics.</summary>
        public Color Color => _color;
        /// <summary>Strength of the light.</summary>
        public float Intensity => _intensity;
        /// <summary>Width of the glowing line, in pixels.</summary>
        public float Thickness => _thickness;
        /// <summary>Reach of the glow around the card, in pixels.</summary>
        public float Softness => _softness;
        /// <summary>How much the light flickers and frays, 0 to 1.</summary>
        public float Turbulence => _turbulence;
        /// <summary>Looping particle profile around the card, or null.</summary>
        public UIParticleBurstProfileSO Sparks => _sparks;
    }
}
