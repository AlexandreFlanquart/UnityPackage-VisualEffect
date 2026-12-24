using System;
using System.Threading;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Fades a CanvasGroup, a UI Graphic or a SpriteRenderer to a target alpha.
    /// A CanvasGroup is added automatically on UI containers that have none.
    /// </summary>
    [CreateAssetMenu(fileName = "FadeEffect", menuName = "MyUnityPackage/Visual Effects/Fade")]
    public class FadeEffectSO : TweenEffectSO
    {
        // Alpha above which a faded-in CanvasGroup is considered interactable again.
        private const float InteractableAlphaThreshold = 0.99f;

        [Header("Fade")]
        [Range(0f, 1f)]
        [SerializeField] private float _targetAlpha = 1f;
        [Tooltip("Snap to a start alpha before playing (e.g. start invisible for a fade in).")]
        [SerializeField] private bool _overrideStartAlpha;
        [Range(0f, 1f)]
        [SerializeField] private float _startAlpha;
        [Tooltip("Disable CanvasGroup interaction while fading, restore it when faded back in.")]
        [SerializeField] private bool _controlInteractable = true;

        private protected override async Awaitable PlayTween(GameObject target, CancellationToken cancellationToken)
        {
            CanvasGroup canvasGroup = GetOrCreateCanvasGroup(target);
            if (canvasGroup == null || !_controlInteractable)
            {
                await base.PlayTween(target, cancellationToken);
                return;
            }

            bool wasInteractable = canvasGroup.interactable;
            bool wasBlockingRaycasts = canvasGroup.blocksRaycasts;
            SetInteractable(canvasGroup, false);
            try
            {
                await base.PlayTween(target, cancellationToken);
                if (canvasGroup != null)
                {
                    // The alpha reached, not the target one: a yoyo ends where it started.
                    SetInteractable(canvasGroup, canvasGroup.alpha >= InteractableAlphaThreshold);
                }
            }
            catch (OperationCanceledException)
            {
                if (canvasGroup != null)
                {
                    canvasGroup.interactable = wasInteractable;
                    canvasGroup.blocksRaycasts = wasBlockingRaycasts;
                }
                throw;
            }
        }

        protected override Tween CreateTween(GameObject target)
        {
            // CanvasGroup first (whole panels), then single Graphic, then SpriteRenderer.
            if (target.TryGetComponent(out CanvasGroup canvasGroup))
            {
                if (_overrideStartAlpha)
                {
                    canvasGroup.alpha = _startAlpha;
                }
                return DOTween.To(() => canvasGroup.alpha, alpha => canvasGroup.alpha = alpha, _targetAlpha, Duration);
            }

            if (target.TryGetComponent(out Graphic graphic))
            {
                if (_overrideStartAlpha)
                {
                    SetGraphicAlpha(graphic, _startAlpha);
                }
                return DOTween.To(() => graphic.color.a, alpha => SetGraphicAlpha(graphic, alpha), _targetAlpha, Duration);
            }

            if (target.TryGetComponent(out SpriteRenderer sprite))
            {
                if (_overrideStartAlpha)
                {
                    SetSpriteAlpha(sprite, _startAlpha);
                }
                return DOTween.To(() => sprite.color.a, alpha => SetSpriteAlpha(sprite, alpha), _targetAlpha, Duration);
            }

            return null;
        }

        // Adds a CanvasGroup on UI containers without their own fadeable component,
        // so a whole panel can be faded at once (legacy CustomFadeTransitionSO behavior).
        private static CanvasGroup GetOrCreateCanvasGroup(GameObject target)
        {
            if (target.TryGetComponent(out CanvasGroup canvasGroup))
            {
                return canvasGroup;
            }

            bool isUiContainer = target.transform is RectTransform
                                 && !target.TryGetComponent<Graphic>(out _)
                                 && !target.TryGetComponent<SpriteRenderer>(out _);
            return isUiContainer ? target.AddComponent<CanvasGroup>() : null;
        }

        private static void SetInteractable(CanvasGroup canvasGroup, bool isInteractable)
        {
            canvasGroup.interactable = isInteractable;
            canvasGroup.blocksRaycasts = isInteractable;
        }

        private static void SetGraphicAlpha(Graphic graphic, float alpha)
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }

        private static void SetSpriteAlpha(SpriteRenderer sprite, float alpha)
        {
            Color color = sprite.color;
            color.a = alpha;
            sprite.color = color;
        }
    }
}
