using System;
using System.Threading;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace MyUnityPackage.VisualEffect.Tests
{
    public class TextTests : EffectTestBase
    {
        private UITextReveal CreateReveal(bool active = true)
        {
            var canvas = Create<Canvas>();
            var text = Create<TextMeshProUGUI>(canvas.transform);
            text.gameObject.SetActive(active);
            var reveal = text.gameObject.AddComponent<UITextReveal>();
            reveal.Profile = CreateAsset<UITextRevealProfileSO>();
            return reveal;
        }

        private UICountUpText CreateCounter()
        {
            var text = Create<TextMeshProUGUI>(Create<Canvas>().transform);
            return text.gameObject.AddComponent<UICountUpText>();
        }

        [Test]
        public void Reveal_EmptyText_DoesNotShowThePreviousOne()
        {
            UITextReveal reveal = CreateReveal();
            Send(reveal, "OnEnable");
            reveal.Show("Bonjour");
            reveal.Skip();

            reveal.Show("");

            Mesh mesh = reveal.GetComponent<CanvasRenderer>().GetMesh();
            Assert.IsTrue(mesh == null || mesh.vertexCount == 0);
        }

        [Test]
        public void Reveal_FewerSpritesThanBefore_DropsTheOldOnes()
        {
            if (TMP_Settings.defaultSpriteAsset == null) Assert.Ignore("No default sprite asset in this project.");
            UITextReveal reveal = CreateReveal();
            Send(reveal, "OnEnable");
            reveal.Show("A<sprite=0><sprite=0><sprite=0>");
            reveal.Skip();

            reveal.Show("A<sprite=0>");
            reveal.Skip();

            TMP_MeshInfo sprites = reveal.GetComponent<TMP_Text>().textInfo.meshInfo[1];
            for (int v = sprites.vertexCount; v < sprites.vertices.Length; v++)
                Assert.AreEqual(Vector3.zero, sprites.vertices[v], $"vertex {v}");
        }

        [Test]
        public void Reveal_AskedBeforeTheActivation_PlaysOnceEnabled()
        {
            UITextReveal reveal = CreateReveal(false);
            reveal.Show("Bonjour");

            reveal.gameObject.SetActive(true);
            Send(reveal, "OnEnable");

            Assert.IsTrue(reveal.IsRevealing);
        }

        [Test]
        public void Counter_SetBeforeItsAwake_ShowsTheValue()
        {
            UICountUpText counter = CreateCounter();

            counter.SetValue(5);

            Assert.AreEqual(5, counter.Value);
        }

        [Test]
        public void Counter_SetDuringACount_StopsTheCount()
        {
            UICountUpText counter = CreateCounter();
            _ = counter.CountTo(100, 120);

            counter.SetValue(70);

            Assert.IsFalse(counter.IsCounting);
            Assert.AreEqual(70, counter.Value);
        }

        [Test]
        public void Counter_NewCountDuringACount_CannotBeCancelledByTheOldOne()
        {
            UICountUpText counter = CreateCounter();
            using var cts = new CancellationTokenSource();
            _ = counter.CountTo(0, 100, cts.Token);
            _ = counter.CountTo(50, 80);

            cts.Cancel();

            Assert.IsTrue(counter.IsCounting);
            Assert.AreEqual(50, counter.Value);
        }

        [Test]
        public void Counter_LargeNumber_IsExact()
        {
            UICountUpText counter = CreateCounter();
            Set(counter, "_duration", 0f);
            Set(counter, "_punchDuration", 0f);

            _ = counter.CountTo(0, 123456789);

            Assert.AreEqual(123456789, counter.Value);
            Assert.AreEqual("123456789", counter.GetComponent<TMP_Text>().text);
        }

        [Test]
        public void Counter_PunchDuringAnotherScaleEffect_KeepsItsScale()
        {
            UICountUpText counter = CreateCounter();
            Set(counter, "_duration", 0f);
            Send(counter, "OnEnable");
            SettleScale(counter);
            counter.transform.localScale = Vector3.one * 0.7f;
            _ = counter.CountTo(0, 5);

            Send(counter, "OnDisable");

            Assert.AreEqual(Vector3.one, counter.transform.localScale);
        }

        [Test]
        public void Counter_DestroyedDuringACount_IsACancellation()
        {
            UICountUpText counter = CreateCounter();
            Awaitable count = counter.CountTo(0, 100);

            UnityEngine.Object.DestroyImmediate(counter.gameObject);
            // Sent by Unity on destruction, but only in Play mode.
            Send(counter, "RaiseCancellation");

            Assert.IsInstanceOf<OperationCanceledException>(ErrorOf(count));
        }
    }
}
