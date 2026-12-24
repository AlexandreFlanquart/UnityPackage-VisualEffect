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
        public static Awaitable ToAwaitable(this Tween tween, CancellationToken cancellationToken = default) =>
            tween.ToAwaitable(false, cancellationToken);

        /// <summary>
        /// Same, for a tween that ends on the pose it started from when <paramref name="returnToRest"/> is true:
        /// cancelled, it goes back to that pose instead of staying halfway.
        /// </summary>
        internal static async Awaitable ToAwaitable(this Tween tween, bool returnToRest, CancellationToken cancellationToken)
        {
            if (tween == null || !tween.IsActive())
            {
                return;
            }
            if (cancellationToken.IsCancellationRequested)
            {
                tween.Kill();
                cancellationToken.ThrowIfCancellationRequested();
            }

            var completionSource = new AwaitableCompletionSource();
            TweenCallback complete = () => completionSource.TrySetResult();
            // onKill fires on both natural completion and manual kill (including SetLink destruction).
            // Added, not set: the game may have its own.
            tween.onKill += complete;

            CancellationTokenRegistration registration = default;
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.Register(() =>
                {
                    if (tween.IsActive())
                    {
                        // DOTween calls onKill while the tween is still in its list: a caller resumed there that kills
                        // the same target would corrupt that list. Resume it once the kill is over.
                        tween.onKill -= complete;
                        // End of a loop: works for endless loops too, unlike Complete().
                        bool targetDestroyed = tween.target is Object target && target == null;
                        if (returnToRest && !targetDestroyed) tween.Goto(tween.Duration(false));
                        tween.Kill();
                    }
                    completionSource.TrySetResult();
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
