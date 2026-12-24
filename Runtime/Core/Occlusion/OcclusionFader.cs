using System.Collections;
using System.Collections.Generic;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Fades a whole static occluder (building, bridge...) while an <see cref="OcclusionRevealTarget"/> stands behind it.
    /// The target decides when; this component only owns the fade. The transform position is the occluder's base
    /// on the ground (sprite pivot at the ground contact point, as Y-sorting requires).
    /// Works with any sprite material: alpha and tint go through <see cref="SpriteRenderer.color"/>, so batching is kept.
    /// </summary>
    [DisallowMultipleComponent]
    public class OcclusionFader : MonoBehaviour
    {
        // Enabled faders, read by OcclusionRevealTarget. Hidden zones leave it through OnDisable.
        internal static readonly List<OcclusionFader> Enabled = new List<OcclusionFader>();

        [Tooltip("Renderers faded together. Filled with this object's and its children's SpriteRenderers when the component is added.")]
        [SerializeField] private SpriteRenderer[] _renderers;
        [Tooltip("Shared fade settings (alpha, durations).")]
        [SerializeField] private OcclusionFadeProfileSO _profile;

        private Color[] _originalColors;
        private float _fade; // 0 = opaque, 1 = faded
        private Coroutine _fadeRoutine;

        internal float BaseY { get; private set; }
        internal Bounds Bounds { get; private set; }
        internal bool IsRevealed { get; private set; }

        private void Reset()
        {
            _renderers = GetComponentsInChildren<SpriteRenderer>(true);
        }

        private void Awake()
        {
            // AddComponent at runtime skips Reset.
            if (_renderers == null || _renderers.Length == 0)
                _renderers = GetComponentsInChildren<SpriteRenderer>(true);

            _originalColors = new Color[_renderers.Length];
        }

        private void OnEnable()
        {
            if (!_profile || _renderers.Length == 0)
            {
                MUPLogger.Warning($"[OcclusionFader] '{name}' needs a profile and at least one renderer.", this);
                return;
            }

            // Static decor: base and bounds are computed once per activation.
            BaseY = transform.position.y;
            Bounds = ComputeBounds();
            Enabled.Add(this);
        }

        private void OnDisable()
        {
            Enabled.Remove(this);
            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
                _fadeRoutine = null;
            }
            IsRevealed = false;
            if (_fade <= 0f) return;
            _fade = 0f;
            ApplyFade();
        }

        /// <summary>Starts fading out (true) or back to opaque (false).</summary>
        public void SetRevealed(bool revealed)
        {
            if (revealed == IsRevealed || !isActiveAndEnabled) return;

            IsRevealed = revealed;
            if (_fade <= 0f) ReadColors();
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeRoutine(revealed ? 1f : 0f, revealed ? _profile.FadeInDuration : _profile.FadeOutDuration));
        }

        // At the start of each fade: the game may tint the occluder between two of them (night, season...).
        private void ReadColors()
        {
            for (int i = 0; i < _renderers.Length; i++)
                _originalColors[i] = _renderers[i] ? _renderers[i].color : Color.white;
        }

        private IEnumerator FadeRoutine(float target, float duration)
        {
            while (!Mathf.Approximately(_fade, target))
            {
                float dt = _profile.UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                _fade = duration > 0f ? Mathf.MoveTowards(_fade, target, dt / duration) : target;
                ApplyFade();
                yield return null;
            }
            _fadeRoutine = null;
        }

        private void ApplyFade()
        {
            float alpha = _profile ? Mathf.Lerp(1f, _profile.FadedAlpha, _fade) : 1f;
            Color tint = _profile ? Color.Lerp(Color.white, _profile.FadedTint, _fade) : Color.white;
            tint.a = alpha;
            for (int i = 0; i < _renderers.Length; i++)
            {
                SpriteRenderer spriteRenderer = _renderers[i];
                if (spriteRenderer) spriteRenderer.color = _originalColors[i] * tint;
            }
        }

        private Bounds ComputeBounds()
        {
            Bounds bounds = new Bounds(transform.position, Vector3.zero);
            bool first = true;
            foreach (SpriteRenderer spriteRenderer in _renderers)
            {
                if (!spriteRenderer) continue;
                if (first)
                {
                    bounds = spriteRenderer.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(spriteRenderer.bounds);
                }
            }
            return bounds;
        }
    }
}
