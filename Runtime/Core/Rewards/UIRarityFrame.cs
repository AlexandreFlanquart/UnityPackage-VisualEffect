using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Applies a <see cref="UIRaritySO"/> to a card: glow behind it, sparks in front, border and label in its color.
    /// Assign the rarity in the Inspector, or call <see cref="SetRarity"/> when the card receives its item.
    /// </summary>
    [AddComponentMenu("MyUnityPackage/Visual Effects/UI Rarity Frame")]
    public class UIRarityFrame : MonoBehaviour
    {
        [Tooltip("Rarity shown. Can be changed at runtime with SetRarity.")]
        [SerializeField] private UIRaritySO _rarity;
        [Tooltip("Glow with the Frame shape, placed behind the card.")]
        [SerializeField] private UIGlow _glow;
        [Tooltip("Particle layer placed in front of the card, with Play On Enable checked. Its rect gives the edges the sparks leave from. Optional.")]
        [SerializeField] private UIParticleBurst _particles;
        [Tooltip("Graphics that take the color of the rarity: border, label... Their alpha is kept.")]
        [SerializeField] private Graphic[] _tintedGraphics = new Graphic[0];

        /// <summary>Rarity shown.</summary>
        public UIRaritySO Rarity => _rarity;

        private void Awake() => Apply();

        /// <summary>Shows another rarity. Sparks already in the air finish their life.</summary>
        public void SetRarity(UIRaritySO rarity)
        {
            if (rarity == _rarity) return;
            _rarity = rarity;
            Apply();
            if (_particles == null) return;
            _particles.StopLoops();
            if (_rarity != null && _rarity.Sparks != null) _ = _particles.Play(_rarity.Sparks);
        }

        private void Apply()
        {
            if (_rarity == null) return;
            if (_glow != null)
            {
                _glow.color = _rarity.Color;
                _glow.Intensity = _rarity.Intensity;
                _glow.Thickness = _rarity.Thickness;
                _glow.Softness = _rarity.Softness;
                _glow.Turbulence = _rarity.Turbulence;
            }

            foreach (Graphic graphic in _tintedGraphics)
            {
                if (graphic == null) continue;
                Color color = _rarity.Color;
                color.a = graphic.color.a;
                graphic.color = color;
            }

            if (_particles == null) return;
            _particles.Profile = _rarity.Sparks;
            _particles.Tint = _rarity.Color;
        }

#if UNITY_EDITOR
        // Shows the chosen rarity in the Scene view without entering Play mode.
        private void OnValidate()
        {
            if (!Application.isPlaying) Apply();
        }
#endif
    }
}
