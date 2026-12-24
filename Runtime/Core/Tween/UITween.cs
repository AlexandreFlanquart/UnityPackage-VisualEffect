using System;
using System.Threading;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Standard easing curves (https://easings.net), selectable from the Inspector.
    /// </summary>
    public enum EaseType
    {
        Linear,
        InQuad,
        OutQuad,
        InOutQuad,
        InCubic,
        OutCubic,
        InOutCubic,
        InBack,
        OutBack,
        InOutBack,
        OutElastic,
        OutBounce
    }

    /// <summary>
    /// Dependency-free awaitable tween: drives a normalized 0..1 value through an ease.
    /// Runs on unscaled time by default so UI feedback keeps playing while the game is paused.
    /// </summary>
    public static class UITween
    {
        private const float BackOvershoot = 1.70158f;
        private const float BackInOutOvershoot = BackOvershoot * 1.525f;
        private const float ElasticPeriod = 2f * Mathf.PI / 3f;
        private const float BounceStrength = 7.5625f;
        private const float BounceDivider = 2.75f;

        // Longest step of one frame in unscaled time (20 fps). The frame that opens a screen is often a slow one:
        // without this limit, a 300 ms hitch swallows a 300 ms animation and the screen pops in.
        internal const float MaxUnscaledStep = 0.05f;

        /// <summary>
        /// Calls <paramref name="apply"/> every frame with the eased progress, then once with 1.
        /// In unscaled time, a slow frame delays the tween instead of making it jump.
        /// A cancellation stops the tween where it is and throws <see cref="OperationCanceledException"/>.
        /// </summary>
        public static async Awaitable Run(float duration, Action<float> apply, EaseType ease = EaseType.OutCubic,
                                          bool unscaledTime = true, CancellationToken cancellationToken = default)
        {
            if (duration > 0f)
            {
                for (float t = 0f; t < 1f; t += (unscaledTime ? Mathf.Min(Time.unscaledDeltaTime, MaxUnscaledStep) : Time.deltaTime) / duration)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    apply(Evaluate(ease, t));
                    await Awaitable.NextFrameAsync(cancellationToken);
                }
            }

            apply(1f);
        }

        /// <summary>
        /// Same as <see cref="Run(float, Action{float}, EaseType, bool, CancellationToken)"/> with an
        /// Inspector-authored curve instead of a preset ease (a null curve falls back to linear).
        /// </summary>
        public static async Awaitable Run(float duration, Action<float> apply, AnimationCurve curve,
                                          bool unscaledTime = true, CancellationToken cancellationToken = default)
        {
            await Run(duration, t => apply(curve != null ? curve.Evaluate(t) : t), EaseType.Linear,
                      unscaledTime, cancellationToken);
        }

        /// <summary>
        /// Eased value of <paramref name="t"/> (clamped to 0..1). Back and Elastic overshoot past 1.
        /// </summary>
        public static float Evaluate(EaseType ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case EaseType.InQuad: return t * t;
                case EaseType.OutQuad: return 1f - (1f - t) * (1f - t);
                case EaseType.InOutQuad: return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
                case EaseType.InCubic: return t * t * t;
                case EaseType.OutCubic: return 1f - Mathf.Pow(1f - t, 3f);
                case EaseType.InOutCubic: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
                case EaseType.InBack: return (BackOvershoot + 1f) * t * t * t - BackOvershoot * t * t;
                case EaseType.OutBack:
                    return 1f + (BackOvershoot + 1f) * Mathf.Pow(t - 1f, 3f) + BackOvershoot * Mathf.Pow(t - 1f, 2f);
                case EaseType.InOutBack:
                    return t < 0.5f
                        ? Mathf.Pow(2f * t, 2f) * ((BackInOutOvershoot + 1f) * 2f * t - BackInOutOvershoot) / 2f
                        : (Mathf.Pow(2f * t - 2f, 2f) * ((BackInOutOvershoot + 1f) * (t * 2f - 2f) + BackInOutOvershoot) + 2f) / 2f;
                case EaseType.OutElastic:
                    if (t <= 0f || t >= 1f) return t;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * ElasticPeriod) + 1f;
                case EaseType.OutBounce: return OutBounce(t);
                default: return t;
            }
        }

        private static float OutBounce(float t)
        {
            if (t < 1f / BounceDivider) return BounceStrength * t * t;
            if (t < 2f / BounceDivider)
            {
                t -= 1.5f / BounceDivider;
                return BounceStrength * t * t + 0.75f;
            }
            if (t < 2.5f / BounceDivider)
            {
                t -= 2.25f / BounceDivider;
                return BounceStrength * t * t + 0.9375f;
            }
            t -= 2.625f / BounceDivider;
            return BounceStrength * t * t + 0.984375f;
        }
    }
}
