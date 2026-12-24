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
        [Tooltip("Ignored by Shake and Punch, which have their own curve.")]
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

        /// <summary>
        /// True when the tween ends on the pose it started from (shake, punch, "from"): interrupted, it goes back to that
        /// pose. Left halfway, the target would keep it, and the next play would take it for the rest pose.
        /// </summary>
        protected virtual bool ReturnsToRest => false;

        /// <summary>
        /// What the effect occupies on its target: a new play replaces the one with the same channel.
        /// </summary>
        private protected virtual object Channel => GetType();

        /// <summary>
        /// Plays the effect, replacing the one of the same type already running on the target. Stopped or replaced, it
        /// completes normally; cancelled through its token, it throws OperationCanceledException.
        /// </summary>
        public override Awaitable Play(GameObject target, CancellationToken cancellationToken = default) =>
            RunningEffects.Play(this, target, Channel, PlayTween, cancellationToken);

        private protected virtual async Awaitable PlayTween(GameObject target, CancellationToken cancellationToken)
        {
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
                 .SetId(target)      // lets the game reach it with DOTween.Kill(target)
                 .SetLink(target)    // safety: kill the tween if the target is destroyed
                 .SetAutoKill(true)  // the await ends when the tween is killed, whatever the DOTween settings
                 .Play();

            await tween.ToAwaitable(ReturnsToRest, cancellationToken);
        }

        /// <summary>
        /// Stops this effect on the target, and leaves its other effects alone.
        /// </summary>
        public override void Stop(GameObject target) => RunningEffects.Stop(this, target);
    }
}
