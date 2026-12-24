using System;
using System.Threading;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Hit flash: the sprites show a flat colour for an instant, then get their own material back. The colour lives in
    /// a shared material (shader <c>MyUnityPackage/2D/Sprite Flash</c>), so the sprites' tint, animation and sorting are
    /// untouched and the SRP Batcher keeps working.
    /// </summary>
    public class SpriteFlash : MonoBehaviour
    {
        [Tooltip("Material shown during the flash, using the shader MyUnityPackage/2D/Sprite Flash. One asset per flash colour.")]
        [SerializeField] private Material _flashMaterial;

        [Tooltip("Sprites that flash. Leave empty to use every SpriteRenderer of this object and its children.")]
        [SerializeField] private SpriteRenderer[] _renderers = Array.Empty<SpriteRenderer>();

        [Tooltip("Seconds the flash stays on (unscaled time, so it also lasts through a hit-stop).")]
        [SerializeField, Min(0f)] private float _duration = 0.08f;

        private Material[] _originalMaterials;
        private bool _flashing;
        private float _endTime;

        /// <summary>
        /// Player setting: off = no flash at all, for photosensitive players. The game saves and restores it.
        /// </summary>
        public static bool FlashEnabled { get; set; } = true;

        private void Awake()
        {
            if (_renderers.Length == 0) _renderers = GetComponentsInChildren<SpriteRenderer>(true);
            _originalMaterials = new Material[_renderers.Length];
        }

        /// <summary>Plays the flash. A call during a flash extends it, it never blinks.</summary>
        public void Play()
        {
            if (!FlashEnabled || _flashMaterial == null || !isActiveAndEnabled) return;

            // Not unscaledTime: during a physics step (OnCollisionEnter2D) it gives the time of the step, late on the frame.
            _endTime = Time.realtimeSinceStartup + _duration;
            if (_flashing) return;

            _flashing = true;
            for (int i = 0; i < _renderers.Length; i++)
            {
                _originalMaterials[i] = null;
                if (_renderers[i] == null) continue;
                // Already flashing through another SpriteFlash: that one gives the material back.
                Material current = _renderers[i].sharedMaterial;
                if (current != null && current.shader == _flashMaterial.shader) continue;
                _originalMaterials[i] = current;
                _renderers[i].sharedMaterial = _flashMaterial;
            }
            _ = WaitForEnd(destroyCancellationToken);
        }

        private async Awaitable WaitForEnd(CancellationToken cancellationToken)
        {
            try
            {
                while (_flashing && Time.realtimeSinceStartup < _endTime)
                {
                    await Awaitable.NextFrameAsync(cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            Restore();
        }

        private void OnDisable() => Restore();

        private void Restore()
        {
            if (!_flashing) return;
            _flashing = false;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_originalMaterials[i] == null || _renderers[i] == null) continue;
                // A material set by the game during the flash (dissolve...) stays. Compared by shader: reading
                // renderer.material during the flash replaces the flash material with a copy of it.
                Material current = _renderers[i].sharedMaterial;
                if (current == null || current.shader != _flashMaterial.shader) continue;
                _renderers[i].sharedMaterial = _originalMaterials[i];
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => FlashEnabled = true;
    }
}
