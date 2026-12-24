using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MyUnityPackage.VisualEffect.Tests
{
    public class EffectTests : EffectTestBase
    {
        /// <summary>Effect that runs until it is stopped or cancelled, and counts its plays.</summary>
        private class FakeEffect : VisualEffectSO
        {
            private AwaitableCompletionSource _running;

            public int Plays { get; private set; }

            public override async Awaitable Play(GameObject target, CancellationToken cancellationToken = default)
            {
                Plays++;
                AwaitableCompletionSource running = _running = new AwaitableCompletionSource();
                using CancellationTokenRegistration registration = cancellationToken.Register(() => running.TrySetResult());
                await running.Awaitable;
                cancellationToken.ThrowIfCancellationRequested();
            }

            public override void Stop(GameObject target) => _running?.TrySetResult();
        }

        [Test]
        public void Sequence_Stopped_DoesNotStartTheNextStep()
        {
            var first = CreateAsset<FakeEffect>();
            var second = CreateAsset<FakeEffect>();
            EffectSequenceSO sequence = CreateSequence(first, second);
            GameObject target = NewObject("Target");
            _ = sequence.Play(target);

            sequence.Stop(target);

            Assert.AreEqual(1, first.Plays);
            Assert.AreEqual(0, second.Plays);
        }

        [Test]
        public void Sequence_StoppedOnOneTarget_KeepsPlayingOnTheOther()
        {
            var effect = CreateAsset<FakeEffect>();
            EffectSequenceSO sequence = CreateSequence(effect);
            GameObject target = NewObject("Target");
            GameObject other = NewObject("Other");
            Awaitable playing = sequence.Play(target);

            sequence.Stop(other);

            Assert.IsFalse(playing.GetAwaiter().IsCompleted);
            sequence.Stop(target);
        }

        [Test]
        public void Sequence_CancelledByItsCaller_Throws()
        {
            EffectSequenceSO sequence = CreateSequence(CreateAsset<FakeEffect>());
            using var cts = new CancellationTokenSource();
            Awaitable playing = sequence.Play(NewObject("Target"), cts.Token);

            cts.Cancel();

            Assert.IsInstanceOf<OperationCanceledException>(ErrorOf(playing));
        }

        [Test]
        public void Sequence_ContainingItselfThroughAnother_SkipsOnlyThatStep()
        {
            var effect = CreateAsset<FakeEffect>();
            EffectSequenceSO outer = CreateSequence();
            EffectSequenceSO inner = CreateSequence(outer, effect);
            AddStep(outer, inner);

            _ = outer.Play(NewObject("Target"));

            Assert.AreEqual(1, effect.Plays);
        }

        [Test]
        public void Sequence_OnADestroyedTarget_DoesNotThrow()
        {
            GameObject target = NewObject("Target");
            Object.DestroyImmediate(target);

            Assert.IsNull(ErrorOf(CreateSequence().Play(target)));
        }

        [Test]
        public void Service_BeforeItsAwake_FindsItsEffects()
        {
            var effect = CreateAsset<FakeEffect>();
            effect.name = "Pulse";
            VisualEffectService service = CreateService(effect);

            Assert.IsTrue(service.TryGetEffect("Pulse", out VisualEffectSO found));
            Assert.AreSame(effect, found);
        }

        [Test]
        public void Service_WithoutId_FindsNothing()
        {
            Assert.IsFalse(CreateService().TryGetEffect(null, out _));
        }

        [Test]
        public void Service_OnADestroyedTarget_DoesNotThrow()
        {
            var effect = CreateAsset<FakeEffect>();
            effect.name = "Pulse";
            VisualEffectService service = CreateService(effect);
            Set(service, "_effectsById", new Dictionary<string, VisualEffectSO> { { "Pulse", effect } });
            GameObject target = NewObject("Target");
            Object.DestroyImmediate(target);

            Awaitable play = service.Play("Pulse", target);

            Assert.IsNull(ErrorOf(play));
            Assert.AreEqual(0, effect.Plays);
        }

        private VisualEffectService CreateService(params VisualEffectSO[] effects)
        {
            var library = CreateAsset<VisualEffectLibrarySO>();
            Set(library, "_effects", new List<VisualEffectSO>(effects));
            var service = Create<VisualEffectService>();
            Set(service, "_library", library);
            return service;
        }

        [Test]
        public void WhenAll_ACancellation_DoesNotHideARealError()
        {
            async Awaitable Fail(Exception exception)
            {
                if (exception != null) throw exception;
                await Awaitable.NextFrameAsync();
            }

            Awaitable all = AwaitableUtility.WhenAll(new[] { Fail(new OperationCanceledException()), Fail(new InvalidOperationException()) });

            Assert.IsInstanceOf<InvalidOperationException>(ErrorOf(all));
        }

        [Test]
        public void Animation_Cancelled_GivesTheControllerBack()
        {
            AnimationEffectSO effect = CreateAnimation();
            Animator animator = CreateAnimator(out RuntimeAnimatorController own);
            using var cts = new CancellationTokenSource();
            _ = effect.Play(animator.gameObject, cts.Token);
            Assert.AreNotSame(own, animator.runtimeAnimatorController);

            cts.Cancel();

            Assert.AreSame(own, animator.runtimeAnimatorController);
        }

        [Test]
        public void Animation_Stopped_GivesTheControllerBack()
        {
            AnimationEffectSO effect = CreateAnimation();
            Animator animator = CreateAnimator(out RuntimeAnimatorController own);
            _ = effect.Play(animator.gameObject);

            effect.Stop(animator.gameObject);

            Assert.AreSame(own, animator.runtimeAnimatorController);
        }

        [Test]
        public void Animation_ReplacedByAnother_GivesTheControllerBackAtTheEnd()
        {
            AnimationEffectSO first = CreateAnimation();
            AnimationEffectSO second = CreateAnimation();
            Animator animator = CreateAnimator(out RuntimeAnimatorController own);
            _ = first.Play(animator.gameObject);
            _ = second.Play(animator.gameObject);

            second.Stop(animator.gameObject);

            Assert.AreSame(own, animator.runtimeAnimatorController);
        }

        [Test]
        public void Animation_StopWithoutPlay_LeavesTheAnimator()
        {
            Animator animator = CreateAnimator(out RuntimeAnimatorController own);

            CreateAnimation().Stop(animator.gameObject);

            Assert.IsTrue(animator.enabled);
            Assert.AreSame(own, animator.runtimeAnimatorController);
        }

        [Test]
        public void Animation_OnAnObjectWithoutAnimator_IsLeftInItsFinalPose()
        {
            AnimationEffectSO effect = CreateAnimation();
            GameObject target = NewObject("Target");
            _ = effect.Play(target);

            effect.Stop(target);
            Assert.IsNull(target.GetComponent<Animator>().runtimeAnimatorController);
            target.GetComponent<Animator>().Update(0.1f);

            Assert.AreEqual(10f, target.transform.localPosition.x, 0.01f);
        }

        private AnimationEffectSO CreateAnimation()
        {
            var effect = CreateAsset<AnimationEffectSO>();
            AnimationClip clip = Track(new AnimationClip { name = "Hit" });
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 1f, 10f));
            Set(effect, "_animationClip", clip);
            Set(effect, "_animatorController", CreateController("Default"));
            return effect;
        }

        private Animator CreateAnimator(out RuntimeAnimatorController controller)
        {
            controller = CreateController("Idle");
            var animator = Create<Animator>();
            animator.runtimeAnimatorController = controller;
            return animator;
        }

        private AnimatorController CreateController(string state)
        {
            AnimatorController controller = Track(new AnimatorController());
            controller.AddLayer("Base");
            controller.layers[0].stateMachine.AddState(state).motion = Track(new AnimationClip { name = state });
            return controller;
        }
    }
}
