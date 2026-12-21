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
        [Tooltip("Seconds to roll from the start value to the target value.")]
        [SerializeField, Min(0f)] private float _duration = 0.8f;

        [Tooltip("Ease of the roll (OutCubic slows down on the last numbers).")]
        [SerializeField] private EaseType _ease = EaseType.OutCubic;

        [Tooltip("TextMeshPro format; {0} is the value (e.g. \"+{0} XP\", \"{0}/3\").")]
        [SerializeField] private string _format = "{0}";

        [Tooltip("Scale multiplier of the punch once the target is reached (1 = no punch).")]
        [SerializeField, Min(1f)] private float _punchScale = 1.25f;

        [Tooltip("Seconds of the punch (grow then back).")]
        [SerializeField, Min(0f)] private float _punchDuration = 0.2f;

        [Tooltip("Ignore Time.timeScale (keeps counting while the game is paused).")]
        [SerializeField] private bool _unscaledTime = true;

        private TMP_Text _text;
        private Vector3 _baseScale;
        private int _value;
        private bool _counting;

        /// <summary>Value currently displayed.</summary>
        public int Value => _value;

        private void Awake()
        {
            _text = GetComponent<TMP_Text>();
            _baseScale = transform.localScale;
        }

        private void OnDisable()
        {
            transform.localScale = _baseScale;
        }

        /// <summary>Displays <paramref name="value"/> at once.</summary>
        public void SetValue(int value)
        {
            _value = value;
            _text.SetText(_format, value);
        }

        /// <summary>
        /// Rolls the displayed value from <paramref name="from"/> to <paramref name="to"/>, then punches.
        /// A cancellation shows <paramref name="to"/> at once and throws <see cref="OperationCanceledException"/>.
        /// </summary>
        public async Awaitable CountTo(int from, int to, CancellationToken cancellationToken = default)
        {
            _counting = true;
            SetValue(from);
            try
            {
                await UITween.Run(_duration, t =>
                {
                    int shown = Mathf.RoundToInt(Mathf.LerpUnclamped(from, to, t));
                    if (shown != _value)
                    {
                        SetValue(shown);
                    }
                }, _ease, _unscaledTime, cancellationToken);

                if (_punchScale > 1f && _punchDuration > 0f)
                {
                    await UITween.Run(_punchDuration,
                                      t => transform.localScale = _baseScale * (1f + (_punchScale - 1f) * Mathf.Sin(Mathf.PI * t)),
                                      EaseType.Linear, _unscaledTime, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                // Never leave a wrong number on screen
                SetValue(to);
                throw;
            }
            finally
            {
                _counting = false;
                transform.localScale = _baseScale;
            }
        }

        /// <summary>Rolls from the displayed value to <paramref name="to"/>.</summary>
        public Awaitable CountTo(int to, CancellationToken cancellationToken = default) => CountTo(_value, to, cancellationToken);

        /// <summary>True while a count is running.</summary>
        public bool IsCounting => _counting;
    }
}
