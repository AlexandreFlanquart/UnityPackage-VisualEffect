using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using MyUnityPackage.Toolkit;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;

[assembly: InternalsVisibleTo("MyUnityPackage.VisualEffect.EditorTests")]

namespace MyUnityPackage.VisualEffect.Editor
{
    /// <summary>
    /// Keeps the scripting defines of the optional modules in sync with the project, on every platform:
    /// DOTWEEN when DOTween is installed (tween presets), MM_FEEL when FEEL is installed (FeelEffect).
    /// </summary>
    [InitializeOnLoad]
    public static class OptionalModuleDefines
    {
        private const string DOTweenDefine = "DOTWEEN";
        private const string DOTweenDll = "DOTween.dll";
        private const string FeelDefine = "MM_FEEL";
        private const string FeelScript = "MMF_Player";

        // The assemblies MyUnityPackage.VisualEffect.FEEL references: the player moved to Tools in FEEL 5.
        private static readonly string[] FeelAssemblies = { "MoreMountains.Feedbacks.dll", "MoreMountains.Tools.dll" };

        // Every platform this version of Unity knows: a build for another platform than the active one needs them too.
        internal static readonly NamedBuildTarget[] BuildTargets = typeof(NamedBuildTarget)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.FieldType == typeof(NamedBuildTarget) && !field.IsDefined(typeof(ObsoleteAttribute)))
            .Select(field => (NamedBuildTarget)field.GetValue(null))
            .Where(target => target != NamedBuildTarget.Unknown)
            .ToArray();

        static OptionalModuleDefines()
        {
            // Delay to avoid touching PlayerSettings during the InitializeOnLoad callback.
            EditorApplication.delayCall += UpdateDefines;
            // DOTween or FEEL removed: their module no longer compiles, so no reload comes to remove the define.
            CompilationPipeline.compilationFinished += _ => EditorApplication.delayCall += UpdateDefines;
        }

        private static void UpdateDefines()
        {
            // From the files, not the loaded assemblies: those stay in memory after the asset is deleted.
            bool dotweenPresent = CompilationPipeline.GetPrecompiledAssemblyNames().Contains(DOTweenDll);
            bool feelPresent = AssetDatabase.FindAssets($"{FeelScript} t:MonoScript")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Any(path => Path.GetFileNameWithoutExtension(path) == FeelScript
                             && FeelAssemblies.Contains(CompilationPipeline.GetAssemblyNameFromScriptPath(path)));

            bool changed = false;
            foreach (NamedBuildTarget buildTarget in BuildTargets)
            {
                string symbols = PlayerSettings.GetScriptingDefineSymbols(buildTarget);
                string synced = Sync(Sync(symbols, DOTweenDefine, dotweenPresent), FeelDefine, feelPresent);
                // Already in sync: avoid a useless recompile.
                if (synced == symbols) continue;
                PlayerSettings.SetScriptingDefineSymbols(buildTarget, synced);
                changed = true;
            }

            if (changed)
            {
                MUPLogger.Info("[VisualEffect] Scripting defines updated for every platform: "
                               + $"{DOTweenDefine} {(dotweenPresent ? "on" : "off")}, {FeelDefine} {(feelPresent ? "on" : "off")}.");
            }
        }

        internal static string Sync(string symbols, string define, bool present)
        {
            List<string> defines = symbols.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (present == defines.Contains(define)) return symbols;

            if (present) defines.Add(define);
            else defines.RemoveAll(other => other == define);
            return string.Join(";", defines);
        }
    }
}
