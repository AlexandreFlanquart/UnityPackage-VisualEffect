using System.Collections.Generic;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Asset listing every effect playable by id through the VisualEffectService.
    /// Replaces the legacy Resources.LoadAll scan of individual transition assets.
    /// </summary>
    [CreateAssetMenu(fileName = "VisualEffectLibrary", menuName = "MyUnityPackage/Visual Effects/Library")]
    public class VisualEffectLibrarySO : ScriptableObject
    {
        [SerializeField] private List<VisualEffectSO> _effects = new List<VisualEffectSO>();

        /// <summary>
        /// Builds the id-to-effect lookup. On duplicated ids, the first entry wins.
        /// </summary>
        public Dictionary<string, VisualEffectSO> BuildIndex()
        {
            var index = new Dictionary<string, VisualEffectSO>(_effects.Count);
            foreach (VisualEffectSO effect in _effects)
            {
                if (effect == null)
                {
                    continue;
                }
                if (!index.TryAdd(effect.EffectId, effect))
                {
                    MUPLogger.Warning($"VisualEffectLibrary '{name}': duplicated effect id '{effect.EffectId}' ignored.", effect);
                }
            }
            return index;
        }
    }
}
