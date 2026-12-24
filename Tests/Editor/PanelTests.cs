using System;
using System.Collections;
using System.Threading;
using MyUnityPackage.Toolkit;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect.Tests
{
    public class PanelTests : EffectTestBase
    {
        private UIPanelTransitionProfileSO _profile;

        private UIPanelTransition CreatePanel()
        {
            _profile = CreateAsset<UIPanelTransitionProfileSO>();
            var panel = Create<UIPanelTransition>();
            panel.Profile = _profile;
            return panel;
        }

        private UIClipReveal CreateClip(bool deactivateWhenHidden = false)
        {
            var clip = Create<UIClipReveal>();
            ((RectTransform)clip.transform).sizeDelta = new Vector2(400f, 100f);
            Set(clip, "_deactivateWhenHidden", deactivateWhenHidden);
            return clip;
        }

        [Test]
        public void Panel_SupersededCaller_DoesNotResumeInsideTheNewCall()
        {
            UIPanelTransition panel = CreatePanel();
            panel.ShowImmediate();
            bool resumed = false;
            async Awaitable HideThen()
            {
                await panel.Hide();
                resumed = true;
            }
            _ = HideThen();

            _ = panel.Show();

            Assert.IsFalse(resumed);
            panel.HideImmediate();
        }

        [Test]
        public void Panel_MovedByALayoutDuringAShow_StaysWhereTheLayoutPutIt()
        {
            UIPanelTransition panel = CreatePanel();
            var rect = (RectTransform)panel.transform;
            _ = panel.Show();

            rect.anchoredPosition = new Vector2(0f, -50f);
            panel.ShowImmediate();

            Assert.AreEqual(new Vector2(0f, -50f), rect.anchoredPosition);
        }

        [Test]
        public void Panel_WithoutCascade_LeavesTheScaleOfItsChildren()
        {
            UIPanelTransition panel = CreatePanel();
            Transform badge = NewObject("Badge", panel.transform).transform;
            _ = panel.Show();

            badge.localScale = Vector3.one * 2f;
            panel.ShowImmediate();

            Assert.AreEqual(Vector3.one * 2f, badge.localScale);
        }

        [Test]
        public void Panel_Cascade_IncludesTheChildrenAddedLater()
        {
            UIPanelTransition panel = CreatePanel();
            Set(_profile, "_cascadeChildren", true);
            panel.HideImmediate();
            Transform row = NewObject("Row", panel.transform).transform;

            _ = panel.Show();

            Assert.AreEqual(Vector3.zero, row.localScale);
            panel.ShowImmediate();
            Assert.AreEqual(Vector3.one, row.localScale);
        }

        [Test]
        public void Panel_Cascade_IncludesARowActivatedDuringTheOpening()
        {
            UIPanelTransition panel = CreatePanel();
            Set(_profile, "_cascadeChildren", true);
            panel.HideImmediate();
            Transform row = NewObject("Row", panel.transform).transform;
            row.gameObject.SetActive(false);

            _ = panel.Show();
            row.gameObject.SetActive(true);

            Assert.AreEqual(Vector3.zero, row.localScale);
        }

        [Test]
        public void Panel_Cascade_LeavesARowWaitingForItsOwnAppearance()
        {
            UIPanelTransition panel = CreatePanel();
            Set(_profile, "_cascadeChildren", true);
            panel.HideImmediate();
            Transform badge = NewObject("Badge", panel.transform).transform;
            badge.localScale = Vector3.zero;
            _ = panel.Show();

            badge.localScale = Vector3.one;
            panel.ShowImmediate();

            Assert.AreEqual(Vector3.one, badge.localScale);
        }

        [UnityTest]
        public IEnumerator Panel_ExceptionInShown_ReachesTheConsole()
        {
            UIPanelTransition panel = CreatePanel();
            Set(_profile, "_showDuration", 0f);
            Set(_profile, "_backdropDuration", 0f);
            panel.Shown += () => throw new InvalidOperationException("from the game");
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: from the game");

            ((ICanvasTransition)panel).PlayShow();
            for (int i = 0; i < 5; i++) yield return null;
        }

        [Test]
        public void Clip_ShownBeforeItsAwake_StaysShown()
        {
            UIClipReveal clip = CreateClip(true);
            clip.gameObject.SetActive(false);
            clip.ShowImmediate();

            Send(clip, "Awake");

            Assert.IsTrue(clip.IsVisible);
            Assert.IsTrue(clip.gameObject.activeSelf);
        }

        [Test]
        public void Clip_SupersededCaller_DoesNotResumeInsideTheNewCall()
        {
            UIClipReveal clip = CreateClip();
            clip.ShowImmediate();
            bool resumed = false;
            async Awaitable HideThen()
            {
                await clip.Hide();
                resumed = true;
            }
            _ = HideThen();

            _ = clip.Show();

            Assert.IsFalse(resumed);
            clip.HideImmediate();
        }

        [Test]
        public void Clip_CancelledByItsCaller_Throws()
        {
            UIClipReveal clip = CreateClip();
            clip.HideImmediate();
            using var cts = new CancellationTokenSource();
            Awaitable show = clip.Show(cts.Token);

            cts.Cancel();

            Assert.IsInstanceOf<OperationCanceledException>(ErrorOf(show));
        }

        [Test]
        public void Clip_OpeningFromAnEdge_KeepsItsStripVisibleWhenHidden([Values(1, 2)] int origin)
        {
            UIClipReveal clip = CreateClip();
            Set(clip, "_origin", origin);

            clip.HideImmediate();

            Vector4 padding = clip.GetComponent<RectMask2D>().padding;
            float visible = Mathf.Min(400f, 400f - padding.z) - Mathf.Max(0f, padding.x);
            Assert.GreaterOrEqual(visible, 0.06f * 400f);
        }

        [Test]
        public void Clip_ShownBeforeItsAwake_Unfolds()
        {
            var clip = Create<UIClipReveal>(Create<Canvas>().transform);

            _ = clip.Show();

            Assert.AreEqual(Get<float>(clip, "_hiddenFraction"), Get<float>(clip, "_visible"));
            clip.ShowImmediate();
        }

        [Test]
        public void Clip_ToggledBeforeItsAwake_Shows()
        {
            var clip = Create<UIClipReveal>(Create<Canvas>().transform);

            clip.Toggle();

            Assert.IsTrue(clip.IsVisible);
            clip.ShowImmediate();
        }
    }
}
