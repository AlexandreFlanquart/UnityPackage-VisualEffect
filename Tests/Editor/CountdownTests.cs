using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect.Tests
{
    public class CountdownTests : EffectTestBase
    {
        private readonly List<int> _steps = new List<int>();
        private UICountdown _countdown;
        private TMP_Text _text;

        [SetUp]
        public void CreateCountdown()
        {
            _steps.Clear();
            _text = Create<TextMeshProUGUI>(Create<Canvas>().transform);
            _countdown = _text.gameObject.AddComponent<UICountdown>();
            _countdown.Step += _steps.Add;
            Send(_countdown, "Awake");
            Send(_countdown, "OnEnable");
        }

        [Test]
        public void Text_IsHiddenBeforeTheFirstNumber() => Assert.IsFalse(_text.enabled);

        [Test]
        public void Play_ShowsTheFirstNumber()
        {
            _ = _countdown.Play(3);

            Assert.IsTrue(_text.enabled);
            Assert.AreEqual("3", _text.text);
            CollectionAssert.AreEqual(new[] { 3 }, _steps);
            Assert.IsTrue(_countdown.IsCounting);
        }

        [Test]
        public void Play_ToTheEnd_GivesEveryNumberThenHides()
        {
            Set(_countdown, "_stepSeconds", 0f);

            Awaitable play = _countdown.Play(3);

            Assert.IsNull(ErrorOf(play));
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, _steps);
            Assert.IsFalse(_text.enabled);
            Assert.IsFalse(_countdown.IsCounting);
        }

        [Test]
        public void Play_FromZero_CompletesWithoutShowing()
        {
            Assert.IsNull(ErrorOf(_countdown.Play(0)));

            Assert.IsEmpty(_steps);
            Assert.IsFalse(_text.enabled);
        }

        [Test]
        public void Stop_HidesAtOnce_AndNeverLooksLikeTheEnd()
        {
            Awaitable play = _countdown.Play(3);

            _countdown.Stop();

            Assert.IsFalse(_text.enabled);
            Assert.IsFalse(_countdown.IsCounting);
            Assert.AreEqual(Vector3.one, _countdown.transform.localScale);
            // The caller gets the exception on the next frame, not inside Stop.
            Assert.IsFalse(play.GetAwaiter().IsCompleted);
        }

        [Test]
        public void Stop_FromAStep_ShowsNoOtherNumber()
        {
            Set(_countdown, "_stepSeconds", 0f);
            _countdown.Step += _ => _countdown.Stop();

            _ = _countdown.Play(3);

            CollectionAssert.AreEqual(new[] { 3 }, _steps);
            Assert.IsFalse(_text.enabled);
        }

        [Test]
        public void Stop_FromTheLastStep_NeverLooksLikeTheEnd()
        {
            Set(_countdown, "_stepSeconds", 0f);
            _countdown.Step += number => { if (number == 1) _countdown.Stop(); };

            Awaitable play = _countdown.Play(3);

            Assert.IsFalse(play.GetAwaiter().IsCompleted);
        }

        [Test]
        public void Disabled_FromAStep_WithoutPop_IsACancellation()
        {
            Set(_countdown, "_popDuration", 0f);
            _countdown.Step += _ => Send(_countdown, "OnDisable");

            Awaitable play = _countdown.Play(3);

            // Cancelled on the next frame; an error of our own would complete it at once.
            Assert.IsFalse(play.GetAwaiter().IsCompleted);
        }

        [Test]
        public void Play_ActivatingAnObjectThatPlays_ReplacesThatCountdown()
        {
            var child = Create<Image>(_countdown.transform);
            _countdown.gameObject.SetActive(false);
            CancellationTokenSource inner = null;
            child.RegisterDirtyVerticesCallback(() =>
            {
                if (inner != null) return;
                _ = _countdown.Play(3);
                inner = Get<CancellationTokenSource>(_countdown, "_cts");
            });

            _ = _countdown.Play(5);

            Assert.IsNotNull(inner, "the activation must have started a countdown");
            Assert.IsTrue(inner.IsCancellationRequested);
            Assert.AreEqual("5", _text.text);
            Assert.IsTrue(_countdown.IsCounting);
        }

        [Test]
        public void Play_DuringACountdown_ReplacesIt()
        {
            _ = _countdown.Play(3);

            _ = _countdown.Play(5);

            Assert.AreEqual("5", _text.text);
            Assert.IsTrue(_text.enabled);
            Assert.IsTrue(_countdown.IsCounting);
        }

        [Test]
        public void Token_Cancelled_HidesAndThrows()
        {
            using var cts = new CancellationTokenSource();
            Awaitable play = _countdown.Play(3, cts.Token);

            cts.Cancel();

            Assert.IsInstanceOf<OperationCanceledException>(ErrorOf(play));
            Assert.IsFalse(_text.enabled);
            Assert.IsFalse(_countdown.IsCounting);
        }

        [Test]
        public void Token_AlreadyCancelled_GivesNoNumber([Values(3, 0)] int from)
        {
            Awaitable play = _countdown.Play(from, new CancellationToken(true));

            Assert.IsInstanceOf<OperationCanceledException>(ErrorOf(play));
            Assert.IsEmpty(_steps);
        }

        [Test]
        public void Disabled_StopsTheCountdown()
        {
            _ = _countdown.Play(3);

            Send(_countdown, "OnDisable");

            Assert.IsFalse(_countdown.IsCounting);
            Assert.IsFalse(_text.enabled);
        }

        [Test]
        public void Play_OnAnInactiveText_ActivatesIt()
        {
            _countdown.gameObject.SetActive(false);

            _ = _countdown.Play(3);

            Assert.IsTrue(_countdown.gameObject.activeSelf);
            Assert.IsTrue(_countdown.IsCounting);
        }

        [Test]
        public void Play_UnderAnInactiveParent_IsACancellation()
        {
            _countdown.transform.parent.gameObject.SetActive(false);

            Assert.IsInstanceOf<OperationCanceledException>(ErrorOf(_countdown.Play(3)));
            Assert.IsEmpty(_steps);
        }
    }
}
