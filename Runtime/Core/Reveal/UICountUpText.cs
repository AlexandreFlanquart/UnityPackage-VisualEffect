using System;
using System.Threading;
using TMPro;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Animated integer counter on a TextMeshPro text (score, "+30 XP", flowers...): rolls from one value
    /// to another with an ease, then punches its scale. Formats without allocation (TMP SetText).
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class UICountUpText : MonoBehaviour
    {
        // SetText goes through a float, exact up to 7 digits.
        private const int MaxSetTextValue = 9999999;

        [Tooltip("Seconds to roll from the start value to the target value.")]
        [SerializeField, Min(0f)] private float _duration = 0.8f;

        [Tooltip("Ease of the roll (OutCubic slows down on the last numbers).")]
        [SerializeField] private EaseType _ease = EaseType.OutCubic;

        [Tooltip("TextMeshPro format; {0} is the value (e.g. \"+{0} XP\", \"{0}/3\", \"{0:000}\" for leading zeros).")]
        [SerializeField] private string _format = "{0}";

        [Tooltip("Scale multiplier of the punch once the target is reached (1 = no punch).")]
        [SerializeField, Min(1f)] private float _punchScale = 1.25f;

        [Tooltip("Seconds of the punch (grow then back).")]
        [SerializeField, Min(0f)] private float _punchDuration = 0.2f;

        [Tooltip("Ignore Time.timeScale (keeps counting while the game is paused).")]
        [SerializeField] private bool _unscaledTime = true;

        private TMP_Text _text;
        private RestScale _restScale;
        private bool _punching;
        private int _value;
        private CancellationTokenSource _cts;

        /// <summary>Value currently displayed.</summary>
        public int Value => _value;

        // Read on demand: a popup often fills its counter before the first activation.
        private TMP_Text Text => _text != null ? _text : _text = GetComponent<TMP_Text>();

        private void OnEnable() => _restScale ??= RestScale.Share(transform);

        private void OnDisable()
        {
            EndPunch();
            _restScale.Release();
            _restScale = null;
        }

        /// <summary>Displays <paramref name="value"/> at once and stops the running count.</summary>
        public void SetValue(int value)
        {
            CancellationTokenSource running = _cts;
            _cts = null;
            running?.Cancel();
            EndPunch();
            Display(value);
        }

        /// <summary>
        /// Rolls the displayed value from <paramref name="from"/> to <paramref name="to"/>, then punches. Completes early
        /// if a newer count or <see cref="SetValue"/> replaces it.
        /// A cancellation shows <paramref name="to"/> at once and throws <see cref="OperationCanceledException"/>.
        /// </summary>
        public async Awaitable CountTo(int from, int to, CancellationToken cancellationToken = default)
        {
            SetValue(from);
            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            _cts = cts;
            try
            {
                await UITween.Run(_duration, t =>
                {
                    // In double, exact for every int
                    int shown = (int)Math.Round(from + ((double)to - from) * t);
                    if (shown != _value)
                    {
                        Display(shown);
                    }
                }, _ease, _unscaledTime, cts.Token);

                if (_punchScale > 1f && _punchDuration > 0f && isActiveAndEnabled)
                {
                    // Counting from the OnEnable of another component: ours may not have run yet.
                    _restScale ??= RestScale.Share(transform);
                    _punching = true;
                    await UITween.Run(_punchDuration, ApplyPunch, EaseType.Linear, _unscaledTime, cts.Token);
                }
            }
            catch (OperationCanceledException)
            {
                if (_cts == cts)
                {
                    // Never leave a wrong number on screen
                    if (cancellationToken.IsCancellationRequested) Display(to);
                    throw;
                }
                // Replaced. The cancellation resumes this code inside the new call: let it finish first.
                await Awaitable.NextFrameAsync();
            }
            finally
            {
                if (_cts == cts)
                {
                    _cts = null;
                    EndPunch();
                }
                cts.Dispose();
            }
        }

        /// <summary>Rolls from the displayed value to <paramref name="to"/>.</summary>
        public Awaitable CountTo(int to, CancellationToken cancellationToken = default) => CountTo(_value, to, cancellationToken);

        /// <summary>True while a count is running.</summary>
        public bool IsCounting => _cts != null;

        private void Display(int value)
        {
            _value = value;
            if (value > MaxSetTextValue || value < -MaxSetTextValue) Text.text = string.Format(_format, value);
            else Text.SetText(_format, value);
        }

        private void ApplyPunch(float t)
        {
            // The count goes on while the object is disabled, its scale does not.
            if (_punching) _restScale.Apply(1f + (_punchScale - 1f) * Mathf.Sin(Mathf.PI * t));
        }

        private void EndPunch()
        {
            if (!_punching) return;
            _punching = false;
            _restScale.Apply(1f);
        }
    }
}
