using System;
using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Composite effect: plays child effects in order. Steps flagged "join with previous"
    /// run in parallel with the previous step, letting full transitions be authored as assets.
    /// </summary>
    [CreateAssetMenu(fileName = "EffectSequence", menuName = "MyUnityPackage/Visual Effects/Sequence")]
    public class EffectSequenceSO : VisualEffectSO
    {
        [Serializable]
        private class Step
        {
            [Tooltip("Effect to play (any VisualEffectSO, including another sequence).")]
            public VisualEffectSO effect;
            [Tooltip("Extra delay in seconds before this step starts.")]
            public float delay;
            [Tooltip("Run this step in parallel with the previous one instead of after it.")]
            public bool joinWithPrevious;
        }

        [SerializeField] private List<Step> _steps = new List<Step>();

        /// <inheritdoc />
        public override async Awaitable Play(GameObject target, CancellationToken cancellationToken = default)
        {
            MUPLogger.Info($"[{name}] Playing sequence ({_steps.Count} step(s)) on '{target?.name}'.", target, editorOnly: true);

            var runningGroup = new List<Awaitable>();
            foreach (Step step in _steps)
            {
                if (step.effect == null)
                {
                    continue;
                }
                if (step.effect == this)
                {
                    MUPLogger.Warning($"[{name}] A sequence cannot contain itself, step skipped.", this);
                    continue;
                }

                // A non-joined step waits for the whole previous group first.
                if (!step.joinWithPrevious && runningGroup.Count > 0)
                {
                    await AwaitableUtility.WhenAll(runningGroup);
                    runningGroup.Clear();
                }

                runningGroup.Add(PlayStep(step, target, cancellationToken));
            }

            await AwaitableUtility.WhenAll(runningGroup);
        }

        private async Awaitable PlayStep(Step step, GameObject target, CancellationToken cancellationToken)
        {
            if (step.delay > 0f)
            {
                await Awaitable.WaitForSecondsAsync(step.delay, cancellationToken);
            }
            await step.effect.Play(target, cancellationToken);
        }

        /// <inheritdoc />
        public override void Stop(GameObject target)
        {
            foreach (Step step in _steps)
            {
                if (step.effect != null && step.effect != this)
                {
                    step.effect.Stop(target);
                }
            }
        }
    }
}
