using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Band of light sweeping across an Image at regular intervals, to point at the button to press. Follows the shape of
    /// the sprite, sliced sprites included. All shining images share one material and the sweep does not rebuild the canvas.
    /// Runs on unscaled time. Does not work on TextMeshPro texts, which have their own shader.
    /// </summary>
    [AddComponentMenu("MyUnityPackage/Visual Effects/UI Shine")]
    [RequireComponent(typeof(Image))]
    [DisallowMultipleComponent]
    public class UIShine : BaseMeshEffect, IMaterialModifier
    {
        private const string ShaderName = "MyUnityPackage/UI/Shine";
        private static readonly int StencilId = Shader.PropertyToID("_Stencil");
        private static readonly int StencilOpId = Shader.PropertyToID("_StencilOp");
        private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
        private static readonly int StencilReadMaskId = Shader.PropertyToID("_StencilReadMask");
        private static readonly int StencilWriteMaskId = Shader.PropertyToID("_StencilWriteMask");
        private static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");
        private static Material _sharedMaterial;

        [Tooltip("UIShine shader. Filled automatically; keep it assigned so builds include the shader.")]
        [SerializeField] private Shader _shader;
        [Tooltip("Color of the light.")]
        [SerializeField] private Color _color = new Color(1f, 1f, 0.85f);
        [Tooltip("How much the light covers the image at its brightest.")]
        [SerializeField, Range(0f, 1f)] private float _strength = 0.85f;
        [Tooltip("Width of the band, as a share of the image.")]
        [SerializeField, Range(0.05f, 1f)] private float _width = 0.35f;
        [Tooltip("Slant of the band in degrees. 0 = vertical.")]
        [SerializeField, Range(-60f, 60f)] private float _angle = 20f;
        [Tooltip("Seconds of one sweep.")]
        [SerializeField, Min(0.05f)] private float _duration = 0.8f;
        [Tooltip("Seconds between two sweeps.")]
        [SerializeField, Min(0f)] private float _pause = 1.6f;
        [Tooltip("Shifts the sweep in seconds, so neighbouring buttons do not shine together.")]
        [SerializeField] private float _timeOffset;

        // Copy of the shared material carrying the stencil values of a parent Mask, if any.
        private Material _maskedMaterial;

        /// <summary>Color of the light.</summary>
        public Color Color
        {
            get => _color;
            set
            {
                if (_color == value) return;
                _color = value;
                if (graphic != null) graphic.SetVerticesDirty();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (graphic != null) graphic.SetMaterialDirty();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ReleaseMaskedMaterial();
            if (graphic != null) graphic.SetMaterialDirty();
        }

        // An image built under a disabled canvas has no canvas yet in ModifyMesh, which does not run again on activation.
        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            if (IsActive() && graphic != null) UIGlow.EnableChannels(graphic.canvas);
        }

        /// <summary>Swaps the default UI material for the shine one, keeping the stencil of a parent Mask.</summary>
        public Material GetModifiedMaterial(Material baseMaterial)
        {
            if (!isActiveAndEnabled) return baseMaterial;
            if (_sharedMaterial == null)
            {
                Shader shader = _shader != null ? _shader : Shader.Find(ShaderName);
                if (shader == null) return baseMaterial;
                _sharedMaterial = new Material(shader) { name = "UIShine (shared)", hideFlags = HideFlags.HideAndDontSave };
            }

            ReleaseMaskedMaterial();
            int stencil = baseMaterial.HasProperty(StencilId) ? (int)baseMaterial.GetFloat(StencilId) : 0;
            if (stencil == 0) return _sharedMaterial;

            _maskedMaterial = StencilMaterial.Add(_sharedMaterial, stencil,
                (StencilOp)(int)baseMaterial.GetFloat(StencilOpId), (CompareFunction)(int)baseMaterial.GetFloat(StencilCompId),
                (ColorWriteMask)(int)baseMaterial.GetFloat(ColorMaskId),
                (int)baseMaterial.GetFloat(StencilReadMaskId), (int)baseMaterial.GetFloat(StencilWriteMaskId));
            return _maskedMaterial;
        }

        /// <summary>Writes the position along the sweep and the settings into the vertices of the image.</summary>
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            UIGlow.EnableChannels(graphic.canvas);

            Rect rect = graphic.rectTransform.rect;
            float radians = _angle * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            // Half the length of the rect seen along the sweep: corners land exactly on 0 and 1.
            float reach = Mathf.Max(0.01f, (Mathf.Abs(direction.x) * rect.width + Mathf.Abs(direction.y) * rect.height) * 0.5f);

            Color light = QualitySettings.activeColorSpace == ColorSpace.Linear ? _color.linear : _color;
            var settings = new Vector4(_duration, _pause, _timeOffset, 0f);
            UIVertex vertex = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                float along = Vector2.Dot((Vector2)vertex.position - rect.center, direction) / reach * 0.5f + 0.5f;
                vertex.uv1 = new Vector4(along, _width, _strength * _color.a, 0f);
                vertex.uv2 = settings;
                vertex.uv3 = light;
                vh.SetUIVertex(vertex, i);
            }
        }

        private void ReleaseMaskedMaterial()
        {
            if (_maskedMaterial == null) return;
            StencilMaterial.Remove(_maskedMaterial);
            _maskedMaterial = null;
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            _shader = Shader.Find(ShaderName);
        }
#endif
    }
}
