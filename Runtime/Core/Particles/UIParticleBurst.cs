using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Reward particles drawn with pooled uGUI Images (confetti, star burst, sparkles, firework), so they render in
    /// any canvas mode, Screen Space Overlay included, without a ParticleSystem or a UI camera. Several bursts can run
    /// at once; each Play completes when its last particle is gone. Runs on unscaled time.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class UIParticleBurst : MonoBehaviour
    {
        private const float RocketFadeFraction = 0.2f;

        [Tooltip("Profile used when Play is called without one.")]
        [SerializeField] private UIParticleBurstProfileSO _profile;

        [Tooltip("Full-screen RectTransform the particles are drawn in. Leave empty to use this object.")]
        [SerializeField] private RectTransform _layer;

        [Tooltip("Images created up front so the first burst does not allocate.")]
        [SerializeField, Min(0)] private int _prewarm = 64;

        private sealed class Emitter
        {
            public UIParticleBurstProfileSO Profile;
            public Vector2 Origin;
            public int ToEmit;
            public float EmitTimer;
            public int Alive;
            public float LaunchAge = -1f;
            public Image Rocket;
            public Vector2 RocketStart;
            public bool Cancelled;
            public int CornerToggle;
            public bool Done => ToEmit == 0 && Alive == 0 && Rocket == null;
        }

        private struct Particle
        {
            public Emitter Owner;
            public Image Image;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Age;
            public float Lifetime;
            public float Rotation;
            public float Spin;
            public float Phase;
            public Color Color;
        }

        private readonly List<Particle> _particles = new List<Particle>();
        private readonly List<Emitter> _emitters = new List<Emitter>();
        private readonly Stack<Image> _pool = new Stack<Image>();
        private Canvas _canvas;

        /// <summary>Profile used when Play is called without one.</summary>
        public UIParticleBurstProfileSO Profile
        {
            get => _profile;
            set => _profile = value;
        }

        private RectTransform Layer => _layer ? _layer : (RectTransform)transform;

        private void Awake()
        {
            _canvas = GetComponentInParent<Canvas>();
            for (int i = 0; i < _prewarm; i++) Release(CreateImage());
        }

        private void OnDisable()
        {
            for (int i = 0; i < _particles.Count; i++) Release(_particles[i].Image);
            _particles.Clear();
            foreach (Emitter e in _emitters)
            {
                if (e.Rocket != null) Release(e.Rocket);
                e.Rocket = null;
                e.ToEmit = 0;
                e.Alive = 0;
            }
            _emitters.Clear();
        }

        /// <summary>Plays a burst from a screen point. Completes when its last particle is gone.</summary>
        public Awaitable Play(Vector2 screenPoint, UIParticleBurstProfileSO profile = null, CancellationToken cancellationToken = default)
        {
            Camera cam = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Layer, screenPoint, cam, out Vector2 local);
            return Run(local, profile, cancellationToken);
        }

        /// <summary>Plays a burst from the center of a UI element.</summary>
        public Awaitable Play(RectTransform origin, UIParticleBurstProfileSO profile = null, CancellationToken cancellationToken = default)
        {
            Vector2 local = origin != null ? (Vector2)Layer.InverseTransformPoint(origin.TransformPoint(origin.rect.center)) : Vector2.zero;
            return Run(local, profile, cancellationToken);
        }

        /// <summary>Plays a burst from a world position seen by a camera (e.g. above the player).</summary>
        public Awaitable Play(Vector3 worldPosition, Camera worldCamera, UIParticleBurstProfileSO profile = null, CancellationToken cancellationToken = default)
        {
            Vector2 screen = worldCamera != null ? (Vector2)worldCamera.WorldToScreenPoint(worldPosition) : (Vector2)worldPosition;
            return Play(screen, profile, cancellationToken);
        }

        /// <summary>Plays a burst from the center of the layer (shapes that ignore the origin use the layer edges).</summary>
        public Awaitable Play(UIParticleBurstProfileSO profile = null, CancellationToken cancellationToken = default) =>
            Run(Layer.rect.center, profile, cancellationToken);

        private async Awaitable Run(Vector2 origin, UIParticleBurstProfileSO profile, CancellationToken cancellationToken)
        {
            profile = profile != null ? profile : _profile;
            if (profile == null || !isActiveAndEnabled) return;

            var emitter = new Emitter { Profile = profile, Origin = origin, ToEmit = profile.Count };
            if (profile.LaunchHeight > 0f)
            {
                emitter.LaunchAge = 0f;
                emitter.RocketStart = origin;
                emitter.Rocket = Acquire(profile.PickSprite(), profile.PickColor(), profile.PickSize());
                emitter.Rocket.rectTransform.anchoredPosition = origin;
            }
            _emitters.Add(emitter);
            if (profile.Sound != null) profile.Sound.PlayUI();

            try
            {
                while (!emitter.Done)
                    await Awaitable.NextFrameAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                emitter.Cancelled = true;
                throw;
            }
            finally
            {
                _emitters.Remove(emitter);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateEmitters(dt);
            UpdateParticles(dt);
        }

        private void UpdateEmitters(float dt)
        {
            for (int i = 0; i < _emitters.Count; i++)
            {
                Emitter e = _emitters[i];
                if (e.Cancelled)
                {
                    if (e.Rocket != null) Release(e.Rocket);
                    e.Rocket = null;
                    e.ToEmit = 0;
                    continue;
                }

                if (e.Rocket != null && !UpdateRocket(e, dt)) continue;
                if (e.ToEmit == 0) continue;

                UIParticleBurstProfileSO p = e.Profile;
                int count;
                if (p.EmissionDuration <= 0f)
                {
                    count = e.ToEmit;
                }
                else
                {
                    e.EmitTimer += dt;
                    int due = Mathf.Min(p.Count, Mathf.FloorToInt(e.EmitTimer / p.EmissionDuration * p.Count));
                    count = Mathf.Min(e.ToEmit, due - (p.Count - e.ToEmit));
                }

                for (int k = 0; k < count; k++) Emit(e);
                e.ToEmit -= Mathf.Max(count, 0);
            }
        }

        // Moves the firework rocket up; returns true once it has reached the top (the burst then starts there).
        private bool UpdateRocket(Emitter e, float dt)
        {
            UIParticleBurstProfileSO p = e.Profile;
            e.LaunchAge += dt;
            float t = Mathf.Clamp01(e.LaunchAge / p.LaunchDuration);
            Vector2 top = e.RocketStart + Vector2.up * p.LaunchHeight;
            RectTransform rt = e.Rocket.rectTransform;
            rt.anchoredPosition = Vector2.LerpUnclamped(e.RocketStart, top, UITween.Evaluate(EaseType.OutCubic, t));
            Color c = e.Rocket.color;
            c.a = t > 1f - RocketFadeFraction ? (1f - t) / RocketFadeFraction : 1f;
            e.Rocket.color = c;
            if (t < 1f) return false;

            Release(e.Rocket);
            e.Rocket = null;
            e.Origin = top;
            return true;
        }

        private void Emit(Emitter e)
        {
            UIParticleBurstProfileSO p = e.Profile;
            Rect rect = Layer.rect;
            Vector2 position = e.Origin;
            float angle = p.Direction + UnityEngine.Random.Range(-0.5f, 0.5f) * p.Spread;

            switch (p.Shape)
            {
                case UIParticleShape.TopEdge:
                    position = new Vector2(UnityEngine.Random.Range(rect.xMin, rect.xMax), rect.yMax + p.PickSize().y);
                    break;
                case UIParticleShape.Circle:
                    float ring = UnityEngine.Random.Range(0f, 360f);
                    angle = ring;
                    position = e.Origin + Dir(ring) * p.CircleRadius;
                    break;
                case UIParticleShape.BottomCorners:
                    bool right = (e.CornerToggle++ & 1) == 1;
                    position = right ? new Vector2(rect.xMax, rect.yMin) : new Vector2(rect.xMin, rect.yMin);
                    if (right) angle = 180f - angle;
                    break;
            }

            Color color = p.PickColor();
            _particles.Add(new Particle
            {
                Owner = e,
                Image = Acquire(p.PickSprite(), color, p.PickSize()),
                Position = position,
                Velocity = Dir(angle) * UnityEngine.Random.Range(p.Speed.x, p.Speed.y),
                Lifetime = Mathf.Max(0.05f, UnityEngine.Random.Range(p.Lifetime.x, p.Lifetime.y)),
                Rotation = UnityEngine.Random.Range(0f, 360f),
                Spin = UnityEngine.Random.Range(p.Spin.x, p.Spin.y) * (UnityEngine.Random.value < 0.5f ? -1f : 1f),
                Phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                Color = color
            });
            e.Alive++;
        }

        private void UpdateParticles(float dt)
        {
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle q = _particles[i];
                UIParticleBurstProfileSO p = q.Owner.Profile;
                q.Age += dt;
                if (q.Age >= q.Lifetime || q.Owner.Cancelled)
                {
                    Release(q.Image);
                    q.Owner.Alive--;
                    _particles.RemoveAt(i);
                    continue;
                }

                q.Velocity.y += p.Gravity * dt;
                q.Velocity /= 1f + p.Drag * dt;
                float sway = p.FlutterAmplitude * p.FlutterFrequency * Mathf.PI * 2f *
                             Mathf.Cos(q.Age * p.FlutterFrequency * Mathf.PI * 2f + q.Phase);
                q.Position += (q.Velocity + new Vector2(sway, 0f)) * dt;
                q.Rotation += q.Spin * dt;

                float t = q.Age / q.Lifetime;
                float scale = p.Shrink ? 1f - t : 1f;
                float flip = p.FlipSpeed > 0f ? Mathf.Cos(q.Age * p.FlipSpeed * Mathf.Deg2Rad + q.Phase) : 1f;

                RectTransform rt = q.Image.rectTransform;
                rt.anchoredPosition = q.Position;
                rt.localRotation = Quaternion.Euler(0f, 0f, q.Rotation);
                rt.localScale = new Vector3(scale, scale * flip, 1f);

                Color c = q.Color;
                if (p.FadeOutFraction > 0f && t > 1f - p.FadeOutFraction) c.a *= (1f - t) / p.FadeOutFraction;
                q.Image.color = c;

                _particles[i] = q;
            }
        }

        private Image Acquire(Sprite sprite, Color color, Vector2 size)
        {
            Image image = _pool.Count > 0 ? _pool.Pop() : CreateImage();
            image.sprite = sprite;
            image.color = color;
            RectTransform rt = image.rectTransform;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.SetAsLastSibling();
            image.gameObject.SetActive(true);
            return image;
        }

        private void Release(Image image)
        {
            if (image == null) return;
            image.gameObject.SetActive(false);
            _pool.Push(image);
        }

        private Image CreateImage()
        {
            var go = new GameObject("Particle - Image", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(Layer, false);
            // Anchored on the layer's pivot, so anchoredPosition matches the layer's local space.
            rt.anchorMin = Layer.pivot;
            rt.anchorMax = Layer.pivot;
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static Vector2 Dir(float degrees) =>
            new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
    }
}
