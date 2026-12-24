using System;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Reveals a whole UI hierarchy (images, texts...) like ink soaking into paper: fine specks appear all over
    /// the rect, grow and merge until the content is complete. Place it on the root of the content.
    /// On first play, an Image + Mask using the "MyUnityPackage/UI/PatchReveal" shader is added to this
    /// GameObject and enabled only while revealing, so the root must not hold a Graphic of its own. No DOTween required.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class UIPatchReveal : MonoBehaviour
    {
        private const string ShaderName = "MyUnityPackage/UI/PatchReveal";
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int PatchCountId = Shader.PropertyToID("_PatchCount");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private const float MaxSeed = 100f;

        [Tooltip("PatchReveal shader. Filled automatically; keep it assigned so builds include the shader.")]
        [SerializeField] private Shader _shader;
        [Tooltip("Time in seconds to go from nothing to the whole content.")]
        [SerializeField, Min(0.05f)] private float _duration = 1f;
        [Tooltip("Noise size across the width: higher = finer specks. The height follows the rect aspect ratio.")]
        [SerializeField, Min(1f)] private float _patchesAcross = 20f;
        [Tooltip("Revealed share of the content over normalized time.")]
        [SerializeField] private AnimationCurve _curve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        [Tooltip("On: a new speck pattern each time. Off: always the same pattern.")]
        [SerializeField] private bool _randomOrder = true;
        [Tooltip("On: plays while Time.timeScale is 0 (paused game, menus).")]
        [SerializeField] private bool _unscaledTime = true;

        // Serialized so that a copy (Instantiate) knows the ones it received with it.
        [SerializeField, HideInInspector] private Image _maskImage;
        [SerializeField, HideInInspector] private Mask _mask;

        private Material _material;
        private CancellationTokenSource _cts;

        /// <summary>True while the content is being revealed.</summary>
        public bool IsPlaying => _mask != null && _mask.enabled;

        private void Reset() => _shader = Shader.Find(ShaderName);

        /// <summary>
        /// Hides the content then reveals it patch by patch. Completes when everything is shown.
        /// Cancelling, disabling or calling <see cref="Stop"/> shows the whole content at once.
        /// </summary>
        public async Awaitable Play(CancellationToken cancellationToken = default)
        {
            Stop();
            if (!isActiveAndEnabled || !BeginMask()) return;

            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            CancellationToken token = _cts.Token;
            try
            {
                for (float elapsed = 0f; elapsed < _duration; elapsed += _unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime)
                {
                    SetProgress(_curve.Evaluate(elapsed / _duration));
                    await Awaitable.NextFrameAsync(token);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped early: the content is shown whole below.
            }
            finally
            {
                EndMask();
            }
        }

        /// <summary>Ends the reveal and shows the whole content.</summary>
        public void Stop()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            EndMask();
        }

        private bool BeginMask()
        {
            if (_maskImage == null && TryGetComponent(out Graphic _))
            {
                MUPLogger.Error($"[UIPatchReveal] '{name}' already holds a Graphic: put the component on a parent without one.", this);
                return false;
            }

            if (_material == null)
            {
                if (_shader == null) _shader = Shader.Find(ShaderName);
                if (_shader == null)
                {
                    MUPLogger.Error($"[UIPatchReveal] Shader '{ShaderName}' not found on '{name}'.", this);
                    return false;
                }
                _material = new Material(_shader) { hideFlags = HideFlags.HideAndDontSave };
            }

            // Set before the Mask is enabled: its stencil copy of the material starts hidden.
            Rect rect = ((RectTransform)transform).rect;
            float aspect = rect.width > 0f ? rect.height / rect.width : 1f;
            _material.SetVector(PatchCountId, new Vector4(_patchesAcross, _patchesAcross * aspect, 0f, 0f));
            _material.SetFloat(SeedId, _randomOrder ? UnityEngine.Random.Range(0f, MaxSeed) : 0f);
            _material.SetFloat(ProgressId, 0f);

            if (_maskImage == null)
            {
                _maskImage = gameObject.AddComponent<Image>();
                _maskImage.raycastTarget = false;
                _mask = gameObject.AddComponent<Mask>();
                _mask.showMaskGraphic = false;
            }
            // Always: the image of a copy still holds the material of the original.
            _maskImage.material = _material;
            _maskImage.enabled = true;
            _mask.enabled = true;
            return true;
        }

        // The Mask renders two stencil copies of the material, one that writes the stencil before the content and one that
        // clears it after: all three are updated.
        private void SetProgress(float progress)
        {
            _material.SetFloat(ProgressId, progress);
            _maskImage.materialForRendering.SetFloat(ProgressId, progress);
            CanvasRenderer canvasRenderer = _maskImage.canvasRenderer;
            if (canvasRenderer.popMaterialCount > 0) canvasRenderer.GetPopMaterial(0).SetFloat(ProgressId, progress);
        }

        private void EndMask()
        {
            if (_mask != null) _mask.enabled = false;
            if (_maskImage != null) _maskImage.enabled = false;
        }

        private void OnDisable() => Stop();

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
