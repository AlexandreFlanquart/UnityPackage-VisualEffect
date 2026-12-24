using DG.Tweening;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Shakes the target position, rotation or scale (impacts, hits, screen shake on a camera rig).
    /// </summary>
    [CreateAssetMenu(fileName = "ShakeEffect", menuName = "MyUnityPackage/Visual Effects/Shake")]
    public class ShakeEffectSO : TweenEffectSO
    {
        private enum ShakeTarget
        {
            Position,
            Rotation,
            Scale
        }

        [Header("Shake")]
        [SerializeField] private ShakeTarget _shakeTarget = ShakeTarget.Position;
        [SerializeField] private Vector3 _strength = new Vector3(0.5f, 0.5f, 0.5f);
        [SerializeField] private int _vibrato = 10;
        [Range(0f, 180f)]
        [SerializeField] private float _randomness = 90f;
        [Tooltip("Progressively reduce the shake strength towards the end.")]
        [SerializeField] private bool _fadeOut = true;

        protected override bool ReturnsToRest => true;

        // A position shake and a rotation shake play together.
        private protected override object Channel => _shakeTarget;

        protected override Tween CreateTween(GameObject target)
        {
            Transform transform = target.transform;
            switch (_shakeTarget)
            {
                case ShakeTarget.Rotation:
                    return transform.DOShakeRotation(Duration, _strength, _vibrato, _randomness, _fadeOut);
                case ShakeTarget.Scale:
                    return transform.DOShakeScale(Duration, _strength, _vibrato, _randomness, _fadeOut);
                case ShakeTarget.Position:
                default:
                    return transform.DOShakePosition(Duration, _strength, _vibrato, _randomness, false, _fadeOut);
            }
        }
    }
}
