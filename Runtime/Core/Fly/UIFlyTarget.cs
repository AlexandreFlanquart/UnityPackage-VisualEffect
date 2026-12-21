using System;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// HUD element that flying icons can be sent to by id (XP bar, a slot of an item list...).
    /// Registers itself with the <see cref="UIFlyService"/> while enabled and punches on each arrival.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class UIFlyTarget : MonoBehaviour
    {
        private const float HalfTurn = Mathf.PI;

        [Tooltip("Id used by UIFlyService.Fly to find this target (e.g. \"xp\", \"flower_red\"). Must be unique among enabled targets.")]
        [SerializeField] private string _id;

        [Tooltip("Transform scaled when an icon arrives. Leave empty to punch this object.")]
        [SerializeField] private RectTransform _punchTarget;

        private UIFlyService _service;
        private bool _started;
        private Vector3 _baseScale;
        private CancellationTokenSource _punchCts;

        /// <summary>Id this target is registered under.</summary>
        public string Id => _id;

        /// <summary>Where the icons fly to.</summary>
        public RectTransform RectTransform => (RectTransform)transform;

        private RectTransform PunchTarget => _punchTarget ? _punchTarget : RectTransform;

        private void Start()
        {
            _started = true;
            Register();
        }

        private void OnEnable()
        {
            _baseScale = PunchTarget.localScale;
            // The first registration waits for Start so the service has run its Awake
            if (_started)
            {
                Register();
            }
        }

        private void OnDisable()
        {
            StopPunch();
            if (_service)
            {
                _service.UnregisterTarget(this);
            }
        }

        private void OnDestroy()
        {
            _punchCts?.Dispose();
            _punchCts = null;
        }

        private void Register()
        {
            if (_service == null)
            {
                _service = ServiceLocator.GetService<UIFlyService>();
            }

            if (_service)
            {
                _service.RegisterTarget(this);
            }
            else
            {
                MUPLogger.Warning($"UIFlyTarget '{_id}': no UIFlyService in the scene.", this);
            }
        }

        /// <summary>
        /// Briefly scales the punch target up and back (restarts if a punch is already running).
        /// </summary>
        public void Punch(float scale, float duration, bool unscaledTime = true)
        {
            if (!isActiveAndEnabled || duration <= 0f || Mathf.Approximately(scale, 1f))
            {
                return;
            }

            StopPunch();
            _punchCts = new CancellationTokenSource();
            _ = PunchAsync(scale, duration, unscaledTime, _punchCts.Token);
        }

        private async Awaitable PunchAsync(float scale, float duration, bool unscaledTime, CancellationToken cancellationToken)
        {
            RectTransform target = PunchTarget;
            try
            {
                await UITween.Run(duration,
                                  t => target.localScale = _baseScale * (1f + (scale - 1f) * Mathf.Sin(t * HalfTurn)),
                                  EaseType.Linear, unscaledTime, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // StopPunch restores the base scale
            }
        }

        private void StopPunch()
        {
            if (_punchCts == null)
            {
                return;
            }

            _punchCts.Cancel();
            _punchCts.Dispose();
            _punchCts = null;
            PunchTarget.localScale = _baseScale;
        }
    }
}
