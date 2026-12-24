using DG.Tweening;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Scales the target transform: to a value, from a value (pop-in), or with a punch.
    /// </summary>
    [CreateAssetMenu(fileName = "ScaleEffect", menuName = "MyUnityPackage/Visual Effects/Scale")]
    public class ScaleEffectSO : TweenEffectSO
    {
        private enum Mode
        {
            To,     // animate from the current scale to Target Scale
            From,   // snap to Target Scale then animate back to the current scale
            Punch   // punch around the current scale
        }

        [Header("Scale")]
        [SerializeField] private Mode _mode = Mode.To;
        [SerializeField] private Vector3 _targetScale = Vector3.one;

        [Header("Punch Settings")]
        [SerializeField] private Vector3 _punch = new Vector3(0.2f, 0.2f, 0.2f);
        [SerializeField] private int _vibrato = 8;
        [Range(0f, 1f)]
        [SerializeField] private float _elasticity = 1f;

        protected override bool ReturnsToRest => _mode != Mode.To;

        protected override Tween CreateTween(GameObject target)
        {
            Transform transform = target.transform;
            switch (_mode)
            {
                case Mode.From:
                    return transform.DOScale(_targetScale, Duration).From();
                case Mode.Punch:
                    return transform.DOPunchScale(_punch, Duration, _vibrato, _elasticity);
                case Mode.To:
                default:
                    return transform.DOScale(_targetScale, Duration);
            }
        }
    }
}
