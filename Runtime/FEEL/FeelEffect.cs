using System.Threading;
using MoreMountains.Feedbacks;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Adapter exposing a FEEL MMF_Player as an IVisualEffect, so feedbacks authored in the
    /// inspector can be awaited and used anywhere the package expects an effect.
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
            if (_player == null)
            {
                return;
            }

            MUPLogger.Info($"FeelEffect '{name}' playing '{_player.name}'.", this, editorOnly: true);
            _player.PlayFeedbacks();

            while (_player != null && _player.IsPlaying)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Awaitable.NextFrameAsync(cancellationToken);
            }
        }

        /// <inheritdoc />
        public void Stop(GameObject target)
        {
            _player?.StopFeedbacks();
        }
    }
}
