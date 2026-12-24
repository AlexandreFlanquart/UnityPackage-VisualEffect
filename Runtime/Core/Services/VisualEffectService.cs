using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Scene service resolving effect presets by id and playing them on any target.
    /// Registered in the Toolkit ServiceLocator (replaces the legacy static UIManager).
    /// </summary>
    public class VisualEffectService : MonoBehaviour
    {
        // Fallback asset looked up in a Resources folder when no library is assigned.
        private const string LibraryResourcePath = "VisualEffectLibrary";

        [Tooltip("Effect library; falls back to Resources/VisualEffectLibrary when empty.")]
        [SerializeField] private VisualEffectLibrarySO _library;

        private Dictionary<string, VisualEffectSO> _effectsById;

        private void Awake()
        {
            EnsureIndex();
            ServiceLocator.AddService<VisualEffectService>(gameObject, replaceExisting: true);
        }

        // Also called on demand: the ServiceLocator can hand this service over before its Awake.
        private void EnsureIndex()
        {
            if (_effectsById != null)
            {
                return;
            }

            if (_library == null)
            {
                _library = Resources.Load<VisualEffectLibrarySO>(LibraryResourcePath);
            }

            if (_library != null)
            {
                _effectsById = _library.BuildIndex();
                MUPLogger.Info($"VisualEffectService initialized with {_effectsById.Count} effect(s).", this);
            }
            else
            {
                _effectsById = new Dictionary<string, VisualEffectSO>();
                MUPLogger.Warning("VisualEffectService has no library assigned and none found in Resources.", this);
            }
        }

        private void OnDestroy()
        {
            ServiceLocator.RemoveService<VisualEffectService>(this);
        }

        /// <summary>
        /// Plays the effect registered under the given id on the target.
        /// </summary>
        public async Awaitable Play(string effectId, GameObject target, CancellationToken cancellationToken = default)
        {
            if (!TryGetEffect(effectId, out VisualEffectSO effect))
            {
                MUPLogger.Warning($"VisualEffectService: effect '{effectId}' not found in the library.", this);
                return;
            }

            if (target == null)
            {
                MUPLogger.Warning($"VisualEffectService: no target for '{effectId}', or a destroyed one.", this);
                return;
            }

            MUPLogger.Info($"VisualEffectService: playing '{effectId}' on '{target.name}'.", target, editorOnly: true);
            await effect.Play(target, cancellationToken);
        }

        /// <summary>
        /// Stops the effect registered under the given id on the target.
        /// </summary>
        public void Stop(string effectId, GameObject target)
        {
            if (TryGetEffect(effectId, out VisualEffectSO effect))
            {
                effect.Stop(target);
            }
        }

        /// <summary>
        /// Resolves an effect preset by id.
        /// </summary>
        public bool TryGetEffect(string effectId, out VisualEffectSO effect)
        {
            effect = null;
            if (string.IsNullOrEmpty(effectId))
            {
                return false;
            }
            EnsureIndex();
            return _effectsById.TryGetValue(effectId, out effect) && effect != null;
        }
    }
}
