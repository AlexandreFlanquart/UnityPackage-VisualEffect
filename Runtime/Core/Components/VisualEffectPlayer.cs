using System;
using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;
using UnityEngine.Events;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Inspector-first entry point: plays a list of effect presets on this GameObject
    /// (or per-entry target overrides), sequentially or all at once.
    /// </summary>
    public class VisualEffectPlayer : MonoBehaviour
    {
        [Serializable]
        private class EffectEntry
        {
            [Tooltip("Effect preset to play.")]
            public VisualEffectSO effect;
            [Tooltip("Optional target; defaults to this GameObject.")]
            public GameObject targetOverride;
        }

        [SerializeField] private List<EffectEntry> _effects = new List<EffectEntry>();
        [Tooltip("Play the effects automatically when the object is enabled.")]
        [SerializeField] private bool _playOnEnable;
        [Tooltip("Play entries one after the other instead of all at once.")]
        [SerializeField] private bool _sequential;

        [Header("Events")]
        [SerializeField] private UnityEvent _onStarted;
        [SerializeField] private UnityEvent _onCompleted;

        private CancellationTokenSource _playCts;

        private void OnEnable()
        {
            if (_playOnEnable)
            {
                Play();
            }
        }

        private void OnDisable()
        {
            CancelCurrentPlayback();
        }

        /// <summary>
        /// Plays all effects (fire and forget, UnityEvent/Button friendly).
        /// </summary>
        public async void Play()
        {
            try
            {
                await PlayAsync();
            }
            catch (OperationCanceledException)
            {
                // Playback interrupted (Stop, disable or destroy): expected, nothing to do.
            }
        }

        /// <summary>
        /// Plays all effects and completes when the last one ends.
        /// Calling it again while playing cancels the previous playback.
        /// </summary>
        public async Awaitable PlayAsync(CancellationToken cancellationToken = default)
        {
            CancelCurrentPlayback();
            _playCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            CancellationToken token = _playCts.Token;

            MUPLogger.Info($"VisualEffectPlayer '{name}' playing {_effects.Count} effect(s).", this, editorOnly: true);
            _onStarted?.Invoke();

            if (_sequential)
            {
                foreach (EffectEntry entry in _effects)
                {
                    if (entry.effect == null)
                    {
                        continue;
                    }
                    await entry.effect.Play(ResolveTarget(entry), token);
                }
            }
            else
            {
                var running = new List<Awaitable>(_effects.Count);
                foreach (EffectEntry entry in _effects)
                {
                    if (entry.effect == null)
                    {
                        continue;
                    }
                    running.Add(entry.effect.Play(ResolveTarget(entry), token));
                }
                await AwaitableUtility.WhenAll(running);
            }

            _onCompleted?.Invoke();
        }

        /// <summary>
        /// Cancels the current playback and stops every effect on its target.
        /// </summary>
        public void Stop()
        {
            CancelCurrentPlayback();
            foreach (EffectEntry entry in _effects)
            {
                entry.effect?.Stop(ResolveTarget(entry));
            }
        }

        private GameObject ResolveTarget(EffectEntry entry)
        {
            return entry.targetOverride != null ? entry.targetOverride : gameObject;
        }

        private void CancelCurrentPlayback()
        {
            if (_playCts != null)
            {
                _playCts.Cancel();
                _playCts.Dispose();
                _playCts = null;
            }
        }
    }
}
