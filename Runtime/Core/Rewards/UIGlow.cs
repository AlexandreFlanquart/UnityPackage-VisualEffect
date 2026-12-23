using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>Light shape drawn by a <see cref="UIGlow"/>. The values are read by the UIGlow shader.</summary>
    public enum UIGlowShape
    {
        /// <summary>Glowing outline of a card or a button, with rounded corners.</summary>
        Frame = 1,
        /// <summary>Soft disc: glow behind an item, or a flash.</summary>
        Halo = 2,
        /// <summary>Two fans of light beams turning against each other.</summary>
        Rays = 3,
        /// <summary>Circle whose radius follows Progress: shock wave.</summary>
        Ring = 4,
        /// <summary>Wisps of light rising inside the rect.</summary>
        Aura = 5,
        /// <summary>Thin needles shot from the center, following Progress.</summary>
        Streaks = 6
    }

    /// <summary>
    /// Light drawn by a shader, without any texture. Put it behind or in front of an element: the light may spill out of
    /// the rect. All the glows of a canvas share one material, and their idle motion does not rebuild the canvas.
    /// Runs on unscaled time and never blocks clicks.
    /// </summary>
    [AddComponentMenu("MyUnityPackage/Visual Effects/UI Glow")]
    [RequireComponent(typeof(CanvasRenderer))]
    public class UIGlow : MaskableGraphic
    {
        private const string ShaderName = "MyUnityPackage/UI/Glow";
        private const AdditionalCanvasShaderChannels Channels =
            AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;

        private static readonly int UnscaledTimeId = Shader.PropertyToID("_MUPUnscaledTime");
        private static Material _sharedMaterial;

        [Tooltip("UIGlow shader. Filled automatically; keep it assigned so builds include the shader.")]
        [SerializeField] private Shader _shader;
        [Tooltip("What is drawn: frame, halo, rays, ring, aura or streaks.")]
        [SerializeField] private UIGlowShape _shape = UIGlowShape.Halo;
        [Tooltip("Strength of the light. Above 1, the brightest parts turn white.")]
        [SerializeField, Min(0f)] private float _intensity = 1f;
        [Tooltip("Frame, Ring, Streaks: line width in pixels. Halo: share of the disc at full strength (0-1). Rays: share of the circle covered (0-1). Aura: density (0-1).")]
        [SerializeField, Min(0f)] private float _thickness = 0.2f;
        [Tooltip("Frame, Ring: reach of the glow in pixels. Rays: softness of the edges (0-1). Unused by the other shapes.")]
        [SerializeField, Min(0f)] private float _softness = 1f;
        [Tooltip("Frame: corner radius in pixels.")]
        [SerializeField, Min(0f)] private float _cornerRadius = 24f;
        [Tooltip("Rays, Streaks: number of beams. Aura: how fine the wisps are.")]
        [SerializeField, Min(1f)] private float _count = 12f;
        [Tooltip("How much the light flickers and frays. 0 = perfectly steady.")]
        [SerializeField, Range(0f, 1f)] private float _turbulence = 0.3f;
        [Tooltip("Speed of the idle motion. 0 = still.")]
        [SerializeField] private float _speed = 1f;
        [Tooltip("How much the brightest parts turn white. 0 = keeps the pure color.")]
        [SerializeField, Range(0f, 1f)] private float _hotCore = 0.7f;
        [Tooltip("0 = adds light, for dark screens. 1 = paints over, for light screens where added light is invisible.")]
        [SerializeField, Range(0f, 1f)] private float _solid;
        [Tooltip("Ring: radius, as a share of the rect. Streaks: path of the needles, 1 = gone. Usually driven by UIRewardBurst.")]
        [SerializeField, Range(0f, 1f)] private float _progress = 1f;
        [Tooltip("Changes the pattern, so neighbouring glows do not move in sync.")]
        [SerializeField] private float _seed;

        /// <summary>Strength of the light. Above 1, the brightest parts turn white.</summary>
        public float Intensity { get => _intensity; set => Set(ref _intensity, value); }

        /// <summary>Line width, or share covered, depending on the shape.</summary>
        public float Thickness { get => _thickness; set => Set(ref _thickness, value); }

        /// <summary>Reach of the glow around the line (Frame, Ring), or softness of the beams (Rays).</summary>
        public float Softness { get => _softness; set => Set(ref _softness, value); }

        /// <summary>How much the light flickers and frays, 0 to 1.</summary>
        public float Turbulence { get => _turbulence; set => Set(ref _turbulence, value); }

        /// <summary>Radius of a Ring, or path of the Streaks, 0 to 1.</summary>
        public float Progress { get => _progress; set => Set(ref _progress, value); }

        /// <summary>One material for every glow, so they batch.</summary>
        public override Material defaultMaterial
        {
            get
            {
                if (_sharedMaterial != null) return _sharedMaterial;
                Shader shader = _shader != null ? _shader : Shader.Find(ShaderName);
                if (shader == null) return base.defaultMaterial;
                _sharedMaterial = new Material(shader) { name = "UIGlow (shared)", hideFlags = HideFlags.HideAndDontSave };
                return _sharedMaterial;
            }
        }

        // The shaders read one global clock instead of a value per element: idle motion costs no canvas rebuild,
        // and keeps going while Time.timeScale is 0.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartClock()
        {
            Canvas.willRenderCanvases -= PushClock;
            Canvas.willRenderCanvases += PushClock;
        }

        private static void PushClock() => Shader.SetGlobalFloat(UnscaledTimeId, Time.unscaledTime);

        protected override void OnEnable()
        {
            base.OnEnable();
            EnableChannels(canvas);
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            if (isActiveAndEnabled) EnableChannels(canvas);
        }

        /// <summary>Makes a canvas send the extra vertex data the glow and shine shaders read.</summary>
        internal static void EnableChannels(Canvas canvas)
        {
            if (canvas != null && (canvas.additionalShaderChannels & Channels) != Channels)
                canvas.additionalShaderChannels |= Channels;
        }

        /// <summary>Light is decorative: it never blocks a click.</summary>
        public override bool Raycast(Vector2 sp, Camera eventCamera) => false;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f) return;

            Vector2 half = rect.size * 0.5f;
            Vector2 center = rect.center;
            // Frame and Ring spill out of the rect; the shader fades the glow to nothing at twice the softness.
            float spill = _shape == UIGlowShape.Frame || _shape == UIGlowShape.Ring ? _softness * 2f + _thickness : 0f;
            Vector2 outer = half + new Vector2(spill, spill);

            var uv1 = new Vector4((float)_shape, _cornerRadius, _thickness, _softness);
            var uv2 = new Vector4(_intensity, _turbulence, _speed, _seed);
            var uv3 = new Vector4(_count, _solid, _hotCore, _progress);
            AddCorner(vh, center, new Vector2(-outer.x, -outer.y), half, uv1, uv2, uv3);
            AddCorner(vh, center, new Vector2(-outer.x, outer.y), half, uv1, uv2, uv3);
            AddCorner(vh, center, new Vector2(outer.x, outer.y), half, uv1, uv2, uv3);
            AddCorner(vh, center, new Vector2(outer.x, -outer.y), half, uv1, uv2, uv3);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        private void AddCorner(VertexHelper vh, Vector2 center, Vector2 offset, Vector2 half, Vector4 uv1, Vector4 uv2, Vector4 uv3)
        {
            UIVertex vertex = UIVertex.simpleVert;
            vertex.position = center + offset;
            vertex.color = color;
            vertex.uv0 = new Vector4(offset.x, offset.y, half.x, half.y);
            vertex.uv1 = uv1;
            vertex.uv2 = uv2;
            vertex.uv3 = uv3;
            vh.AddVert(vertex);
        }

        private void Set(ref float field, float value)
        {
            if (Mathf.Approximately(field, value)) return;
            field = value;
            SetVerticesDirty();
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            _shader = Shader.Find(ShaderName);
            raycastTarget = false;
        }
#endif
    }
}
