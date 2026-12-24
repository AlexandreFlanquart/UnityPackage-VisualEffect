using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect.Tests
{
    public class RewardTests : EffectTestBase
    {
        [Test]
        public void Shine_BuiltUnderADisabledCanvas_ShinesOnceTheCanvasIsEnabled()
        {
            const AdditionalCanvasShaderChannels channels = AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            var canvas = Create<Canvas>();
            canvas.enabled = false;
            Create<Image>(canvas.transform).gameObject.AddComponent<UIShine>();
            Canvas.ForceUpdateCanvases();

            canvas.enabled = true;
            Canvas.ForceUpdateCanvases();

            Assert.AreEqual(channels, canvas.additionalShaderChannels & channels);
        }

        [Test]
        public void Burst_Stop_EndsItsLoopingParticles()
        {
            UIRewardBurst burst = CreateBurst(true, out UIParticleBurst particles);

            burst.Play();
            var emitters = Get<IList>(particles, "_emitters");
            Assert.AreEqual(1, emitters.Count, "the loop did not start");
            burst.Stop();

            Assert.IsFalse(Get<bool>(emitters[0], "Looping"));
        }

        [Test]
        public void RewardBurst_WithoutLoop_LeavesTheIdleLoopOfItsParticles()
        {
            UIRewardBurst burst = CreateBurst(false, out UIParticleBurst particles);
            var idle = CreateAsset<UIParticleBurstProfileSO>();
            Set(idle, "_loop", true);
            _ = particles.Play(idle);

            burst.Play();

            Assert.IsTrue(Get<bool>(Get<IList>(particles, "_emitters")[0], "Looping"));
        }

        private UIRewardBurst CreateBurst(bool loop, out UIParticleBurst particles)
        {
            var burst = Create<UIRewardBurst>(Create<Canvas>().transform);
            particles = Create<UIParticleBurst>(burst.transform);
            var profile = CreateAsset<UIParticleBurstProfileSO>();
            Set(profile, "_loop", loop);
            System.Type layerType = typeof(UIRewardBurst).GetNestedType("ParticleLayer", System.Reflection.BindingFlags.NonPublic);
            object layer = System.Activator.CreateInstance(layerType, true);
            Set(layer, "particles", particles);
            Set(layer, "profile", profile);
            var layers = System.Array.CreateInstance(layerType, 1);
            layers.SetValue(layer, 0);
            Set(burst, "_particles", layers);
            return burst;
        }
    }
}
