using System.Threading;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Base class for every effect preset. Presets are stateless shared assets:
    /// all runtime state must live in the tween/animator, never in the asset itself.
    /// </summary>
    public abstract class VisualEffectSO : ScriptableObject, IVisualEffect
    {
        [Tooltip("Id used by VisualEffectService.Play(id, ...). Falls back to the asset name when empty.")]
        [SerializeField] private string _effectId;

        /// <summary>
        /// Id used to resolve this effect from a <see cref="VisualEffectLibrarySO"/>.
        /// </summary>
        public string EffectId => string.IsNullOrEmpty(_effectId) ? name : _effectId;

        /// <inheritdoc />
        public abstract Awaitable Play(GameObject target, CancellationToken cancellationToken = default);

        /// <inheritdoc />
        public abstract void Stop(GameObject target);
    }
}
