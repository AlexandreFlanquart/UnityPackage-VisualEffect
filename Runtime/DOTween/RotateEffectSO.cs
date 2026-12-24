using DG.Tweening;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Rotates the target transform: to an absolute rotation, by a relative offset, or with a punch.
    /// </summary>
    [CreateAssetMenu(fileName = "RotateEffect", menuName = "MyUnityPackage/Visual Effects/Rotate")]
    public class RotateEffectSO : TweenEffectSO
    {
        private enum Mode
        {
            To,     // rotate to an absolute euler rotation
            By,     // rotate by a relative euler offset
            Punch   // punch around the current rotation
        }

        [Header("Rotation")]
        [SerializeField] private Mode _mode = Mode.By;
        [Tooltip("Target rotation (To), offset (By) or punch strength (Punch), in euler degrees.")]
        [SerializeField] private Vector3 _rotation = new Vector3(0f, 0f, 180f);
        [SerializeField] private bool _useLocalRotation = true;
        [Tooltip("How DOTween interprets the end value (Fast, FastBeyond360, ...). Ignored for Punch.")]
        [SerializeField] private RotateMode _rotateMode = RotateMode.FastBeyond360;

        [Header("Punch Settings")]
        [SerializeField] private int _vibrato = 8;
        [Range(0f, 1f)]
        [SerializeField] private float _elasticity = 1f;

        protected override bool ReturnsToRest => _mode == Mode.Punch;

        protected override Tween CreateTween(GameObject target)
        {
            Transform transform = target.transform;

            if (_mode == Mode.Punch)
            {
                return transform.DOPunchRotation(_rotation, Duration, _vibrato, _elasticity);
            }

            Tween tween = _useLocalRotation
                ? transform.DOLocalRotate(_rotation, Duration, _rotateMode)
                : transform.DORotate(_rotation, Duration, _rotateMode);

            if (_mode == Mode.By)
            {
                tween.SetRelative(true);
            }
            return tween;
        }
    }
}
