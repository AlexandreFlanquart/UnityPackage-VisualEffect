using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect.Tests
{
    public class RevealSequenceTests : EffectTestBase
    {
        private UIRevealSequence CreateSequence()
        {
            var sequence = Create<UIRevealSequence>(Create<Canvas>().transform);
            var slots = new List<Image>();
            for (int i = 0; i < 3; i++) slots.Add(Create<Image>(sequence.transform));
            Set(sequence, "_slots", slots);
            sequence.Profile = CreateAsset<UIRevealProfileSO>();
            return sequence;
        }

        [Test]
        public void ShownBeforeItsAwake_KeepsTheEarnedIcons()
        {
            UIRevealSequence sequence = CreateSequence();
            sequence.ShowImmediate(2);

            Send(sequence, "Awake");

            Assert.IsTrue(sequence.GetIcon(0).GetComponent<Image>().enabled);
            Assert.IsTrue(sequence.GetIcon(1).GetComponent<Image>().enabled);
            Assert.IsFalse(sequence.GetIcon(2).GetComponent<Image>().enabled);
        }

        [Test]
        public void Sparkles_DoNotPushTheSlotsOfALayoutGroup()
        {
            UIRevealSequence sequence = CreateSequence();
            sequence.gameObject.AddComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            UIRevealProfileSO profile = sequence.Profile;
            Set(profile, "_slotsAppearDuration", 0f);
            Set(profile, "_startDelay", 0f);
            Set(profile, "_entryDuration", 0f);
            Set(profile, "_shakeAmount", 0f);
            Set(profile, "_sparkleSprite", Track(Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.one * 0.5f)));
            var row = (RectTransform)sequence.transform;
            row.sizeDelta = new Vector2(2000f, 100f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            Vector2 before = sequence.GetSlot(0).rectTransform.anchoredPosition;

            _ = sequence.Play(1);
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);

            Assert.AreEqual(before, sequence.GetSlot(0).rectTransform.anchoredPosition);
        }
    }
}
