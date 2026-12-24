using System;
using System.Threading;
using MoreMountains.Feedbacks;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Adapter exposing a FEEL MMF_Player as an IVisualEffect, so feedbacks authored in the inspector can be played,
    /// awaited and cancelled from code like any effect. It is a component, not a preset: it cannot be assigned in a
    /// VisualEffectPlayer, a sequence or the library.
    /// </summary>
    public class FeelEffect : MonoBehaviour, IVisualEffect
    {
        [Tooltip("FEEL player to drive. Defaults to the MMF_Player on this GameObject.")]
        [SerializeField] private MMF_Player _player;

        private void Awake()
        {
            if (_player == null)
            {
                TryGetComponent(out _player);
            }
            if (_player == null)
            {
                MUPLogger.Warning("FeelEffect has no MMF_Player assigned.", this);
            }
        }

        /// <summary>
        /// Plays the feedbacks and completes when the player stops.
        /// The target parameter is ignored: FEEL feedbacks target their own scene objects.
        /// </summary>
        public async Awaitable Play(GameObject target, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_player == null)
            {
                return;
            }

            MUPLogger.Info($"FeelEffect '{name}' playing '{_player.name}'.", this, editorOnly: true);
            _player.PlayFeedbacks();

            try
            {
                // FEEL leaves IsPlaying at true on a player deactivated while it plays.
                while (_player != null && _player.IsPlaying && _player.gameObject.activeInHierarchy)
                {
                    await Awaitable.NextFrameAsync(cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                Stop(target);
                throw;
            }
        }

        /// <inheritdoc />
        public void Stop(GameObject target)
        {
            if (_player != null)
            {
                _player.StopFeedbacks();
            }
        }
    }
}
