using System.Collections;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect.Tests
{
    /// <summary>A component that moves or scales an object must give back the pose the game chose, not an older one.</summary>
    public class RestPoseTests : EffectTestBase
    {
        private static readonly Vector3 PlaceA = new Vector3(1f, 2f, 0f);
        private static readonly Vector3 PlaceB = new Vector3(50f, 60f, 0f);

        [Test]
        public void ClickEffect_AppearingFromZero_KeepsItsScale()
        {
            var effect = Create<UIButtonClickEffect>();
            effect.transform.localScale = Vector3.zero;
            Enable(effect);
            effect.transform.localScale = Vector3.one;

            effect.OnPointerDown(null);
            Send(effect, "OnDisable");

            Assert.AreEqual(Vector3.one, effect.transform.localScale);
        }

        [Test]
        public void ClickEffect_PressedDuringAnotherScaleEffect_KeepsItsScale()
        {
            UIButtonClickEffect effect = CreateInstantClick();
            Enable(effect);
            SettleScale(effect);
            effect.transform.localScale = Vector3.one * 1.05f;

            effect.OnPointerDown(null);
            Send(effect, "Update");
            effect.OnPointerUp(null);
            Send(effect, "Update");

            Assert.AreEqual(Vector3.one, effect.transform.localScale);
        }

        [Test]
        public void ClickEffect_PressedWhileAppearing_EndsAtTheScaleOfTheAppearance()
        {
            UIButtonClickEffect effect = CreateInstantClick();
            effect.transform.localScale = Vector3.zero;
            Enable(effect);
            effect.transform.localScale = Vector3.one * 0.8f;

            effect.OnPointerDown(null);
            Send(effect, "Update");
            effect.transform.localScale = Vector3.one;
            effect.OnPointerUp(null);
            Send(effect, "Update");

            Assert.AreEqual(Vector3.one, effect.transform.localScale);
        }

        [Test]
        public void ClickEffect_PressedDuringAnotherScaleEffect_OnceItHasAppeared_KeepsItsScale()
        {
            UIButtonClickEffect effect = CreateInstantClick();
            effect.transform.localScale = new Vector3(0f, 1f, 1f);
            Enable(effect);
            Send(effect, "Update");
            effect.transform.localScale = Vector3.one;
            Send(effect, "Update");
            SettleScale(effect);
            effect.transform.localScale = Vector3.one * 1.05f;

            effect.OnPointerDown(null);
            Send(effect, "Update");
            effect.OnPointerUp(null);
            Send(effect, "Update");

            Assert.AreEqual(Vector3.one, effect.transform.localScale);
        }

        [Test]
        public void Punch_PlayedByAClickStillEnlarged_EndsAtTheScaleOfTheButton()
        {
            UIButtonClickEffect click = CreateInstantClick();
            Enable(click);
            var punch = click.gameObject.AddComponent<UIPunchEffect>();
            Set(punch, "_duration", 0f);
            click.OnPointerDown(null);
            Send(click, "Update");
            Assert.AreNotEqual(Vector3.one, click.transform.localScale);

            punch.Play();

            Assert.AreEqual(Vector3.one, click.transform.localScale);
        }

        [Test]
        public void Wiggle_StartedDuringAPress_OnAButtonThatPoppedIn_KeepsItsScale()
        {
            UIButtonClickEffect click = CreateInstantClick();
            var wiggle = click.gameObject.AddComponent<AttentionWiggle>();
            click.transform.localScale = Vector3.zero;
            Enable(click);
            Enable(wiggle);
            click.transform.localScale = Vector3.one;
            click.OnPointerDown(null);
            Send(click, "Update");
            Send(wiggle, "Wiggle", CancellationToken.None);
            click.OnPointerUp(null);
            Send(click, "Update");

            wiggle.Stop();

            Assert.AreEqual(Vector3.one, click.transform.localScale);
        }

        [Test]
        public void Punch_PlayedWhileAppearing_EndsAtTheScaleOfTheAppearance()
        {
            var punch = Create<UIPunchEffect>();
            punch.transform.localScale = Vector3.one * 0.5f;
            punch.Play();
            punch.transform.localScale = Vector3.one;

            Send(punch, "OnDisable");

            Assert.AreEqual(Vector3.one, punch.transform.localScale);
        }

        [Test]
        public void ClickEffect_EnabledInTheMiddleOfAnAppearance_EndsAtItsScale()
        {
            UIButtonClickEffect effect = CreateInstantClick();
            effect.transform.localScale = Vector3.one * 0.4f;
            Enable(effect);
            effect.transform.localScale = Vector3.one;

            effect.OnPointerDown(null);
            Send(effect, "Update");
            effect.OnPointerUp(null);
            Send(effect, "Update");

            Assert.AreEqual(Vector3.one, effect.transform.localScale);
        }

        private UIButtonClickEffect CreateInstantClick()
        {
            var effect = Create<UIButtonClickEffect>();
            Set(effect, "_growDuration", 0f);
            Set(effect, "_releaseDuration", 0f);
            return effect;
        }

        [Test]
        public void Wiggle_DuringAnotherScaleEffect_KeepsItsScale()
        {
            var wiggle = Create<AttentionWiggle>();
            Send(wiggle, "OnEnable");
            SettleScale(wiggle);
            wiggle.transform.localScale = Vector3.one * 1.12f;
            Send(wiggle, "Wiggle", CancellationToken.None);

            wiggle.Stop();

            Assert.AreEqual(Vector3.one, wiggle.transform.localScale);
        }

        [Test]
        public void Wiggle_WithoutRepeat_WaitsForPlay()
        {
            var wiggle = Create<AttentionWiggle>();
            Set(wiggle, "_repeat", false);
            Send(wiggle, "OnEnable");
            Assert.IsNull(Get<CancellationTokenSource>(wiggle, "_cts"));

            wiggle.Play();
            Assert.AreNotEqual(Vector3.one, wiggle.transform.localScale);
            wiggle.Stop();

            Assert.AreEqual(Vector3.one, wiggle.transform.localScale);
        }

        [TestCase(false, false)]
        [TestCase(true, true)]
        public void Wiggle_Played_GoesOnRepeatingOnlyIfItWas(bool repeat, bool expected)
        {
            var wiggle = Create<AttentionWiggle>();
            Set(wiggle, "_repeat", repeat);
            Send(wiggle, "OnEnable");

            wiggle.Play();

            Assert.AreEqual(expected, Get<bool>(wiggle, "_repeating"));
            wiggle.Stop();
            wiggle.Play();
            Assert.IsFalse(Get<bool>(wiggle, "_repeating"), "a stopped wiggle must not repeat again");
            wiggle.Stop();
        }

        [Test]
        public void Drop_AcceptedDuringAnotherScaleEffect_KeepsItsScale()
        {
            UIButtonClickEffect click = CreateInstantClick();
            Enable(click);
            var drop = click.gameObject.AddComponent<UIDropFeedback>();
            click.OnPointerDown(null);
            Send(click, "Update");

            drop.Accept();
            click.OnPointerUp(null);
            Send(click, "Update");
            // Still settling when the button is back at rest.
            Send(drop, "OnDisable");

            Assert.AreEqual(Vector3.one, drop.transform.localScale);
        }

        [Test]
        public void Wiggle_MovedAfterItsActivation_KeepsItsPlace()
        {
            var wiggle = Create<AttentionWiggle>();
            Send(wiggle, "OnEnable");
            wiggle.transform.localPosition = PlaceB;

            wiggle.Stop();

            Assert.AreEqual(PlaceB, wiggle.transform.localPosition);
        }

        [Test]
        public void Wiggle_RotatedAfterItsActivation_KeepsItsRotation()
        {
            var wiggle = Create<AttentionWiggle>();
            Set(wiggle, "_repeat", false);
            Set(wiggle, "_style", AttentionWiggle.WiggleStyle.Rotate);
            Send(wiggle, "OnEnable");
            Quaternion quarterTurn = Quaternion.Euler(0f, 0f, 90f);
            wiggle.transform.localRotation = quarterTurn;

            wiggle.Play();
            wiggle.Stop();

            Assert.Less(Quaternion.Angle(quarterTurn, wiggle.transform.localRotation), 0.1f);
        }

        [Test]
        public void Float_ReusedElsewhere_FloatsThere()
        {
            var ambient = Create<AmbientFloat>();
            ReuseElsewhere(ambient);
            Assert.Less(Vector3.Distance(PlaceB, ambient.transform.localPosition), 1f);
        }

        [Test]
        public void Oscillate_ReusedElsewhere_OscillatesThere()
        {
            var ambient = Create<AmbientOscillate>();
            ReuseElsewhere(ambient);
            Assert.Less(Vector3.Distance(PlaceB, ambient.transform.localPosition), 1f);
        }

        // Same calls as an object taken from a pool, played, put back, then taken again.
        private static void ReuseElsewhere(MonoBehaviour ambient)
        {
            ambient.transform.localPosition = PlaceA;
            Send(ambient, "Awake");
            Enable(ambient);
            Send(ambient, "Update");
            Send(ambient, "OnDisable");
            Assert.AreEqual(PlaceA, ambient.transform.localPosition);

            ambient.transform.localPosition = PlaceB;
            Enable(ambient);
            Send(ambient, "Update");
        }

        // Not every component needs an OnEnable.
        private static void Enable(MonoBehaviour component)
        {
            if (component.GetType().GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) != null)
                Send(component, "OnEnable");
        }

        [Test]
        public void CameraDrift_OnceTheFrameIsDrawn_GivesTheCameraBack()
        {
            var camera = Create<Camera>();
            var drift = camera.gameObject.AddComponent<IdleCameraDrift>();
            Send(drift, "Awake");
            Set(drift, "_weight", 1f);
            Set(drift, "_phase", Mathf.PI * 0.5f);
            Send(drift, "ApplyMotion");
            Assert.AreNotEqual(Vector3.zero, camera.transform.localPosition);

            var frames = (IEnumerator)Send(drift, "RemoveOnceDrawn");
            frames.MoveNext();
            Assert.IsInstanceOf<WaitForEndOfFrame>(frames.Current);
            frames.MoveNext();

            Assert.AreEqual(Vector3.zero, camera.transform.localPosition);
        }

        [Test]
        public void Drag_RotatedAfterItsRelease_KeepsItsRotation()
        {
            UIDragFeedback drag = CreateDrag(out PointerEventData pointer);
            drag.OnBeginDrag(pointer);
            drag.OnDrag(pointer);
            drag.OnEndDrag(pointer);
            Send(drag, "Update");
            Quaternion turned = Quaternion.Euler(0f, 0f, 90f);
            drag.transform.localRotation = turned;

            Send(drag, "OnDisable");

            Assert.Less(Quaternion.Angle(turned, drag.transform.localRotation), 0.01f);
        }

        [Test]
        public void Drag_CaughtWhileStillTilted_IsUprightAgain()
        {
            UIDragFeedback drag = CreateDrag(out PointerEventData pointer);
            drag.OnBeginDrag(pointer);
            drag.OnDrag(pointer);
            drag.OnEndDrag(pointer);
            Set(drag, "_tilt", 5f);
            drag.transform.localRotation = Quaternion.Euler(0f, 0f, 5f);

            drag.OnInitializePotentialDrag(pointer);

            Assert.Less(Quaternion.Angle(Quaternion.identity, drag.transform.localRotation), 0.01f);
        }

        private UIDragFeedback CreateDrag(out PointerEventData pointer)
        {
            var drag = Create<UIDragFeedback>();
            Set(drag, "_liftDuration", 0f);
            Set(drag, "_releaseDuration", 0f);
            pointer = new PointerEventData(null);
            return drag;
        }

        [Test]
        public void Drop_CandidateWhileInactive_LightsUpOnceEnabled()
        {
            var glow = Create<UIGlow>(Create<Canvas>().transform);
            var drop = Create<UIDropFeedback>();
            Set(drop, "_glow", glow);
            Set(drop, "_fadeDuration", 0f);
            drop.gameObject.SetActive(false);
            drop.SetCandidate(true);

            drop.gameObject.SetActive(true);
            Send(drop, "OnEnable");

            Assert.AreEqual(0.5f, glow.Intensity);
        }

        [Test]
        public void PatchReveal_UpdatesTheMaterialThatClearsItsMask()
        {
            UIPatchReveal reveal = CreatePatchReveal();
            _ = reveal.Play();
            Canvas.ForceUpdateCanvases();

            Send(reveal, "SetProgress", 0.5f);

            CanvasRenderer renderer = reveal.GetComponent<CanvasRenderer>();
            Assert.Greater(renderer.popMaterialCount, 0);
            Assert.AreEqual(0.5f, renderer.GetPopMaterial(0).GetFloat("_Progress"), 0.001f);
            reveal.Stop();
        }

        [Test]
        public void PatchReveal_CopyOfARevealedObject_Plays()
        {
            UIPatchReveal reveal = CreatePatchReveal();
            _ = reveal.Play();
            reveal.Stop();
            UIPatchReveal copy = Track(Object.Instantiate(reveal.gameObject, reveal.transform.parent)).GetComponent<UIPatchReveal>();

            _ = copy.Play();

            Assert.IsTrue(copy.IsPlaying);
            Assert.AreNotSame(reveal.GetComponent<Image>().material, copy.GetComponent<Image>().material);
            copy.Stop();
        }

        private UIPatchReveal CreatePatchReveal()
        {
            var reveal = Create<UIPatchReveal>(Create<Canvas>().transform);
            Set(reveal, "_shader", Shader.Find("MyUnityPackage/UI/PatchReveal"));
            return reveal;
        }
    }
}
