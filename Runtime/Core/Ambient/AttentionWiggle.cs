using System;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Draws the eye to an element by wiggling it briefly at a regular interval while it is enabled
    /// (e.g. a button the player should notice). Optionally stops for good once its Button is clicked;
    /// re-enabling the object starts it again.
    /// </summary>
    public class AttentionWiggle : MonoBehaviour
    {
        /// <summary>Motion of one wiggle.</summary>
        public enum WiggleStyle
        {
            /// <summary>Fast left-right shake, like a vibrating phone.</summary>
            Buzz,
            /// <summary>Swing around the pivot (keep the pivot centered for a balanced swing).</summary>
            Rotate
        }

        [Tooltip("Transform that wiggles. Leave empty to wiggle this object.")]
        [SerializeField] private Transform _target;

        [Tooltip("Buzz = fast left-right shake like a phone vibration; Rotate = swing around the pivot.")]
        [SerializeField] private WiggleStyle _style = WiggleStyle.Buzz;

        [Tooltip("Buzz: horizontal shake distance in local units (pixels on a canvas).")]
        [SerializeField] private float _buzzDistance = 6f;

        [Tooltip("Buzz: number of left-right shakes in one wiggle.")]
        [SerializeField] private float _buzzShakes = 9f;

        [Tooltip("Seconds before the first wiggle after the object is enabled.")]
        [SerializeField] private float _initialDelay = 3f;

        [Tooltip("Seconds between the start of two wiggles.")]
        [SerializeField] private float _interval = 6f;

        [Tooltip("Seconds one wiggle lasts.")]
        [SerializeField] private float _duration = 0.5f;

        [Tooltip("Peak rotation in degrees, fading out over the wiggle.")]
        [SerializeField] private float _angle = 10f;

        [Tooltip("Number of back-and-forth swings in one wiggle.")]
        [SerializeField] private float _swings = 3f;

        [Tooltip("Scale pop at the start of a wiggle, fading out with it (0.08 = 8% bigger).")]
        [SerializeField] private float _pop = 0.08f;

        [Tooltip("Stop wiggling once the Button on this object (or the target) is clicked.")]
        [SerializeField] private bool _stopOnClick = true;

        private Vector3 _restScale;
        private Quaternion _restRotation;
        private Vector3 _restPosition;
        private Button _button;
        private CancellationTokenSource _cts;

        private Transform Target => _target ? _target : transform;

        private void Awake()
        {
            _button = GetComponent<Button>();
            if (_button == null && _target != null) _button = _target.GetComponent<Button>();
        }

        private void OnEnable()
        {
            _restScale = Target.localScale;
            _restRotation = Target.localRotation;
            _restPosition = Target.localPosition;
            if (_stopOnClick && _button != null) _button.onClick.AddListener(Stop);

            _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            _ = Loop(_cts.Token);
        }

        private void OnDisable()
        {
            if (_button != null) _button.onClick.RemoveListener(Stop);
            Stop();
        }

        /// <summary>Stops wiggling until the object is enabled again.</summary>
        public void Stop()
        {
            if (_cts == null) return;
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
            Target.localScale = _restScale;
            Target.localRotation = _restRotation;
            Target.localPosition = _restPosition;
        }

        private async Awaitable Loop(CancellationToken token)
        {
            try
            {
                await Awaitable.WaitForSecondsAsync(_initialDelay, token);
                while (!token.IsCancellationRequested)
                {
                    await Wiggle(token);
                    await Awaitable.WaitForSecondsAsync(Mathf.Max(0f, _interval - _duration), token);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped, disabled or destroyed: Stop() restored the pose.
            }
        }

        private async Awaitable Wiggle(CancellationToken token)
        {
            await UITween.Run(_duration, t =>
            {
                float fade = 1f - t;
                if (_style == WiggleStyle.Buzz)
                {
                    float offset = Mathf.Sin(t * _buzzShakes * 2f * Mathf.PI) * _buzzDistance * fade;
                    Target.localPosition = _restPosition + Vector3.right * offset;
                }
                else
                {
                    float angle = Mathf.Sin(t * _swings * 2f * Mathf.PI) * _angle * fade;
                    Target.localRotation = _restRotation * Quaternion.Euler(0f, 0f, angle);
                }
                Target.localScale = _restScale * (1f + _pop * fade);
            }, EaseType.Linear, cancellationToken: token);
        }
    }
}
