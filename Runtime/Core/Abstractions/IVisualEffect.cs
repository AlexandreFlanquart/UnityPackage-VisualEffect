using System.Threading;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Common contract for every visual effect (tween preset, animation clip, FEEL player...).
    /// Callers never need to know how the effect is implemented.
    /// </summary>
    public interface IVisualEffect
    {
        /// <summary>
        /// Plays the effect on the given target. The returned Awaitable completes when the effect ends.
        /// </summary>
        /// <param name="target">GameObject the effect is applied to.</param>
        /// <param name="cancellationToken">Cancels the effect (kills the underlying tween/animation).</param>
        Awaitable Play(GameObject target, CancellationToken cancellationToken = default);

        /// <summary>
        /// Stops the effect currently running on the given target.
        /// </summary>
        void Stop(GameObject target);
    }
}
