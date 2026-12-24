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

        private RestScale _restScale;
        private Quaternion _restRotation;
        private Vector3 _restPosition;
        private bool _wiggling;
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
            if (_stopOnClick && _button != null) _button.onClick.AddListener(Stop);
            _restScale = RestScale.Share(Target);
            _restRotation = Target.localRotation;

            _cts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            _ = Loop(_cts.Token);
        }

        private void OnDisable()
        {
            if (_button != null) _button.onClick.RemoveListener(Stop);
            Stop();
            _restScale.Release();
        }

        /// <summary>Stops wiggling until the object is enabled again.</summary>
        public void Stop()
        {
            if (_cts == null) return;
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
            if (!_wiggling) return;
            _wiggling = false;
            _restScale.Apply(1f);
            if (_style == WiggleStyle.Buzz) Target.localPosition = _restPosition;
            else Target.localRotation = _restRotation;
        }

        private async Awaitable Loop(CancellationToken token)
        {
            try
            {
                await Wait(_initialDelay, token);
                while (!token.IsCancellationRequested)
                {
                    await Wiggle(token);
                    await Wait(_interval - _duration, token);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped, disabled or destroyed: Stop() restored the pose.
            }
        }

        // In real time like the wiggle, so a menu opened during a pause still calls the player. Lasts one frame at least.
        private async Awaitable Wait(float seconds, CancellationToken token)
        {
            float end = Time.unscaledTime + seconds;
            do
            {
                await Awaitable.NextFrameAsync(token);
                _restScale.Follow();
            }
            while (Time.unscaledTime < end);
        }

        private async Awaitable Wiggle(CancellationToken token)
        {
            // Read at each wiggle: a layout places the element after its activation.
            _restPosition = Target.localPosition;
            _wiggling = true;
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
                _restScale.Apply(1f + _pop * fade);
            }, EaseType.Linear, cancellationToken: token);
            _wiggling = false;
        }
    }
}
