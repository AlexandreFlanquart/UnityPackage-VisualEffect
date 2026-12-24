using System;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Freezes the game for a few hundredths of a second to give weight to an impact. Single owner of
    /// <see cref="Time.timeScale"/> for hit-stops: overlapping calls merge instead of fighting over it.
    /// Ignored while the game is paused; call <see cref="Cancel"/> before pausing or changing timeScale yourself.
    /// </summary>
    public static class HitStop
    {
        /// <summary>Default freeze, in real seconds.</summary>
        public const float DefaultDuration = 0.06f;

        /// <summary>Default timeScale during the freeze: almost still, so particles and poses keep a hint of motion.</summary>
        public const float DefaultTimeScale = 0.05f;

        // Overlapping hits cannot hold the freeze longer than this, or a rapid-fire weapon would lock the game.
        private const float MaxDuration = 0.2f;

        // A full stop looks the same at this scale, and stays distinct from a pause (0) set by the game meanwhile.
        private const float MinTimeScale = 0.001f;

        private static float _startTime;
        private static float _endTime;
        private static float _previousScale;
        private static float _appliedScale;

        /// <summary>True while a hit-stop is running.</summary>
        public static bool IsActive { get; private set; }

        /// <summary>
        /// Freezes the game for <paramref name="duration"/> real seconds (0.2 at most). During a hit-stop, the longest
        /// duration and the strongest slow-down win.
        /// </summary>
        public static void Play(float duration = DefaultDuration, float timeScale = DefaultTimeScale)
        {
            if (duration <= 0f) return;

            timeScale = Mathf.Max(timeScale, MinTimeScale);
            // Not unscaledTime: during a physics step (OnCollisionEnter) it gives the time of the step, late on the frame.
            float now = Time.realtimeSinceStartup;
            if (IsActive)
            {
                // The game changed timeScale during the freeze (pause...): it owns the time now.
                if (!OwnsTimeScale()) return;
                _endTime = Mathf.Min(Mathf.Max(_endTime, now + duration), _startTime + MaxDuration);
                Apply(Mathf.Min(_appliedScale, timeScale));
                return;
            }

            if (Time.timeScale <= timeScale) return;

            MUPLogger.Info($"HitStop: {duration:0.00}s at x{timeScale:0.00}.", editorOnly: true);
            _startTime = now;
            _endTime = now + Mathf.Min(duration, MaxDuration);
            _previousScale = Time.timeScale;
            IsActive = true;
            Apply(timeScale);
            _ = WaitForEnd();
        }

        /// <summary>Ends the hit-stop now and restores timeScale. Does nothing when none is running.</summary>
        public static void Cancel()
        {
            if (!IsActive) return;
            IsActive = false;
            if (OwnsTimeScale()) Time.timeScale = _previousScale;
        }

        private static async Awaitable WaitForEnd()
        {
            try
            {
                while (IsActive && Time.realtimeSinceStartup < _endTime)
                {
                    await Awaitable.NextFrameAsync(Application.exitCancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                // Leaving Play mode.
            }
            Cancel();
        }

        private static void Apply(float timeScale)
        {
            Time.timeScale = timeScale;
            // Read back: the comparison in OwnsTimeScale must use the value the engine stored.
            _appliedScale = Time.timeScale;
        }

        private static bool OwnsTimeScale() => Mathf.Approximately(Time.timeScale, _appliedScale);

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => IsActive = false;
    }
}
