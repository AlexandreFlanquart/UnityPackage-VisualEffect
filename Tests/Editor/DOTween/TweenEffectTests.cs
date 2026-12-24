using System;
using System.Reflection;
using System.Threading;
using DG.Tweening;
using DG.Tweening.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MyUnityPackage.VisualEffect.Tests
{
    /// <summary>DOTween refuses to start outside Play mode: these tests declare it started and advance its clock themselves.</summary>
    public class TweenEffectTests : EffectTestBase
    {
        private const int To = 0;
        private const int From = 1;
        private const int Punch = 2;
        private const int Yoyo = 1;

        private static readonly FieldInfo Initialized =
            typeof(DOTween).GetField("initialized", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        private UpdateType _updateType;
        private bool _autoKill;
        private AutoPlay _autoPlay;

        [SetUp]
        public void StartDOTween()
        {
            _updateType = DOTween.defaultUpdateType;
            _autoKill = DOTween.defaultAutoKill;
            _autoPlay = DOTween.defaultAutoPlay;
            Initialized.SetValue(null, true);
            DOTween.defaultUpdateType = UpdateType.Manual;
        }

        [TearDown]
        public void StopDOTween()
        {
            DOTween.KillAll();
            Initialized.SetValue(null, false);
            DOTween.defaultUpdateType = _updateType;
            DOTween.defaultAutoKill = _autoKill;
            DOTween.defaultAutoPlay = _autoPlay;
        }

        private static void Advance(float seconds)
        {
            const float step = 0.02f;
            for (float t = 0f; t < seconds; t += step) DOTween.ManualUpdate(step, step);
        }

        private T CreateEffect<T>(float duration) where T : TweenEffectSO
        {
            var effect = CreateAsset<T>();
            Set(effect, "_duration", duration);
            return effect;
        }

        private ScaleEffectSO CreateScale(int mode, float duration, float target = 1f)
        {
            var effect = CreateEffect<ScaleEffectSO>(duration);
            Set(effect, "_mode", mode);
            Set(effect, "_targetScale", Vector3.one * target);
            return effect;
        }

        private FadeEffectSO CreateFade(float alpha, float duration)
        {
            var effect = CreateEffect<FadeEffectSO>(duration);
            Set(effect, "_targetAlpha", alpha);
            return effect;
        }

        private static void AssertVector(Vector3 expected, Vector3 actual) =>
            Assert.Less(Vector3.Distance(expected, actual), 0.001f, $"expected {expected}, was {actual}");

        [Test]
        public void Punch_PlayedAgainBeforeItsEnd_ComesBackToRest()
        {
            ScaleEffectSO punch = CreateScale(Punch, 0.3f);
            GameObject target = NewObject("Target");

            for (int i = 0; i < 5; i++)
            {
                _ = punch.Play(target);
                Advance(0.14f);
            }
            Advance(1f);

            AssertVector(Vector3.one, target.transform.localScale);
        }

        [Test]
        public void From_Interrupted_KeepsTheRestScale()
        {
            ScaleEffectSO popIn = CreateScale(From, 0.3f, 0f);
            GameObject target = NewObject("Target");
            using var cts = new CancellationTokenSource();
            _ = popIn.Play(target, cts.Token);
            Advance(0.08f);

            cts.Cancel();

            AssertVector(Vector3.one, target.transform.localScale);
        }

        [Test]
        public void Shake_StoppedOrCancelled_ComesBackToRest([Values(0, 1, 2)] int part, [Values] bool cancel, [Values(1, 2, -1)] int loops)
        {
            var shake = CreateEffect<ShakeEffectSO>(0.5f);
            Set(shake, "_shakeTarget", part);
            Set(shake, "_loops", loops);
            GameObject target = NewObject("Target");
            Transform transform = target.transform;
            transform.localPosition = new Vector3(3f, 4f, 0f);
            using var cts = new CancellationTokenSource();
            _ = shake.Play(target, cts.Token);
            Advance(0.2f);

            if (cancel) cts.Cancel();
            else shake.Stop(target);

            AssertVector(new Vector3(3f, 4f, 0f), transform.localPosition);
            AssertVector(Vector3.one, transform.localScale);
            Assert.Less(Quaternion.Angle(Quaternion.identity, transform.localRotation), 0.01f);
        }

        [Test]
        public void To_Cancelled_StaysWhereItIs()
        {
            ScaleEffectSO grow = CreateScale(To, 1f, 3f);
            GameObject target = NewObject("Target");
            using var cts = new CancellationTokenSource();
            _ = grow.Play(target, cts.Token);
            Advance(0.3f);
            Vector3 reached = target.transform.localScale;
            Assert.Greater(reached.x, 1f);

            cts.Cancel();

            AssertVector(reached, target.transform.localScale);
        }

        [Test]
        public void FadeIn_DuringALongerFadeOut_Wins()
        {
            var group = Create<CanvasGroup>();
            FadeEffectSO fadeOut = CreateFade(0f, 1f);
            FadeEffectSO fadeIn = CreateFade(1f, 0.2f);
            _ = fadeOut.Play(group.gameObject);
            Advance(0.5f);

            _ = fadeIn.Play(group.gameObject);
            Advance(2f);

            Assert.AreEqual(1f, group.alpha);
            Assert.IsTrue(group.interactable);
            Assert.IsTrue(group.blocksRaycasts);
        }

        [Test]
        public void ShakesOfTwoParts_PlayTogether()
        {
            GameObject target = NewObject("Target");
            var position = CreateEffect<ShakeEffectSO>(1f);
            var rotation = CreateEffect<ShakeEffectSO>(1f);
            Set(rotation, "_shakeTarget", 1);
            _ = position.Play(target);
            _ = rotation.Play(target);

            Advance(0.2f);

            Assert.AreNotEqual(Vector3.zero, target.transform.localPosition);
            Assert.AreNotEqual(Quaternion.identity, target.transform.localRotation);
        }

        [Test]
        public void Cancelled_OnceItsTargetIsDestroyed_StillEnds()
        {
            bool safeMode = DOTween.useSafeMode;
            DOTween.useSafeMode = false;
            try
            {
                GameObject target = NewObject("Target");
                using var cts = new CancellationTokenSource();
                Awaitable play = CreateScale(Punch, 1f).Play(target, cts.Token);
                Advance(0.1f);
                Object.DestroyImmediate(target);

                Assert.DoesNotThrow(() => cts.Cancel());

                Assert.IsInstanceOf<OperationCanceledException>(ErrorOf(play));
            }
            finally
            {
                DOTween.useSafeMode = safeMode;
            }
        }

        [Test]
        public void EffectsOfTwoTypes_PlayTogether()
        {
            var group = Create<CanvasGroup>();
            _ = CreateFade(0f, 0.2f).Play(group.gameObject);
            _ = CreateScale(To, 0.2f, 2f).Play(group.gameObject);

            Advance(1f);

            Assert.AreEqual(0f, group.alpha);
            AssertVector(Vector3.one * 2f, group.transform.localScale);
        }

        [Test]
        public void Fade_Interrupted_GivesTheInteractionBack([Values] bool cancel)
        {
            var group = Create<CanvasGroup>();
            FadeEffectSO fade = CreateFade(0.3f, 1f);
            using var cts = new CancellationTokenSource();
            _ = fade.Play(group.gameObject, cts.Token);
            Advance(0.1f);
            Assert.IsFalse(group.interactable);

            if (cancel) cts.Cancel();
            else fade.Stop(group.gameObject);

            Assert.IsTrue(group.interactable);
            Assert.IsTrue(group.blocksRaycasts);
        }

        [Test]
        public void Fade_BlinkingBackToOpaque_IsInteractive()
        {
            var group = Create<CanvasGroup>();
            FadeEffectSO blink = CreateFade(0.3f, 0.2f);
            Set(blink, "_loops", 2);
            Set(blink, "_loopType", Yoyo);

            _ = blink.Play(group.gameObject);
            Advance(1f);

            Assert.AreEqual(1f, group.alpha, 0.001f);
            Assert.IsTrue(group.interactable);
        }

        [Test]
        public void AlreadyCancelledToken_ChangesNothing()
        {
            var group = Create<CanvasGroup>();
            FadeEffectSO fade = CreateFade(0f, 0.2f);
            Set(fade, "_overrideStartAlpha", true);
            Set(fade, "_startAlpha", 0.5f);
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Awaitable play = fade.Play(group.gameObject, cts.Token);
            Advance(1f);

            Assert.IsInstanceOf<OperationCanceledException>(ErrorOf(play));
            Assert.AreEqual(1f, group.alpha);
            Assert.IsTrue(group.interactable);
        }

        [Test]
        public void ToAwaitable_AlreadyCancelledToken_KillsTheTween()
        {
            Transform target = NewObject("Target").transform;
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            Tween tween = target.DOScale(2f, 1f);

            Assert.IsInstanceOf<OperationCanceledException>(ErrorOf(tween.ToAwaitable(cts.Token)));

            Assert.IsFalse(tween.IsActive());
        }

        [Test]
        public void KillInTheCatchOfACancellation_LeavesTheOtherTweensRunning()
        {
            GameObject target = NewObject("Target");
            Transform other = NewObject("Other").transform;
            using var cts = new CancellationTokenSource();
            async Awaitable PlayThenKill()
            {
                try
                {
                    await target.transform.DOScale(2f, 1f).ToAwaitable(cts.Token);
                }
                catch (OperationCanceledException)
                {
                    target.transform.DOKill();
                }
            }
            _ = PlayThenKill();
            other.DOScale(2f, 0.5f);
            Advance(0.1f);

            Assert.DoesNotThrow(() => cts.Cancel());
            Advance(1f);

            AssertVector(Vector3.one * 2f, other.localScale);
        }

        [Test]
        public void ToAwaitable_KeepsTheOnKillOfTheGame()
        {
            bool called = false;
            Tween tween = NewObject("Target").transform.DOScale(2f, 0.1f).OnKill(() => called = true);
            Awaitable awaitable = tween.ToAwaitable();

            Advance(0.5f);

            Assert.IsTrue(called);
            Assert.IsNull(ErrorOf(awaitable));
        }

        [Test]
        public void Play_WithoutAutoKillNorAutoPlay_StillEnds()
        {
            DOTween.defaultAutoKill = false;
            DOTween.defaultAutoPlay = AutoPlay.None;
            GameObject target = NewObject("Target");

            Awaitable play = CreateScale(To, 0.2f, 2f).Play(target);
            Advance(1f);

            Assert.IsNull(ErrorOf(play));
            AssertVector(Vector3.one * 2f, target.transform.localScale);
        }

        [Test]
        public void Stop_LeavesTheOtherEffectsOfTheTarget()
        {
            var group = Create<CanvasGroup>();
            ScaleEffectSO pulse = CreateScale(Punch, 0.5f);
            Set(pulse, "_loops", -1);
            _ = pulse.Play(group.gameObject);
            _ = CreateFade(0f, 0.5f).Play(group.gameObject);
            Advance(0.1f);

            pulse.Stop(group.gameObject);
            Advance(1f);

            AssertVector(Vector3.one, group.transform.localScale);
            Assert.AreEqual(0f, group.alpha);
        }

        [Test]
        public void Sequence_WithAStepReplacedFromOutside_EndsThere()
        {
            var group = Create<CanvasGroup>();
            EffectSequenceSO hide = CreateSequence(CreateFade(0f, 1f));
            AddStep(hide, CreateScale(To, 1f, 0f), joinWithPrevious: true);
            _ = hide.Play(group.gameObject);
            Advance(0.3f);
            Vector3 reached = group.transform.localScale;

            _ = CreateFade(1f, 0.2f).Play(group.gameObject);
            Advance(2f);

            Assert.AreEqual(1f, group.alpha);
            AssertVector(reached, group.transform.localScale);
        }

        [Test]
        public void Sequence_WithTwoStepsOfTheSameType_GoesOnWithTheLast()
        {
            GameObject target = NewObject("Target");
            EffectSequenceSO sequence = CreateSequence(CreateScale(To, 1f, 2f));
            AddStep(sequence, CreateScale(To, 0.2f, 3f), joinWithPrevious: true);

            _ = sequence.Play(target);
            Advance(2f);

            AssertVector(Vector3.one * 3f, target.transform.localScale);
        }
    }
}
