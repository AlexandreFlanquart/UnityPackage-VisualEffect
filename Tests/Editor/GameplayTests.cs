using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MyUnityPackage.VisualEffect.Tests
{
    public class GameplayTests : EffectTestBase
    {
        [TearDown]
        public void RestoreTimeScale()
        {
            HitStop.Cancel();
            Time.timeScale = 1f;
        }

        [Test]
        public void HitStop_FullStop_LeavesAGamePausedMeanwhile()
        {
            HitStop.Play(0.1f, 0f);
            Time.timeScale = 0f;

            HitStop.Cancel();

            Assert.AreEqual(0f, Time.timeScale);
        }

        [Test]
        public void HitStop_Ends_GivesTimeBack()
        {
            HitStop.Play(0.1f, 0f);
            Assert.Less(Time.timeScale, 0.01f);

            HitStop.Cancel();

            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void Flash_KeepsAMaterialChangedMeanwhile()
        {
            SpriteFlash flash = CreateFlash(CreateFlashMaterial());
            var sprite = flash.GetComponent<SpriteRenderer>();
            Material dissolve = NewMaterial("Sprites/Default");
            flash.Play();
            sprite.sharedMaterial = dissolve;

            Send(flash, "OnDisable");

            Assert.AreSame(dissolve, sprite.sharedMaterial);
        }

        [Test]
        public void Flash_OnAMaterialInstancedMeanwhile_GivesTheOriginalBack()
        {
            Material flashMaterial = CreateFlashMaterial();
            SpriteFlash flash = CreateFlash(flashMaterial);
            var sprite = flash.GetComponent<SpriteRenderer>();
            Material original = NewMaterial("Sprites/Default");
            sprite.sharedMaterial = original;
            flash.Play();
            // What a game reading renderer.material during the flash does.
            sprite.sharedMaterial = Track(new Material(flashMaterial));

            Send(flash, "OnDisable");

            Assert.AreSame(original, sprite.sharedMaterial);
        }

        [Test]
        public void TwoFlashes_OnTheSameSprite_GiveItsMaterialBack()
        {
            Material flashMaterial = CreateFlashMaterial();
            SpriteFlash arm = CreateFlash(flashMaterial);
            var sprite = arm.GetComponent<SpriteRenderer>();
            Material original = NewMaterial("Sprites/Default");
            sprite.sharedMaterial = original;
            var boss = Create<SpriteFlash>();
            Set(boss, "_flashMaterial", flashMaterial);
            Set(boss, "_renderers", new[] { sprite });
            Send(boss, "Awake");

            boss.Play();
            arm.Play();
            Send(boss, "OnDisable");
            Send(arm, "OnDisable");

            Assert.AreSame(original, sprite.sharedMaterial);
        }

        private SpriteFlash CreateFlash(Material material)
        {
            var flash = Create<SpriteRenderer>().gameObject.AddComponent<SpriteFlash>();
            Set(flash, "_flashMaterial", material);
            Send(flash, "Awake");
            return flash;
        }

        private Material CreateFlashMaterial() => NewMaterial("MyUnityPackage/2D/Sprite Flash");

        private Material NewMaterial(string shader) => Track(new Material(Shader.Find(shader)));

        [Test]
        public void Occluder_TintedByTheGame_KeepsItsColor()
        {
            var fader = Create<SpriteRenderer>().gameObject.AddComponent<OcclusionFader>();
            Set(fader, "_profile", CreateAsset<OcclusionFadeProfileSO>());
            var sprite = fader.GetComponent<SpriteRenderer>();
            Send(fader, "Awake");
            Send(fader, "OnEnable");
            sprite.color = Color.blue;

            Send(fader, "OnDisable");

            Assert.AreEqual(Color.blue, sprite.color);
        }

        [Test]
        public void ScrollingBackground_OnASprite_IsRefused()
        {
            var background = Create<SpriteRenderer>().gameObject.AddComponent<ScrollingBackground>();

            Send(background, "Awake");

            Assert.IsFalse(background.enabled);
        }

        [TestCase("MyUnityPackage/2D/Sprite Flash")]
        [TestCase("MyUnityPackage/2D/Sprite Occlusion Reveal")]
        [TestCase("MyUnityPackage/UI/Shine")]
        [TestCase("MyUnityPackage/UI/Glow")]
        [TestCase("MyUnityPackage/UI/PatchReveal")]
        public void Shader_Compiles(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            Material material = Track(new Material(shader));
            for (int pass = 0; pass < material.passCount; pass++) ShaderUtil.CompilePass(material, pass, true);

            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
        }

#if MUP_CINEMACHINE
        [Test]
        public void CameraShake_BeforeItsAwake_Shakes()
        {
            var shake = Create<CameraShake>();
            Assert.DoesNotThrow(() => shake.Play(0.1f));
        }
#endif
    }
}
