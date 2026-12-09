using System.Threading;
using DG.Tweening;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Bridges DOTween tweens to Unity 6 Awaitable so effects can be awaited and cancelled.
    /// </summary>
    public static class TweenAwaitableExtensions
    {
        /// <summary>
        /// Returns an Awaitable that completes when the tween is killed (completed or stopped).
        /// Cancelling the token kills the tween and throws OperationCanceledException.
        /// </summary>
        public static async Awaitable ToAwaitable(this Tween tween, CancellationToken cancellationToken = default)
        {
            if (tween == null || !tween.IsActive())
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            var completionSource = new AwaitableCompletionSource();
            // OnKill fires on both natural completion and manual kill (including SetLink destruction).
            tween.OnKill(() => completionSource.TrySetResult());

            CancellationTokenRegistration registration = default;
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.Register(() =>
                {
                    if (tween.IsActive())
                    {
                        tween.Kill(false); // triggers OnKill, which completes the awaitable
                    }
                });
            }

            try
            {
                await completionSource.Awaitable;
                cancellationToken.ThrowIfCancellationRequested();
            }
            finally
            {
                registration.Dispose();
            }
        }
    }
}
