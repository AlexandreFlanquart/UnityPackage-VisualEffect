using System;
using System.Threading;
using MyUnityPackage.Toolkit;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// "3, 2, 1" before a round, on a TextMeshPro text: each number pops in and stays the same time. The text is hidden
    /// before the first number and after the last one.
    /// </summary>
    [AddComponentMenu("MyUnityPackage/Visual Effects/UI Countdown")]
    [RequireComponent(typeof(TMP_Text))]
    public class UICountdown : MonoBehaviour
    {
        [Tooltip("Seconds each number stays, its appearance included.")]
        [SerializeField, Min(0f)] private float _stepSeconds = 0.7f;

        [Tooltip("Scale a number appears at before it settles to its own size (1 = no pop).")]
        [SerializeField, Min(0f)] private float _popScale = 1.5f;

        [Tooltip("Seconds of the pop.")]
        [SerializeField, Min(0f)] private float _popDuration = 0.25f;

        [Tooltip("Ease of the pop. OutBack goes slightly past the size and comes back, OutCubic does not.")]
        [SerializeField] private EaseType _popEase = EaseType.OutBack;

        [Tooltip("On: goes on while the game is paused (Time.timeScale at 0).")]
        [SerializeField] private bool _ignoreTimeScale;

        [Tooltip("Raised when a number appears, with that number. For the sound of the countdown.")]
        [SerializeField] private UnityEvent<int> _onStep = new UnityEvent<int>();

        private TMP_Text _text;
        private RestScale _restScale;
        private CancellationTokenSource _cts;

        /// <summary>Raised when a number appears, with that number.</summary>
        public event Action<int> Step;

        /// <summary>Seconds each number stays.</summary>
        public float StepSeconds => _stepSeconds;

        /// <summary>True while a countdown is running.</summary>
        public bool IsCounting => _cts != null;

        private TMP_Text Text => _text != null ? _text : _text = GetComponent<TMP_Text>();

        private void Awake()
        {
            if (!IsCounting) Text.enabled = false;
        }

        private void OnEnable() => _restScale ??= RestScale.Share(transform);

        private void OnDisable()
        {
            Stop();
            _restScale?.Release();
            _restScale = null;
        }

        /// <summary>
        /// Counts from <paramref name="from"/> to 1 and completes when the text is hidden again; 0 completes at once.
        /// Not reaching the end is always an <see cref="OperationCanceledException"/>, so the code that follows never starts
        /// a round the player has left: <see cref="Stop"/>, a newer countdown, a deactivation or a cancelled token.
        /// </summary>
        public async Awaitable Play(int from, CancellationToken cancellationToken = default)
        {
            gameObject.SetActive(true);
            if (!gameObject.activeInHierarchy || !enabled)
            {
                MUPLogger.Warning($"UICountdown '{name}' is disabled or under an inactive parent, countdown cancelled.", this);
                throw new OperationCanceledException();
            }

            // After the activation: another component may have started a countdown in its OnEnable.
            Stop();
            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _cts = cts;
            // Played from the Awake or OnEnable of another component: ours may not have run yet.
            _restScale ??= RestScale.Share(transform);
            float pop = Mathf.Min(_popDuration, _stepSeconds);
            try
            {
                cts.Token.ThrowIfCancellationRequested();
                for (int number = from; number > 0; number--)
                {
                    Show(number);
                    // A listener of the step may have stopped the countdown, and a tween of 0 second checks no token.
                    cts.Token.ThrowIfCancellationRequested();
                    await UITween.Run(pop, t => _restScale.Apply(Mathf.LerpUnclamped(_popScale, 1f, t)), _popEase,
                                      _ignoreTimeScale, cts.Token);
                    await UITween.Run(_stepSeconds - pop, _ => { }, EaseType.Linear, _ignoreTimeScale, cts.Token);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped or replaced. The cancellation resumes this code inside that call: let it finish before the
                // caller goes on.
                if (_cts != cts) await Awaitable.NextFrameAsync();
                throw;
            }
            finally
            {
                if (_cts == cts)
                {
                    _cts = null;
                    Hide();
                }
                cts.Dispose();
            }
        }

        /// <summary>Hides the text at once. The code awaiting <see cref="Play"/> gets an OperationCanceledException.</summary>
        public void Stop()
        {
            if (_cts == null) return;
            CancellationTokenSource running = _cts;
            _cts = null;
            running.Cancel();
            Hide();
        }

        private void Show(int number)
        {
            Text.SetText("{0}", number);
            Text.enabled = true;
            _onStep.Invoke(number);
            Step?.Invoke(number);
        }

        private void Hide()
        {
            Text.enabled = false;
            _restScale.Apply(1f);
        }
    }
}
