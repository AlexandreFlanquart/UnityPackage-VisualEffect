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
        [Tooltip("Count the delays even when Time.timeScale is 0 (menus, pause). Each effect has its own setting.")]
        [SerializeField] private bool _ignoreTimeScale;

        /// <summary>
        /// Plays the steps in order. The sequence ends, without starting its next step, when it is stopped, played
        /// again on the target, or when one of its steps is stopped or replaced from outside.
        /// </summary>
        public override Awaitable Play(GameObject target, CancellationToken cancellationToken = default) =>
            RunningEffects.Play(this, target, this, PlaySteps, cancellationToken);

        private async Awaitable PlaySteps(GameObject target, CancellationToken cancellationToken)
        {
            MUPLogger.Info($"[{name}] Playing sequence ({_steps.Count} step(s)) on '{target.name}'.", target, editorOnly: true);

            var runningGroup = new List<Awaitable>();
            foreach (Step step in _steps)
            {
                if (step.effect == null)
                {
                    continue;
                }

                // A non-joined step waits for the whole previous group first.
                if (!step.joinWithPrevious && runningGroup.Count > 0)
                {
                    await AwaitableUtility.WhenAll(runningGroup);
                    runningGroup.Clear();
                }

                // Destroyed by the game while a step was playing.
                if (target == null)
                {
                    break;
                }

                runningGroup.Add(PlayStep(step, target, cancellationToken));
            }

            await AwaitableUtility.WhenAll(runningGroup);
        }

        private async Awaitable PlayStep(Step step, GameObject target, CancellationToken cancellationToken)
        {
            if (step.delay > 0f)
            {
                await UITween.Run(step.delay, _ => { }, EaseType.Linear, _ignoreTimeScale, cancellationToken);
                if (target == null)
                {
                    return;
                }
            }
            await step.effect.Play(target, cancellationToken);
        }

        /// <summary>
        /// Stops the sequence on the target, with the step being played. Does nothing if it is not playing there.
        /// </summary>
        public override void Stop(GameObject target) => RunningEffects.Stop(this, target);
    }
}
