using System;
using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Reveals earned icons (stars, medals, gems...) one by one in a row of slots: the empty slots
    /// appear, each earned icon enters with the profile's style (sparkles, sound, shake at impact),
    /// then keeps an idle loop. Exposes a per-icon event and the icon RectTransforms so rewards can
    /// fly from them. Runs on unscaled time; a tap can call <see cref="SpeedUp"/> or <see cref="Skip"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class UIRevealSequence : MonoBehaviour
    {
        private const string IconName = "Icon - Image";
        private const string SparkleName = "Sparkle - Image";
        private const float FadeInFraction = 0.15f;
        private const float StampFadeFraction = 0.4f;
        private const float DropSquashThreshold = 0.95f;
        private const float FlipEdgeAngle = 90f;
        private const float SparkleMinDistance = 0.6f;
        private const float SparkleGrowFraction = 0.25f;
        private const int SparklePoolBaseSize = 16;
        private const int SparklePoolMaxSize = 64;

        [Tooltip("Look and timing of the reveal. Can be swapped at runtime to compare variants.")]
        [SerializeField] private UIRevealProfileSO _profile;

        [Tooltip("Slot images, in reveal order. Each shows the empty sprite; the earned icon is created as its child.")]
        [SerializeField] private List<Image> _slots = new List<Image>();

        [Tooltip("Sprite of an empty slot. Leave empty to keep the slots' own sprite.")]
        [SerializeField] private Sprite _offSprite;

        [Tooltip("Sprite of an earned icon. Leave empty to reuse the slot sprite.")]
        [SerializeField] private Sprite _onSprite;

        [Tooltip("Parent of the sparkles; must be drawn above the slots. Leave empty to use this object.")]
        [SerializeField] private RectTransform _effectsLayer;

        [Tooltip("Object shaken at impact when the profile has a shake. Leave empty to shake this object.")]
        [SerializeField] private RectTransform _shakeTarget;

        [Tooltip("Play the reveal sound on local AudioSources with a pitch rising per icon. Off = through the Toolkit SFXManager (SoundSO pitch).")]
        [SerializeField] private bool _ascendingPitch = true;

        [Tooltip("Raised when an icon has settled in its slot, with its index (0-based, reveal order).")]
        [SerializeField] private UnityEvent<int> _onIconRevealed = new UnityEvent<int>();

        [Tooltip("Raised once every earned icon is revealed (also after a Skip).")]
        [SerializeField] private UnityEvent _onCompleted = new UnityEvent();

        private struct Sparkle
        {
            public Image Image;
            public RectTransform Rect;
            public Vector2 Origin;
            public Vector2 Travel;
            public float StartTime;
            public float Lifetime;
            public float Spin;
        }

        private static readonly Action<float> NoOp = _ => { };

        private readonly List<Sparkle> _sparkles = new List<Sparkle>(SparklePoolMaxSize);

        private RectTransform[] _icons;
        private Image[] _iconImages;
        private Vector3[] _slotBaseScales;
        private Quaternion[] _slotBaseRotations;
        private bool[] _revealed;
        private float[] _idleStartTimes;
        private float[] _spinAngles;
        private AudioSource[] _audioSources;

        private CancellationTokenSource _playCts;
        private int _playId;
        private bool _skipRequested;
        private float _speed = 1f;
        private int _earned;
        private bool _perfect;

        private MUP_ObjectPool<Image> _sparklePool;
        private SFXManager _sfxManager;
        private bool _sfxResolved;

        private bool _shaking;
        private Vector3 _shakeBase;
        private float _shakeStart;
        private float _shakeDuration;
        private float _shakeStrength;

        /// <summary>Raised when an icon has settled in its slot: reveal index and the icon's RectTransform (fly source).</summary>
        public event Action<int, RectTransform> IconRevealed;

        /// <summary>Raised once every earned icon is revealed (also after <see cref="Skip"/>).</summary>
        public event Action Completed;

        /// <summary>Profile in use. Assigning one takes effect from the next entry.</summary>
        public UIRevealProfileSO Profile
        {
            get => _profile;
            set => _profile = value;
        }

        /// <summary>Number of slots (maximum icons that can be earned).</summary>
        public int SlotCount => _slots.Count;

        /// <summary>True while <see cref="Play"/> is running.</summary>
        public bool IsPlaying => _playCts != null;

        private RectTransform EffectsLayer => _effectsLayer ? _effectsLayer : (RectTransform)transform;
        private RectTransform ShakeTarget => _shakeTarget ? _shakeTarget : (RectTransform)transform;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            // Sparkles hidden by OnDisable go back to the pool here: SetActive is not allowed during a deactivation.
            ClearSparkles();
        }

        private void OnDisable()
        {
            // Never leave an icon mid-animation: earned icons snap to rest, the rest stay empty.
            CancelPlay();
            ApplyFinalPose(false, false);
        }

        private void OnDestroy()
        {
            CancelPlay();
            if (_sparklePool != null)
            {
                _sparklePool.Clear();
            }
        }

        #region Public API

        /// <summary>
        /// Shows the empty slots, then reveals <paramref name="earned"/> icons one by one (clamped to the slot count).
        /// Completes when every icon has settled, or right away after <see cref="Skip"/>. A cancellation of
        /// <paramref name="cancellationToken"/> snaps the icons to rest (no event) and throws <see cref="OperationCanceledException"/>.
        /// So do a deactivation, a newer Play, <see cref="ShowImmediate"/> and <see cref="ResetVisuals"/>: catch it.
        /// </summary>
        public async Awaitable Play(int earned, CancellationToken cancellationToken = default)
        {
            if (_profile == null)
            {
                MUPLogger.Warning($"[{name}] UIRevealSequence has no profile, reveal skipped.", this);
                return;
            }

            EnsureInitialized();
            CancelPlay();
            ApplyResetPose();

            _earned = Mathf.Clamp(earned, 0, _icons.Length);
            _perfect = _earned > 0 && _earned == _icons.Length;
            _speed = 1f;
            _skipRequested = false;
            int playId = _playId;
            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _playCts = cts;
            CancellationToken token = cts.Token;

            MUPLogger.Info($"[{name}] Reveal {_earned}/{_icons.Length} with '{_profile.name}'.", this, editorOnly: true);

            try
            {
                await PlaySlotsAppear(token);
                await Wait(_profile.StartDelay, token);

                // Local list: a cancelled previous Play finishes a frame later and must not touch this one's.
                var running = new List<Awaitable>(_earned);
                for (int i = 0; i < _earned; i++)
                {
                    running.Add(RevealIcon(i, token));
                    if (i < _earned - 1)
                    {
                        await Wait(_profile.Stagger, token);
                    }
                }
                await AwaitableUtility.WhenAll(running);
                token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException)
            {
                bool stillCurrent = playId == _playId;
                bool skipped = stillCurrent && _skipRequested && !cancellationToken.IsCancellationRequested;
                if (!skipped)
                {
                    if (stillCurrent && isActiveAndEnabled)
                    {
                        ApplyFinalPose(false);
                    }
                    throw;
                }
                ApplyFinalPose(true);
            }
            finally
            {
                if (_playCts == cts)
                {
                    _playCts = null;
                }
                cts.Dispose();
            }

            MUPLogger.Info($"[{name}] Reveal completed.", this, editorOnly: true);
            _onCompleted.Invoke();
            Completed?.Invoke();
        }

        /// <summary>Speeds up the remaining entries and waits by the profile's factor (e.g. on a first tap).</summary>
        public void SpeedUp()
        {
            if (IsPlaying && _profile != null)
            {
                _speed = _profile.SpeedUpFactor;
            }
        }

        /// <summary>
        /// Ends the running reveal at once: every earned icon snaps into place, the events of the icons
        /// not yet revealed are raised, and <see cref="Play"/> completes normally.
        /// </summary>
        public void Skip()
        {
            if (!IsPlaying)
            {
                return;
            }
            _skipRequested = true;
            _playCts.Cancel();
        }

        /// <summary>Shows <paramref name="earned"/> icons in place without animation nor event (idle loop included).</summary>
        public void ShowImmediate(int earned)
        {
            EnsureInitialized();
            CancelPlay();
            ApplyResetPose();
            _earned = Mathf.Clamp(earned, 0, _icons.Length);
            ApplyFinalPose(false);
        }

        /// <summary>Stops any reveal and shows every slot empty.</summary>
        public void ResetVisuals()
        {
            EnsureInitialized();
            CancelPlay();
            _earned = 0;
            ApplyResetPose();
        }

        /// <summary>RectTransform of the earned icon at <paramref name="index"/> (fly source for rewards).</summary>
        public RectTransform GetIcon(int index)
        {
            EnsureInitialized();
            return _icons[index];
        }

        /// <summary>Slot image at <paramref name="index"/>.</summary>
        public Image GetSlot(int index) => _slots[index];

        #endregion

        #region Sequence

        private async Awaitable PlaySlotsAppear(CancellationToken token)
        {
            if (_profile.SlotsAppearDuration <= 0f)
            {
                return;
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                SetSlotAppear(i, 0f);
            }

            var running = new List<Awaitable>(_slots.Count);
            for (int i = 0; i < _slots.Count; i++)
            {
                running.Add(AppearSlot(i, token));
                if (i < _slots.Count - 1)
                {
                    await Wait(_profile.SlotsAppearStagger, token);
                }
            }
            await AwaitableUtility.WhenAll(running);
            token.ThrowIfCancellationRequested();
        }

        // Child animations swallow their own cancellation: Play decides the final pose.
        private async Awaitable AppearSlot(int index, CancellationToken token)
        {
            try
            {
                await UITween.Run(_profile.SlotsAppearDuration / _speed, t => SetSlotAppear(index, t),
                                  EaseType.OutBack, true, token);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void SetSlotAppear(int index, float t)
        {
            Image slot = _slots[index];
            if (slot == null) return;
            slot.rectTransform.localScale = _slotBaseScales[index] * Mathf.LerpUnclamped(_profile.SlotsStartScale, 1f, t);
            slot.canvasRenderer.SetAlpha(Mathf.Clamp01(t));
        }

        private async Awaitable RevealIcon(int index, CancellationToken token)
        {
            bool impacted = false;
            _iconImages[index].enabled = true;
            try
            {
                await UITween.Run(_profile.EntryDuration / _speed, t =>
                {
                    ApplyEntry(index, t);
                    if (!impacted && t >= _profile.ImpactAt)
                    {
                        impacted = true;
                        OnImpact(index);
                    }
                }, EaseType.Linear, true, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            SetIconRest(index);
            MarkRevealed(index, true);
        }

        private async Awaitable Wait(float seconds, CancellationToken token)
        {
            if (seconds > 0f)
            {
                await UITween.Run(seconds / _speed, NoOp, EaseType.Linear, true, token);
            }
        }

        private void CancelPlay()
        {
            // A new id tells the cancelled Play it no longer owns the visuals.
            _playId++;
            _skipRequested = false;
            if (_playCts != null)
            {
                _playCts.Cancel();
                _playCts = null;
            }
        }

        #endregion

        #region Entry

        private void ApplyEntry(int index, float t)
        {
            UIRevealProfileSO p = _profile;
            RectTransform icon = _icons[index];
            Image slot = _slots[index];
            float emphasis = _perfect && index == _earned - 1 ? p.PerfectEmphasis : 1f;
            float peak = 1f + (p.OvershootScale - 1f) * emphasis;
            float k = UITween.Evaluate(p.EntryEase, t);

            Vector2 offset = Vector2.zero;
            Vector3 scale = Vector3.one;
            Vector3 euler = Vector3.zero;
            float alpha = Mathf.Clamp01(t / FadeInFraction);

            switch (p.EntryStyle)
            {
                case RevealEntryStyle.PopSpin:
                    scale = Vector3.one * PopScale(t, p.StartScale, peak, p.ImpactAt);
                    euler.z = Mathf.LerpUnclamped(p.StartRotation, 0f, k);
                    offset = Vector2.LerpUnclamped(p.StartOffset, Vector2.zero, k);
                    break;

                case RevealEntryStyle.DropBounce:
                {
                    float settle = UITween.Evaluate(EaseType.OutCubic, t);
                    // Squash only while touching the ground, fading over the bounces
                    float landing = Mathf.Clamp01((k - DropSquashThreshold) / (1f - DropSquashThreshold)) * (1f - t);
                    float squash = p.Squash * emphasis * landing;
                    float grow = Mathf.LerpUnclamped(p.StartScale, 1f, settle);
                    scale = new Vector3(grow * (1f + squash), grow * (1f - squash), 1f);
                    euler.z = Mathf.LerpUnclamped(p.StartRotation, 0f, settle);
                    offset = Vector2.LerpUnclamped(p.StartOffset, Vector2.zero, k);
                    break;
                }

                case RevealEntryStyle.Stamp:
                {
                    float impact = Mathf.Max(p.ImpactAt, Mathf.Epsilon);
                    if (t < impact)
                    {
                        float u = UITween.Evaluate(p.EntryEase, t / impact);
                        scale = Vector3.one * Mathf.LerpUnclamped(p.StartScale, 1f, u);
                        euler.z = Mathf.LerpUnclamped(p.StartRotation, 0f, u);
                        offset = Vector2.LerpUnclamped(p.StartOffset, Vector2.zero, u);
                        alpha = Mathf.Clamp01(t / impact / StampFadeFraction);
                    }
                    else
                    {
                        float v = impact < 1f ? (t - impact) / (1f - impact) : 1f;
                        float dip = Mathf.Sin(Mathf.PI * v) * (peak - 1f);
                        scale = new Vector3(1f + dip, 1f - dip, 1f);
                        alpha = 1f;
                    }
                    break;
                }

                case RevealEntryStyle.CoinFlip:
                {
                    float swap = Mathf.Max(p.HideSlotAt, Mathf.Epsilon);
                    if (t < swap)
                    {
                        // First half: the empty slot turns edge-on
                        float u = UITween.Evaluate(EaseType.InQuad, t / swap);
                        slot.rectTransform.localRotation = _slotBaseRotations[index] * Quaternion.Euler(0f, FlipEdgeAngle * u, 0f);
                        alpha = 0f;
                    }
                    else
                    {
                        // Second half: the earned icon turns back from edge-on, tossed up
                        slot.rectTransform.localRotation = _slotBaseRotations[index];
                        slot.canvasRenderer.SetAlpha(0f);
                        float v = swap < 1f ? (t - swap) / (1f - swap) : 1f;
                        euler.y = Mathf.LerpUnclamped(p.StartRotation, 0f, UITween.Evaluate(p.EntryEase, v));
                        scale = Vector3.one * PopScale(v, p.StartScale, peak, p.ImpactAt);
                        offset = Vector2.up * (p.ArcHeight * Mathf.Sin(Mathf.PI * v)) + p.StartOffset * (1f - v);
                        alpha = 1f;
                    }
                    break;
                }

                case RevealEntryStyle.SwoopArc:
                    scale = Vector3.one * PopScale(t, p.StartScale, peak, p.ImpactAt);
                    euler.z = Mathf.LerpUnclamped(p.StartRotation, 0f, k);
                    offset = Vector2.LerpUnclamped(p.StartOffset, Vector2.zero, k)
                             + Vector2.up * (p.ArcHeight * Mathf.Sin(Mathf.PI * Mathf.Clamp01(k)));
                    break;
            }

            icon.anchoredPosition = offset;
            icon.localScale = scale;
            icon.localRotation = Quaternion.Euler(euler);
            _iconImages[index].canvasRenderer.SetAlpha(alpha);

            if (p.EntryStyle != RevealEntryStyle.CoinFlip && t >= p.HideSlotAt)
            {
                slot.canvasRenderer.SetAlpha(0f);
            }
        }

        // Grows from start to peak until peakAt, then settles from peak to 1.
        private static float PopScale(float t, float start, float peak, float peakAt)
        {
            peakAt = Mathf.Clamp(peakAt, 0.01f, 0.99f);
            if (t < peakAt)
            {
                return Mathf.LerpUnclamped(start, peak, UITween.Evaluate(EaseType.OutCubic, t / peakAt));
            }
            return Mathf.LerpUnclamped(peak, 1f, UITween.Evaluate(EaseType.InOutQuad, (t - peakAt) / (1f - peakAt)));
        }

        private void OnImpact(int index)
        {
            UIRevealProfileSO p = _profile;
            float emphasis = _perfect && index == _earned - 1 ? p.PerfectEmphasis : 1f;
            SpawnSparkles(_icons[index], Mathf.RoundToInt(p.SparkleCount * emphasis));
            PlaySound(index);
            if (p.ShakeAmount > 0f && p.ShakeDuration > 0f)
            {
                StartShake(p.ShakeAmount * emphasis, p.ShakeDuration);
            }
        }

        #endregion

        #region Poses

        private void SetIconRest(int index)
        {
            RectTransform icon = _icons[index];
            icon.anchoredPosition = Vector2.zero;
            icon.localScale = Vector3.one;
            icon.localRotation = Quaternion.identity;
            _iconImages[index].canvasRenderer.SetAlpha(1f);
        }

        private void SetSlotRest(int index, bool visible)
        {
            Image slot = _slots[index];
            if (slot == null) return;
            slot.rectTransform.localScale = _slotBaseScales[index];
            slot.rectTransform.localRotation = _slotBaseRotations[index];
            slot.canvasRenderer.SetAlpha(visible ? 1f : 0f);
        }

        private void MarkRevealed(int index, bool raiseEvents)
        {
            if (_revealed[index]) return;
            _revealed[index] = true;
            _idleStartTimes[index] = Time.unscaledTime;
            _spinAngles[index] = 0f;
            if (!raiseEvents) return;

            _onIconRevealed.Invoke(index);
            IconRevealed?.Invoke(index, _icons[index]);
        }

        private void ApplyResetPose()
        {
            if (_icons == null) return;
            for (int i = 0; i < _icons.Length; i++)
            {
                _revealed[i] = false;
                SetSlotRest(i, true);
                SetIconRest(i);
                _iconImages[i].enabled = false;
            }
            ClearSparkles();
            StopShake();
        }

        // Earned icons at rest (idle running), other slots empty. Events only for icons not yet raised.
        private void ApplyFinalPose(bool raiseEvents, bool releaseSparkles = true)
        {
            if (_icons == null) return;
            for (int i = 0; i < _icons.Length; i++)
            {
                bool earned = i < _earned;
                SetSlotRest(i, !earned);
                SetIconRest(i);
                _iconImages[i].enabled = earned;
                if (earned)
                {
                    MarkRevealed(i, raiseEvents);
                }
            }
            if (releaseSparkles)
            {
                ClearSparkles();
            }
            else
            {
                for (int i = 0; i < _sparkles.Count; i++)
                {
                    _sparkles[i].Image.canvasRenderer.SetAlpha(0f);
                }
            }
            StopShake();
        }

        #endregion

        #region Update (idle, sparkles, shake)

        private void Update()
        {
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            UpdateIdle(now, dt);
            UpdateSparkles(now);
            UpdateShake(now);
        }

        private void UpdateIdle(float now, float dt)
        {
            if (_icons == null || _profile == null || _profile.IdleStyle == RevealIdleStyle.None) return;

            UIRevealProfileSO p = _profile;
            for (int i = 0; i < _icons.Length; i++)
            {
                if (!_revealed[i]) continue;

                float elapsed = now - _idleStartTimes[i];
                float ramp = p.IdleBlendIn > 0f ? Mathf.Clamp01(elapsed / p.IdleBlendIn) : 1f;
                float wave = Mathf.Sin(2f * Mathf.PI * (p.IdleSpeed * elapsed + i * p.IdlePhaseStep)) * ramp;
                RectTransform icon = _icons[i];

                switch (p.IdleStyle)
                {
                    case RevealIdleStyle.SpinLoop:
                        _spinAngles[i] += p.IdleSpeed * ramp * dt;
                        icon.localRotation = Quaternion.Euler(0f, 0f, _spinAngles[i]);
                        break;
                    case RevealIdleStyle.CoinSpin:
                        _spinAngles[i] += p.IdleSpeed * ramp * dt;
                        icon.localRotation = Quaternion.Euler(0f, _spinAngles[i], 0f);
                        break;
                    case RevealIdleStyle.Breathe:
                        icon.localScale = Vector3.one * (1f + p.IdleAmplitude * wave);
                        break;
                    case RevealIdleStyle.Wobble:
                        icon.localRotation = Quaternion.Euler(0f, 0f, p.IdleAmplitude * wave);
                        break;
                    case RevealIdleStyle.Float:
                        icon.anchoredPosition = new Vector2(0f, p.IdleAmplitude * wave);
                        break;
                }
            }
        }

        private void SpawnSparkles(RectTransform icon, int count)
        {
            UIRevealProfileSO p = _profile;
            if (p.SparkleSprite == null || count <= 0 || p.SparkleSize <= 0f) return;

            EnsureSparklePool();
            RectTransform layer = EffectsLayer;
            Vector2 origin = layer.InverseTransformPoint(icon.position);
            float sector = 2f * Mathf.PI / count;
            float now = Time.unscaledTime;

            for (int n = 0; n < count; n++)
            {
                Image image = _sparklePool.Get();
                if (image == null) break;

                float angle = n * sector + UnityEngine.Random.Range(-0.5f, 0.5f) * sector;
                float distance = p.SparkleRadius * UnityEngine.Random.Range(SparkleMinDistance, 1f);
                RectTransform rect = image.rectTransform;
                image.sprite = p.SparkleSprite;
                image.color = p.SparkleColor;
                image.canvasRenderer.SetAlpha(1f);
                rect.sizeDelta = Vector2.one * p.SparkleSize;
                rect.localPosition = origin;
                rect.localScale = Vector3.zero;
                rect.SetAsLastSibling();

                _sparkles.Add(new Sparkle
                {
                    Image = image,
                    Rect = rect,
                    Origin = origin,
                    Travel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance,
                    StartTime = now,
                    Lifetime = p.SparkleLifetime,
                    Spin = UnityEngine.Random.value < 0.5f ? -p.SparkleSpin : p.SparkleSpin
                });
            }
        }

        private void UpdateSparkles(float now)
        {
            for (int i = _sparkles.Count - 1; i >= 0; i--)
            {
                Sparkle s = _sparkles[i];
                float age = now - s.StartTime;
                float a = age / s.Lifetime;
                if (a >= 1f)
                {
                    ReleaseSparkleAt(i);
                    continue;
                }

                // Pops up quickly, then shrinks and fades while drifting out
                float size = a < SparkleGrowFraction
                    ? a / SparkleGrowFraction
                    : 1f - (a - SparkleGrowFraction) / (1f - SparkleGrowFraction);
                s.Rect.localPosition = s.Origin + s.Travel * UITween.Evaluate(EaseType.OutCubic, a);
                s.Rect.localScale = Vector3.one * size;
                s.Rect.localRotation = Quaternion.Euler(0f, 0f, s.Spin * age);
                s.Image.canvasRenderer.SetAlpha(1f - a * a);
            }
        }

        private void ReleaseSparkleAt(int index)
        {
            Image image = _sparkles[index].Image;
            int last = _sparkles.Count - 1;
            _sparkles[index] = _sparkles[last];
            _sparkles.RemoveAt(last);
            if (image != null)
            {
                _sparklePool.Release(image);
            }
        }

        private void ClearSparkles()
        {
            for (int i = _sparkles.Count - 1; i >= 0; i--)
            {
                ReleaseSparkleAt(i);
            }
        }

        private void StartShake(float strength, float duration)
        {
            if (!_shaking)
            {
                _shakeBase = ShakeTarget.localPosition;
                _shaking = true;
            }
            _shakeStart = Time.unscaledTime;
            _shakeDuration = duration;
            _shakeStrength = strength;
        }

        private void UpdateShake(float now)
        {
            if (!_shaking) return;

            float remaining = 1f - (now - _shakeStart) / _shakeDuration;
            if (remaining <= 0f)
            {
                StopShake();
                return;
            }
            ShakeTarget.localPosition = _shakeBase + (Vector3)(UnityEngine.Random.insideUnitCircle * (_shakeStrength * remaining));
        }

        private void StopShake()
        {
            if (!_shaking) return;
            _shaking = false;
            ShakeTarget.localPosition = _shakeBase;
        }

        #endregion

        #region Sound

        private void PlaySound(int index)
        {
            SoundSO sound = _profile.RevealSound;
            if (sound == null) return;

            if (_ascendingPitch)
            {
                AudioClip clip = sound.GetClip();
                if (clip == null) return;

                // One source per icon so a ringing note is not re-pitched by the next one
                AudioSource source = GetAudioSource(index);
                AudioConfigSO config = AudioManager.Config;
                source.outputAudioMixerGroup = sound.Output != null ? sound.Output : config != null ? config.UIGroup : null;
                source.pitch = _profile.BasePitch + _profile.PitchStep * index;
                source.PlayOneShot(clip, sound.GetVolume());
                return;
            }

            if (!_sfxResolved)
            {
                _sfxManager = ServiceLocator.GetService<SFXManager>();
                _sfxResolved = true;
            }
            if (_sfxManager)
            {
                _sfxManager.PlayUI(sound);
            }
        }

        private AudioSource GetAudioSource(int index)
        {
            _audioSources ??= new AudioSource[_slots.Count];
            if (_audioSources[index] == null)
            {
                AudioSource source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                _audioSources[index] = source;
            }
            return _audioSources[index];
        }

        #endregion

        #region Setup

        private void EnsureInitialized()
        {
            if (_icons != null) return;

            if (_slots.RemoveAll(slot => slot == null) > 0)
            {
                MUPLogger.Warning($"[{name}] UIRevealSequence had empty slot entries, they were ignored.", this);
            }

            int count = _slots.Count;
            _icons = new RectTransform[count];
            _iconImages = new Image[count];
            _slotBaseScales = new Vector3[count];
            _slotBaseRotations = new Quaternion[count];
            _revealed = new bool[count];
            _idleStartTimes = new float[count];
            _spinAngles = new float[count];

            for (int i = 0; i < count; i++)
            {
                Image slot = _slots[i];
                if (_offSprite != null)
                {
                    slot.sprite = _offSprite;
                }
                _slotBaseScales[i] = slot.rectTransform.localScale;
                _slotBaseRotations[i] = slot.rectTransform.localRotation;
                _iconImages[i] = GetOrCreateIcon(slot);
                _icons[i] = _iconImages[i].rectTransform;
            }
            // Here and not in Awake, which would erase a Play or a ShowImmediate called before it.
            ApplyResetPose();
        }

        // Reuses a child named IconName (authored in the prefab) or creates one stretched over the slot.
        private Image GetOrCreateIcon(Image slot)
        {
            Transform existing = slot.transform.Find(IconName);
            Image icon = existing ? existing.GetComponent<Image>() : null;
            if (icon == null)
            {
                var go = new GameObject(IconName, typeof(RectTransform), typeof(Image));
                go.layer = slot.gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(slot.transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                icon = go.GetComponent<Image>();
                icon.preserveAspect = slot.preserveAspect;
                icon.sprite = _onSprite != null ? _onSprite : slot.sprite;
            }
            else if (_onSprite != null)
            {
                icon.sprite = _onSprite;
            }
            icon.raycastTarget = false;
            return icon;
        }

        private void EnsureSparklePool()
        {
            if (_sparklePool != null) return;

            RectTransform layer = EffectsLayer;
            var template = new GameObject(SparkleName, typeof(RectTransform), typeof(Image));
            template.layer = layer.gameObject.layer;
            template.SetActive(false);
            template.transform.SetParent(layer, false);
            var image = template.GetComponent<Image>();
            image.raycastTarget = false;
            // Without an Effects Layer, the sparkles live in the row: its LayoutGroup must not make room for them.
            template.AddComponent<LayoutElement>().ignoreLayout = true;

            _sparklePool = new MUP_ObjectPool<Image>();
            _sparklePool.Initialize(SparklePoolBaseSize, SparklePoolMaxSize, 0, layer, image);
        }

        #endregion
    }
}
