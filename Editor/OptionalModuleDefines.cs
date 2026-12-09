using System;
using System.Collections.Generic;
using System.Linq;
using MyUnityPackage.Toolkit;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;

namespace MyUnityPackage.VisualEffect.Editor
{
    /// <summary>
    /// Keeps the scripting defines of the optional modules in sync with the project:
    /// DOTWEEN when DOTween is installed (tween presets), MM_FEEL when FEEL is installed (FeelEffect).
    /// Only the active build target group is updated.
    /// </summary>
    [InitializeOnLoad]
    public static class OptionalModuleDefines
    {
        private const string DOTweenDefine = "DOTWEEN";
        private const string DOTweenAssemblyName = "DOTween";
        private const string FeelDefine = "MM_FEEL";
        private const string FeelAssemblyName = "MoreMountains.Feedbacks";

        static OptionalModuleDefines()
        {
            // Delay to avoid touching PlayerSettings during the InitializeOnLoad callback.
            EditorApplication.delayCall += UpdateDefines;
        }

        private static void UpdateDefines()
        {
            // DOTween ships as a precompiled DLL, FEEL as assembly definitions.
            bool dotweenPresent = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == DOTweenAssemblyName);
            bool feelPresent = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(FeelAssemblyName) != null;

            NamedBuildTarget buildTarget = NamedBuildTarget.FromBuildTargetGroup(
                BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget));

            List<string> defines = PlayerSettings.GetScriptingDefineSymbols(buildTarget)
                .Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();

            bool changed = Sync(defines, DOTweenDefine, dotweenPresent, "DOTween");
            changed |= Sync(defines, FeelDefine, feelPresent, "FEEL");

            // Already in sync: avoid a useless recompile.
            if (changed) PlayerSettings.SetScriptingDefineSymbols(buildTarget, string.Join(";", defines));
        }

        private static bool Sync(List<string> defines, string define, bool present, string moduleName)
        {
            if (present == defines.Contains(define)) return false;

            if (present)
            {
                defines.Add(define);
                MUPLogger.Info($"[VisualEffect] {moduleName} detected: adding the {define} scripting define.");
            }
            else
            {
                defines.Remove(define);
                MUPLogger.Info($"[VisualEffect] {moduleName} not found: removing the {define} scripting define.");
            }
            return true;
        }
    }
}
