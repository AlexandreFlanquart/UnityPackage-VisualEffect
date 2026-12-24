using System;
using System.Threading;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Celebration made of light layers (flash, ring, rays, streaks) and particle bursts played on one timeline: chest
    /// opening, level up, reward popup, success. Layers can sit behind or in front of the celebrated element.
    /// One color recolors everything. Runs on unscaled time. The variants are prefabs, not classes.
    /// </summary>
    [AddComponentMenu("MyUnityPackage/Visual Effects/UI Reward Burst")]
    public class UIRewardBurst : MonoBehaviour
    {
        /// <summary>One light of the celebration. In each range, X is the start value and Y the end value.</summary>
        [Serializable]
        private class GlowLayer
        {
            [Tooltip("Light animated by this layer.")]
            public UIGlow glow;
            [Tooltip("On: takes the color given to Play. Off: keeps its own color.")]
            public bool tinted = true;
            [Tooltip("Seconds before the layer starts.")]
            [Min(0f)] public float delay;
            [Tooltip("Seconds the layer lasts.")]
            [Min(0.01f)] public float duration = 0.5f;
            [Tooltip("Ease of the scale, progress, thickness and rotation.")]
            public EaseType ease = EaseType.OutCubic;
            [Tooltip("Scale of the light.")]
            public Vector2 scale = Vector2.one;
            [Tooltip("Progress of a Ring or of Streaks.")]
            public Vector2 progress = Vector2.up;
            [Tooltip("Thickness of the light.")]
            public Vector2 thickness = Vector2.one;
            [Tooltip("Degrees turned during the layer.")]
            public float rotation;
            [Tooltip("Opacity over the layer (0-1). End above 0 to keep the light once the burst is over.")]
            public AnimationCurve alpha = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

            public float End => delay + duration;
        }

        /// <summary>One particle burst of the celebration.</summary>
        [Serializable]
        private class ParticleLayer
        {
            [Tooltip("Particle layer playing the burst.")]
            public UIParticleBurst particles;
            [Tooltip("Particles emitted.")]
            public UIParticleBurstProfileSO profile;
            [Tooltip("On: takes the color given to Play. Off: keeps the colors of the profile. Two layers with a different choice need two UI Particle Burst.")]
            public bool tinted = true;
            [Tooltip("Seconds before the burst.")]
            [Min(0f)] public float delay;
        }

        [Tooltip("Color used by Play without a color. Recolors every tinted layer.")]
        [SerializeField] private Color _color = new Color(1f, 0.8f, 0.25f);
        [Tooltip("Lights, each with its own delay and duration.")]
        [SerializeField] private GlowLayer[] _glows = new GlowLayer[0];
        [Tooltip("Particle bursts, each with its own delay.")]
        [SerializeField] private ParticleLayer[] _particles = new ParticleLayer[0];

        private CancellationTokenSource _cts;

        /// <summary>Color used by Play without a color.</summary>
        public Color Color
        {
            get => _color;
            set => _color = value;
        }

        private void Awake()
        {
            if (_cts == null) HideLights();
        }

        /// <summary>Plays the celebration in its own color. A new call restarts it.</summary>
        public void Play() => _ = PlayAsync(_color);

        /// <summary>Plays the celebration in the given color, e.g. the color of the rarity won.</summary>
        public void Play(Color color) => _ = PlayAsync(color);

        /// <summary>
        /// Plays the celebration and completes when the last light has ended; particles may still be falling.
        /// A newer play, a cancellation or a deactivation also completes it.
        /// </summary>
        public async Awaitable PlayAsync(Color color, CancellationToken cancellationToken = default)
        {
            Stop();
            if (!isActiveAndEnabled) return;

            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            _cts = cts;

            float length = 0f;
            foreach (GlowLayer layer in _glows) length = Mathf.Max(length, layer.End);
            foreach (ParticleLayer layer in _particles) length = Mathf.Max(length, layer.delay);

            float previous = -1f;
            try
            {
                await UITween.Run(length, t =>
                {
                    float time = t * length;
                    ApplyLights(time, color);
                    EmitParticles(previous, time, color);
                    previous = time;
                }, EaseType.Linear, cancellationToken: cts.Token);
            }
            catch (OperationCanceledException)
            {
                if (_cts == cts) HideLights();
                // Replaced by a newer play, which owns the lights from now on, or stopped. The cancellation resumes this
                // code inside that call: let it finish before the old caller goes on.
                else await Awaitable.NextFrameAsync();
            }
            finally
            {
                if (_cts == cts) _cts = null;
                cts.Dispose();
            }
        }

        /// <summary>Hides every light at once and ends the looping particles. Those in the air finish their life.</summary>
        public void Stop()
        {
            CancellationTokenSource running = _cts;
            _cts = null;
            running?.Cancel();
            HideLights();
            foreach (ParticleLayer layer in _particles)
            {
                // Without a loop of its own, the burst leaves alone the one the particles may be playing (Play On Enable).
                bool loops = layer.profile == null || layer.profile.Loop;
                if (layer.particles != null && loops) layer.particles.StopLoops();
            }
        }

        private void OnDisable() => Stop();

        private void ApplyLights(float time, Color color)
        {
            foreach (GlowLayer layer in _glows)
            {
                UIGlow glow = layer.glow;
                if (glow == null) continue;

                float t = Mathf.Clamp01((time - layer.delay) / layer.duration);
                float alpha = time < layer.delay ? 0f : Mathf.Clamp01(layer.alpha.Evaluate(t));
                glow.enabled = alpha > 0f;
                if (alpha <= 0f) continue;

                float eased = UITween.Evaluate(layer.ease, t);
                float scale = Mathf.LerpUnclamped(layer.scale.x, layer.scale.y, eased);
                glow.rectTransform.localScale = new Vector3(scale, scale, 1f);
                glow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, layer.rotation * eased);
                glow.Progress = Mathf.Lerp(layer.progress.x, layer.progress.y, eased);
                glow.Thickness = Mathf.Lerp(layer.thickness.x, layer.thickness.y, eased);

                Color light = layer.tinted ? color : glow.color;
                light.a = alpha;
                glow.color = light;
            }
        }

        private void EmitParticles(float previous, float time, Color color)
        {
            foreach (ParticleLayer layer in _particles)
            {
                if (layer.particles == null || layer.delay <= previous || layer.delay > time) continue;
                layer.particles.Tint = layer.tinted ? color : Color.white;
                _ = layer.particles.Play(layer.profile);
            }
        }

        private void HideLights()
        {
            foreach (GlowLayer layer in _glows)
                if (layer.glow != null) layer.glow.enabled = false;
        }
    }
}
