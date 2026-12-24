using MyUnityPackage.Toolkit;
using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Scrolls a background texture endlessly: RawImage uvRect for UI, or UV offset of a mesh renderer (a Quad with an
    /// Unlit material) through a MaterialPropertyBlock. No material instantiation (mobile friendly).
    /// The texture wrap mode must be set to Repeat. Not for a SpriteRenderer, whose shaders ignore the UV offset.
    /// </summary>
    public class ScrollingBackground : MonoBehaviour
    {
        // URP shaders expose _BaseMap, built-in shaders expose _MainTex.
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int MainTexStId = Shader.PropertyToID("_MainTex_ST");
        private const string BaseMapProperty = "_BaseMap";

        [Tooltip("UV offset speed, in UV units per second.")]
        [SerializeField] private Vector2 _scrollSpeed = new Vector2(0.1f, 0f);
        [Tooltip("Use unscaled time (not affected by time scale, useful for menus or pause)")]
        [SerializeField] private bool _useUnscaledTime;

        private RawImage _rawImage;
        private Renderer _renderer;
        private MaterialPropertyBlock _propertyBlock;
        private int _stPropertyId;
        private Vector2 _tiling = Vector2.one;
        private Vector2 _offset;

        /// <summary>Scroll speed in UV units per second, adjustable at runtime.</summary>
        public Vector2 ScrollSpeed
        {
            get => _scrollSpeed;
            set => _scrollSpeed = value;
        }

        private void Awake()
        {
            if (TryGetComponent(out _rawImage))
            {
                _offset = new Vector2(_rawImage.uvRect.x, _rawImage.uvRect.y);
                return;
            }

            if (TryGetComponent(out _renderer) && !(_renderer is SpriteRenderer))
            {
                _propertyBlock = new MaterialPropertyBlock();
                Material material = _renderer.sharedMaterial;
                _stPropertyId = material != null && material.HasProperty(BaseMapProperty) ? BaseMapStId : MainTexStId;
                if (material != null)
                {
                    _tiling = material.mainTextureScale;
                    _offset = material.mainTextureOffset;
                }
                return;
            }

            MUPLogger.Warning($"[{name}] ScrollingBackground needs a RawImage or a mesh (a Quad with an Unlit material) on the same GameObject, not a sprite.", this);
            enabled = false;
        }

        private void Update()
        {
            float dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            _offset += _scrollSpeed * dt;
            // Keep the offset in [0,1] to preserve float precision over long sessions.
            _offset.x = Mathf.Repeat(_offset.x, 1f);
            _offset.y = Mathf.Repeat(_offset.y, 1f);

            if (_rawImage != null)
            {
                Rect uv = _rawImage.uvRect;
                uv.x = _offset.x;
                uv.y = _offset.y;
                _rawImage.uvRect = uv;
            }
            else if (_renderer != null)
            {
                _renderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetVector(_stPropertyId, new Vector4(_tiling.x, _tiling.y, _offset.x, _offset.y));
                _renderer.SetPropertyBlock(_propertyBlock);
            }
        }
    }
}
