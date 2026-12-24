using MyUnityPackage.VisualEffect.Editor;
using NUnit.Framework;
using UnityEditor.Build;

namespace MyUnityPackage.VisualEffect.Tests
{
    public class OptionalModuleDefinesTests
    {
        [Test]
        public void Defines_CoverTheOtherPlatforms()
        {
            CollectionAssert.IsSubsetOf(
                new[] { NamedBuildTarget.Standalone, NamedBuildTarget.Server, NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.WebGL },
                OptionalModuleDefines.BuildTargets);
            CollectionAssert.DoesNotContain(OptionalModuleDefines.BuildTargets, NamedBuildTarget.Unknown);
        }

        [TestCase("", true, "MM_FEEL")]
        [TestCase("GAME;DOTWEEN", true, "GAME;DOTWEEN;MM_FEEL")]
        [TestCase("GAME;MM_FEEL;DOTWEEN", true, "GAME;MM_FEEL;DOTWEEN")]
        [TestCase("GAME;MM_FEEL;DOTWEEN", false, "GAME;DOTWEEN")]
        [TestCase("GAME;MM_FEEL_DEMO", false, "GAME;MM_FEEL_DEMO")]
        public void Sync_TouchesOnlyItsDefine(string symbols, bool present, string expected)
        {
            Assert.AreEqual(expected, OptionalModuleDefines.Sync(symbols, "MM_FEEL", present));
        }
    }
}
