using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Plays an AnimationClip through an AnimatorOverrideController: the "by animation" setup path.
    /// The base controller must contain a state named "Default" whose clip gets swapped at runtime.
    /// </summary>
    [CreateAssetMenu(fileName = "AnimationEffect", menuName = "MyUnityPackage/Visual Effects/Animation Clip")]
    public class AnimationEffectSO : VisualEffectSO
    {
        // State name expected in the base controller; the clip is swapped into it at runtime.
        private const string DefaultStateName = "Default";

        [Header("Animation")]
        [SerializeField] private AnimationClip _animationClip;
        [SerializeField] private RuntimeAnimatorController _animatorController;

        /// <inheritdoc />
        public override async Awaitable Play(GameObject target, CancellationToken cancellationToken = default)
        {
            if (target == null || _animationClip == null || _animatorController == null)
            {
                MUPLogger.Warning($"[{name}] Missing target, animation clip or animator controller.", this);
                return;
            }

            if (!target.TryGetComponent(out Animator animator))
            {
                animator = target.AddComponent<Animator>();
            }

            // Override the controller's first clip with this preset's clip.
            var overrideController = new AnimatorOverrideController(_animatorController);
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrideController.GetOverrides(overrides);
            if (overrides.Count == 0)
            {
                MUPLogger.Warning($"[{name}] Controller '{_animatorController.name}' has no clip to override.", this);
                return;
            }
            overrides[0] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[0].Key, _animationClip);
            overrideController.ApplyOverrides(overrides);

            animator.runtimeAnimatorController = overrideController;
            animator.Play(DefaultStateName, 0, 0f);

            MUPLogger.Info($"[{name}] Playing clip '{_animationClip.name}' on '{target.name}'.", target, editorOnly: true);

            // Wait for the real clip duration (the legacy implementation returned immediately).
            await Awaitable.WaitForSecondsAsync(_animationClip.length, cancellationToken);
        }

        /// <inheritdoc />
        public override void Stop(GameObject target)
        {
            if (target != null && target.TryGetComponent(out Animator animator))
            {
                // Jump to the end of the state so the object lands in its final pose.
                animator.Play(DefaultStateName, 0, 1f);
            }
        }
    }
}
