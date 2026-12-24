using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>Where the particles of a <see cref="UIParticleBurst"/> are emitted from.</summary>
    public enum UIParticleShape
    {
        /// <summary>From the origin given to Play, in the profile's direction and spread.</summary>
        Point,
        /// <summary>Along the top edge of the layer, falling (rain). The origin is ignored.</summary>
        TopEdge,
        /// <summary>On a ring around the origin, moving outwards (radial burst).</summary>
        Circle,
        /// <summary>From both bottom corners of the layer, the right one mirrored (cannons). The origin is ignored.</summary>
        BottomCorners,
        /// <summary>From the edges of the origin's rect, moving away from it (sparks leaving a card).</summary>
        RectEdge,
        /// <summary>Anywhere inside the origin's rect, in the profile's direction (idle sparkles, rising arrows).</summary>
        RectArea
    }

    /// <summary>
    /// Look and motion of a UI particle effect (confetti, star burst, sparkles, firework).
    /// Units are canvas pixels of the effect layer and seconds.
    /// </summary>
    [CreateAssetMenu(fileName = "UIParticleBurstProfile", menuName = "MyUnityPackage/VisualEffect/UI Particle Burst Profile")]
    public class UIParticleBurstProfileSO : ScriptableObject
    {
        [Header("Emission")]
        [Tooltip("Where particles start: point, top edge (rain), ring around the origin, both bottom corners (cannons), edges of the origin's rect, or anywhere inside it.")]
        [SerializeField] private UIParticleShape _shape = UIParticleShape.Point;
        [Tooltip("Number of particles emitted by one Play, or by one cycle when looping.")]
        [SerializeField, Min(1)] private int _count = 60;
        [Tooltip("Seconds over which the particles are emitted. 0 = all at once (1 second when looping).")]
        [SerializeField, Min(0f)] private float _emissionDuration;
        [Tooltip("Keeps emitting until StopLoops is called or the layer is disabled.")]
        [SerializeField] private bool _loop;
        [Tooltip("Ring radius in pixels (Circle shape).")]
        [SerializeField, Min(0f)] private float _circleRadius = 20f;
        [Tooltip("Emission direction in degrees (0 = right, 90 = up, -90 = down). Point, TopEdge (-90 for rain), RectArea and BottomCorners shapes; the right corner is mirrored.")]
        [SerializeField] private float _direction = 90f;
        [Tooltip("Total angle in degrees around the direction in which particles are spread.")]
        [SerializeField, Range(0f, 360f)] private float _spread = 70f;
        [Tooltip("Initial speed range, pixels per second.")]
        [SerializeField] private Vector2 _speed = new Vector2(600f, 1100f);

        [Header("Launch (firework)")]
        [Tooltip("Height in pixels a rocket rises before the burst. 0 = no rocket, the burst starts at the origin.")]
        [SerializeField, Min(0f)] private float _launchHeight;
        [Tooltip("Seconds the rocket takes to rise.")]
        [SerializeField, Min(0.01f)] private float _launchDuration = 0.6f;

        [Header("Motion")]
        [Tooltip("Vertical acceleration in pixels/s² (negative = falls).")]
        [SerializeField] private float _gravity = -1400f;
        [Tooltip("Air drag: higher slows particles down faster.")]
        [SerializeField, Min(0f)] private float _drag = 1.5f;
        [Tooltip("Side sway in pixels of a falling paper (0 = none).")]
        [SerializeField, Min(0f)] private float _flutterAmplitude = 30f;
        [Tooltip("Sways per second.")]
        [SerializeField, Min(0f)] private float _flutterFrequency = 1.5f;
        [Tooltip("Paper flip speed in degrees per second (squashes the particle vertically). 0 = flat.")]
        [SerializeField, Min(0f)] private float _flipSpeed = 540f;
        [Tooltip("Spin range in degrees per second, random sign.")]
        [SerializeField] private Vector2 _spin = new Vector2(90f, 360f);
        [Tooltip("Keeps the top of the sprite turned towards the movement (sparks, arrows). Replaces the spin.")]
        [SerializeField] private bool _faceMovement;

        [Header("Look")]
        [Tooltip("Sprites picked at random. Empty = plain rectangles (confetti).")]
        [SerializeField] private Sprite[] _sprites = new Sprite[0];
        [Tooltip("Colors picked at random. Empty = white.")]
        [SerializeField] private Color[] _colors =
        {
            new Color(1f, 0.36f, 0.42f), new Color(1f, 0.8f, 0.25f), new Color(0.35f, 0.8f, 0.45f),
            new Color(0.3f, 0.65f, 1f), new Color(0.75f, 0.45f, 1f)
        };
        [Tooltip("Smallest particle size in pixels.")]
        [SerializeField] private Vector2 _sizeMin = new Vector2(10f, 16f);
        [Tooltip("Largest particle size in pixels.")]
        [SerializeField] private Vector2 _sizeMax = new Vector2(16f, 26f);
        [Tooltip("Lifetime range in seconds.")]
        [SerializeField] private Vector2 _lifetime = new Vector2(1.6f, 2.4f);
        [Tooltip("Material of the particles. Empty = default UI. M_UIGlow = particles made of light, for dark screens.")]
        [SerializeField] private Material _material;
        [Tooltip("First fraction of the lifetime during which the particle fades and grows in. 0 = appears at once.")]
        [SerializeField, Range(0f, 1f)] private float _fadeInFraction;
        [Tooltip("Last fraction of the lifetime during which the particle fades out.")]
        [SerializeField, Range(0f, 1f)] private float _fadeOutFraction = 0.3f;
        [Tooltip("Shrinks the particle to nothing over its lifetime (stars, sparkles).")]
        [SerializeField] private bool _shrink;

        [Header("Sound")]
        [Tooltip("Played through the UI group when the burst starts. Optional.")]
        [SerializeField] private SoundSO _sound;

        public UIParticleShape Shape => _shape;
        public int Count => _count;
        public float EmissionDuration => _emissionDuration;
        public float CircleRadius => _circleRadius;
        public float Direction => _direction;
        public float Spread => _spread;
        public Vector2 Speed => _speed;
        public float LaunchHeight => _launchHeight;
        public float LaunchDuration => _launchDuration;
        public float Gravity => _gravity;
        public float Drag => _drag;
        public float FlutterAmplitude => _flutterAmplitude;
        public float FlutterFrequency => _flutterFrequency;
        public float FlipSpeed => _flipSpeed;
        public Vector2 Spin => _spin;
        public Vector2 Lifetime => _lifetime;
        public bool Loop => _loop;
        public bool FaceMovement => _faceMovement;
        public Material Material => _material;
        public float FadeInFraction => _fadeInFraction;
        public float FadeOutFraction => _fadeOutFraction;
        public bool Shrink => _shrink;
        public SoundSO Sound => _sound;

        /// <summary>Random sprite from the list, or null (plain rectangle).</summary>
        public Sprite PickSprite() => _sprites != null && _sprites.Length > 0 ? _sprites[Random.Range(0, _sprites.Length)] : null;

        /// <summary>Random color from the list, or white.</summary>
        public Color PickColor() => _colors != null && _colors.Length > 0 ? _colors[Random.Range(0, _colors.Length)] : Color.white;

        /// <summary>Random size between the min and max sizes.</summary>
        public Vector2 PickSize() => Vector2.Lerp(_sizeMin, _sizeMax, Random.value);
    }
}
