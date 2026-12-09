using DG.Tweening;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Moves the target in local, world or anchored (RectTransform) space.
    /// </summary>
    [CreateAssetMenu(fileName = "MoveEffect", menuName = "MyUnityPackage/Visual Effects/Move")]
    public class MoveEffectSO : TweenEffectSO
    {
        private enum MoveSpace
        {
            Local,
            World,
            Anchored // RectTransform.anchoredPosition (UI slide in/out)
        }

        [Header("Move")]
        [SerializeField] private MoveSpace _space = MoveSpace.Local;
        [Tooltip("Destination (absolute) or offset when Relative is enabled. Z is ignored in Anchored space.")]
        [SerializeField] private Vector3 _destination = Vector3.zero;
        [Tooltip("Treat Destination as an offset from the current position.")]
        [SerializeField] private bool _relative = true;

        protected override Tween CreateTween(GameObject target)
        {
            Tween tween;
            switch (_space)
            {
                case MoveSpace.World:
                    tween = target.transform.DOMove(_destination, Duration);
                    break;
                case MoveSpace.Anchored:
                    if (target.transform is not RectTransform rectTransform)
                    {
                        return null; // anchored move requires a RectTransform
                    }
                    tween = DOTween.To(
                        () => rectTransform.anchoredPosition,
                        position => rectTransform.anchoredPosition = position,
                        (Vector2)_destination,
                        Duration);
                    break;
                case MoveSpace.Local:
                default:
                    tween = target.transform.DOLocalMove(_destination, Duration);
                    break;
            }

            if (_relative)
            {
                tween.SetRelative(true);
            }
            return tween;
        }
    }
}
