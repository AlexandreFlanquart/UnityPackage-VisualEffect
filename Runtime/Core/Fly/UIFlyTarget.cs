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
        private RestScale _restScale;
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
            _restScale = RestScale.Share(PunchTarget);
            // The first registration waits for Start so the service has run its Awake
            if (_started)
            {
                Register();
            }
        }

        private void OnDisable()
        {
            StopPunch();
            _restScale.Release();
            if (_service)
            {
                _service.UnregisterTarget(this);
            }
        }

        // Called by a service that starts after this target (new scene, target kept from the previous one).
        internal void Register(UIFlyService service)
        {
            _service = service;
            _service.RegisterTarget(this);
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
            _ = PunchAsync(scale, duration, unscaledTime);
        }

        private async Awaitable PunchAsync(float scale, float duration, bool unscaledTime)
        {
            var cts = new CancellationTokenSource();
            _punchCts = cts;
            try
            {
                await UITween.Run(duration,
                                  t => _restScale.Apply(1f + (scale - 1f) * Mathf.Sin(t * HalfTurn)),
                                  EaseType.Linear, unscaledTime, cts.Token);
                StopPunch();
            }
            catch (OperationCanceledException)
            {
                // StopPunch restores the base scale
            }
            finally
            {
                if (_punchCts == cts) _punchCts = null;
                cts.Dispose();
            }
        }

        private void StopPunch()
        {
            if (_punchCts == null)
            {
                return;
            }

            CancellationTokenSource running = _punchCts;
            _punchCts = null;
            running.Cancel();
            _restScale.Apply(1f);
        }
    }
}
