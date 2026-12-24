using System;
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

        // The controller with this preset's clip in it, shared by every target.
        [NonSerialized] private AnimatorOverrideController _override;

        /// <summary>
        /// Plays the clip and completes when it ends. The target then sits in the final pose of the clip, and an Animator
        /// that had its own controller gets it back, restarted from its entry state.
        /// </summary>
        public override Awaitable Play(GameObject target, CancellationToken cancellationToken = default) =>
            RunningEffects.Play(this, target, typeof(AnimationEffectSO), PlayClip, cancellationToken);

        private async Awaitable PlayClip(GameObject target, CancellationToken cancellationToken)
        {
            if (_animationClip == null || _animatorController == null)
            {
                MUPLogger.Warning($"[{name}] Missing animation clip or animator controller.", this);
                return;
            }
            if (!TryUpdateOverride())
            {
                MUPLogger.Warning($"[{name}] Controller '{_animatorController.name}' has no clip to override.", this);
                return;
            }

            if (!target.TryGetComponent(out Animator animator))
            {
                animator = target.AddComponent<Animator>();
            }

            MUPLogger.Info($"[{name}] Playing clip '{_animationClip.name}' on '{target.name}'.", target, editorOnly: true);

            RuntimeAnimatorController ownController = animator.runtimeAnimatorController;
            animator.runtimeAnimatorController = _override;
            animator.Play(DefaultStateName, 0, 0f);
            try
            {
                bool unscaledTime = animator.updateMode == AnimatorUpdateMode.UnscaledTime;
                await UITween.Run(_animationClip.length, _ => { }, EaseType.Linear, unscaledTime, cancellationToken);
            }
            finally
            {
                // Unless the game destroyed it, or gave it another controller meanwhile.
                if (animator != null && animator.runtimeAnimatorController == _override)
                {
                    animator.runtimeAnimatorController = ownController;
                    // After the change of controller, which puts the target back in its pose of before the clip.
                    _animationClip.SampleAnimation(target, _animationClip.length);
                }
            }
        }

        // Swaps the controller's first clip for this preset's one. False when the controller has no clip.
        private bool TryUpdateOverride()
        {
            if (_override == null || _override.runtimeAnimatorController != _animatorController)
            {
                _override = new AnimatorOverrideController(_animatorController);
            }

            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            _override.GetOverrides(overrides);
            if (overrides.Count == 0)
            {
                return false;
            }
            if (overrides[0].Value != _animationClip)
            {
                overrides[0] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[0].Key, _animationClip);
                _override.ApplyOverrides(overrides);
            }
            return true;
        }

        /// <summary>
        /// Ends the clip on the target, which lands in its final pose. Does nothing if it is not playing there.
        /// </summary>
        public override void Stop(GameObject target) => RunningEffects.Stop(this, target);
    }
}
