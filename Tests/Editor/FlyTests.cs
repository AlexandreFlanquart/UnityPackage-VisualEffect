using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect.Tests
{
    public class FlyTests : EffectTestBase
    {
        private UIFlyService CreateService() => Create<UIFlyService>(Create<Canvas>().transform);

        private UIFlyTarget CreateTarget(string id)
        {
            var target = Create<UIFlyTarget>(Create<Canvas>().transform);
            Set(target, "_id", id);
            return target;
        }

        [Test]
        public void Path_StartsAndEndsOnItsPoints([Values(0, 1, 2, 3)] int mode, [Values(0f, 1f, 2.5f, 4f)] float phase)
        {
            var profile = CreateAsset<UIFlyProfileSO>();
            Set(profile, "_pathMode", mode);
            var start = new Vector2(10f, 20f);
            var end = new Vector2(300f, -40f);

            Assert.Less(Vector2.Distance(start, profile.EvaluatePath(start, end, 0f, 1f, phase)), 0.01f);
            Assert.Less(Vector2.Distance(end, profile.EvaluatePath(start, end, 1f, 1f, phase)), 0.01f);
        }

        [Test]
        public void FloatWobble_HasNoJumpWhereTheZipStarts([Values(0f, 1f, 2.5f)] float phase)
        {
            const float portion = 0.5f;
            var profile = CreateAsset<UIFlyProfileSO>();
            Set(profile, "_pathMode", 3);
            Set(profile, "_floatPortion", portion);

            Vector2 before = profile.EvaluatePath(Vector2.zero, Vector2.right * 300f, portion - 0.0001f, 1f, phase);
            Vector2 after = profile.EvaluatePath(Vector2.zero, Vector2.right * 300f, portion + 0.0001f, 1f, phase);

            Assert.Less(Vector2.Distance(before, after), 0.5f);
        }

        [Test]
        public void Fly_BeforeTheAwakeOfTheService_TakesOff()
        {
            UIFlyService service = CreateService();
            UIFlyTarget target = CreateTarget("xp");

            Awaitable fly = service.Fly(null, Vector2.zero, target.RectTransform, 3, CreateAsset<UIFlyProfileSO>());

            Assert.IsFalse(fly.GetAwaiter().IsCompleted);
        }

        [Test]
        public void NewService_FindsTheTargetsAlreadyEnabled()
        {
            UIFlyTarget target = CreateTarget("xp");
            UIFlyService service = CreateService();
            try
            {
                Send(service, "Awake");

                Assert.IsTrue(service.TryGetTarget("xp", out UIFlyTarget found));
                Assert.AreSame(target, found);
            }
            finally
            {
                Send(service, "OnDestroy");
            }
        }

        [Test]
        public void ScreenPoint_OfAWorldCanvasWithoutCamera_UsesTheMainCamera()
        {
            // The open scene may already have one.
            if (Camera.main == null) Create<Camera>().tag = "MainCamera";
            Camera camera = Camera.main;
            var canvas = Create<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.position = camera.transform.TransformPoint(new Vector3(3f, 2f, 10f));
            RectTransform rect = Create<Image>(canvas.transform).rectTransform;

            Vector2 expected = camera.WorldToScreenPoint(rect.position);
            Assert.Less(Vector2.Distance(expected, UIFlyService.ScreenPointOf(rect)), 0.5f);
        }

        [Test]
        public void Punch_DuringAnotherScaleEffect_KeepsItsScale()
        {
            UIFlyTarget target = CreateTarget("xp");
            Send(target, "OnEnable");
            SettleScale(target);
            target.transform.localScale = Vector3.one * 1.12f;

            target.Punch(1.2f, 0.2f);
            Send(target, "OnDisable");

            Assert.AreEqual(Vector3.one, target.transform.localScale);
        }

        [Test]
        public void DisabledTarget_StillKnownByAService_IsNotFound()
        {
            UIFlyTarget target = CreateTarget("xp");
            UIFlyService service = CreateService();
            Send(service, "RegisterTarget", target);
            Assert.IsTrue(service.TryGetTarget("xp", out _));

            target.gameObject.SetActive(false);

            Assert.IsFalse(service.TryGetTarget("xp", out _));
        }

        [Test]
        public void Punch_GrowsFromTheCurrentScale()
        {
            UIFlyTarget target = CreateTarget("xp");
            target.transform.localScale = Vector3.zero;
            Send(target, "OnEnable");
            target.transform.localScale = Vector3.one;

            target.Punch(1.2f, 0.2f);

            Assert.AreEqual(Vector3.one, target.transform.localScale);
        }
    }
}
