using System;
using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Effects being played, with their target. Presets are shared assets that keep no state, so this is where
    /// <see cref="VisualEffectSO.Stop"/> and a newer play find the one to interrupt.
    /// </summary>
    internal static class RunningEffects
    {
        private sealed class Run
        {
            public VisualEffectSO Effect;
            public GameObject Target;
            public object Channel;
            // Sequence this effect is a step of, if any.
            public Run Parent;
            public CancellationTokenSource Cts;
            public CancellationToken Token;
        }

        private static readonly List<Run> Runs = new List<Run>();

        /// <summary>
        /// Runs <paramref name="play"/> on the target, after interrupting what plays there on the same
        /// <paramref name="channel"/>. Stopped or replaced, it completes normally for its caller; only a cancellation of
        /// <paramref name="cancellationToken"/> throws.
        /// </summary>
        public static async Awaitable Play(VisualEffectSO effect, GameObject target, object channel,
                                           Func<GameObject, CancellationToken, Awaitable> play, CancellationToken cancellationToken)
        {
            // Before any change to the target.
            cancellationToken.ThrowIfCancellationRequested();
            if (target == null)
            {
                MUPLogger.Warning($"[{effect.name}] Play called without a target, or on a destroyed one.", effect);
                return;
            }

            // A sequence gives its own token to its steps.
            Run parent = Runs.Find(other => other.Token == cancellationToken);
            for (Run ancestor = parent; ancestor != null; ancestor = ancestor.Parent)
            {
                if (ancestor.Effect != effect) continue;
                MUPLogger.Warning($"[{effect.name}] A sequence cannot contain itself, even through another one: step skipped.", effect);
                return;
            }

            Interrupt(Runs.Find(other => other.Target == target && other.Channel.Equals(channel)), parent);

            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var run = new Run { Effect = effect, Target = target, Channel = channel, Parent = parent, Cts = cts, Token = cts.Token };
            Runs.Add(run);
            try
            {
                await play(target, run.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // The interruption resumes this code inside Stop or the newer Play: let it finish before the caller goes on.
                await Awaitable.NextFrameAsync();
            }
            finally
            {
                Runs.Remove(run);
                cts.Dispose();
            }
        }

        /// <summary>Interrupts <paramref name="effect"/> on the target. Does nothing if it is not playing there.</summary>
        public static void Stop(VisualEffectSO effect, GameObject target) =>
            Interrupt(Runs.Find(run => run.Effect == effect && run.Target == target), null);

        private static void Interrupt(Run run, Run newParent)
        {
            if (run == null) return;
            // A step stopped or replaced from outside ends its whole sequence: a "hide" must not go on once a "show" took
            // over. Two overlapping steps of the same sequence simply follow each other.
            while (run.Parent != null && !IsInside(newParent, run.Parent)) run = run.Parent;
            Runs.Remove(run);
            run.Cts.Cancel();
        }

        private static bool IsInside(Run run, Run sequence)
        {
            for (; run != null; run = run.Parent)
            {
                if (run == sequence) return true;
            }
            return false;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => Runs.Clear();
    }
}
