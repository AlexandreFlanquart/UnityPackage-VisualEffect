using System.Threading;
using DG.Tweening;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Base class for DOTween-backed one-shot effects. Handles the shared settings
    /// (duration, delay, ease, loops, timescale) and the tween lifecycle (link, await, kill).
    /// </summary>
    public abstract class TweenEffectSO : VisualEffectSO
    {
        [Header("Timing")]
        [SerializeField] private float _duration = 0.3f;
        [SerializeField] private float _delay;
        [Tooltip("Play even when Time.timeScale is 0 (menus, pause).")]
        [SerializeField] private bool _ignoreTimeScale;

        [Header("Easing & Loops")]
        [SerializeField] private Ease _ease = Ease.OutQuad;
        [Tooltip("Number of loops (-1 = infinite).")]
        [SerializeField] private int _loops = 1;
        [SerializeField] private LoopType _loopType = LoopType.Restart;

        /// <summary>Tween duration in seconds (one loop).</summary>
        protected float Duration => _duration;

        /// <summary>
        /// Creates the raw tween for this effect. Return null when the target is not compatible.
        /// </summary>
        protected abstract Tween CreateTween(GameObject target);

        /// <inheritdoc />
        public override async Awaitable Play(GameObject target, CancellationToken cancellationToken = default)
        {
            if (target == null)
            {
                MUPLogger.Warning($"[{name}] Play called with a null target.", this);
                return;
            }

            Tween tween = CreateTween(target);
            if (tween == null)
            {
                MUPLogger.Warning($"[{name}] No compatible component found on '{target.name}'.", target);
                return;
            }

            MUPLogger.Info($"[{name}] Play on '{target.name}'.", target, editorOnly: true);

            tween.SetEase(_ease)
                 .SetDelay(_delay)
                 .SetLoops(_loops, _loopType)
                 .SetUpdate(_ignoreTimeScale)
                 .SetId(target)      // lets Stop(target) kill it
                 .SetLink(target);   // safety: kill the tween if the target is destroyed

            await tween.ToAwaitable(cancellationToken);
        }

        /// <summary>
        /// Kills every tween started by this package on the given target.
        /// </summary>
        public override void Stop(GameObject target)
        {
            if (target == null)
            {
                return;
            }
            DOTween.Kill(target);
        }
    }
}
