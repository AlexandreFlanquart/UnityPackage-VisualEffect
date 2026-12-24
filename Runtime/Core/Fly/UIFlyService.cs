using System;
using System.Collections.Generic;
using System.Threading;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// "Collect and fly to HUD" effect: icons pop at a pickup position (world or UI) and are sucked into
    /// a HUD target (<see cref="UIFlyTarget"/> or any RectTransform). <c>Fly</c> completes once the last
    /// icon has arrived, so the game can apply the gain afterwards (or per icon through the callback).
    /// Place it on a full-screen RectTransform of a canvas drawn above the HUD; registered in the ServiceLocator.
    /// </summary>
    public class UIFlyService : MonoBehaviour
    {
        private const float FullTurnDegrees = 360f;
        private const float HalfChance = 0.5f;
        private const string TemplateName = "FlyIcon";

        [Tooltip("Full-screen RectTransform the icons are spawned under. Leave empty to use this object.")]
        [SerializeField] private RectTransform _layer;

        [Tooltip("Profile used when Fly is called without one.")]
        [SerializeField] private UIFlyProfileSO _defaultProfile;

        [Tooltip("Optional icon prefab (Image on the root) to customise material or shadow. Leave empty to use a plain Image.")]
        [SerializeField] private UnityEngine.UI.Image _iconPrefab;

        [Tooltip("Optional AudioSource used by profiles that set an arrival clip (rising pitch per icon).")]
        [SerializeField] private AudioSource _audioSource;

        [Tooltip("Idle icons kept in the pool between two effects (icons and ghosts).")]
        [SerializeField, Min(1)] private int _poolCapacity = 48;

        // State shared by every icon of one Fly call
        private sealed class FlyRun
        {
            public UIFlyProfileSO Profile;
            public Sprite Sprite;
            public RectTransform Target;
            // Last known place of the target in the layer: the icons still land there if it is destroyed meanwhile
            public Vector2 TargetPosition;
            public Camera TargetCamera;
            public Camera LayerCamera;
            public UIFlyTarget FlyTarget;
            public Action<int> OnIconArrived;
            public int IconCount;
            public int ArrivedCount;
        }

        private readonly Dictionary<string, UIFlyTarget> _targets = new Dictionary<string, UIFlyTarget>();
        private readonly MUP_ObjectPool<UnityEngine.UI.Image> _pool = new MUP_ObjectPool<UnityEngine.UI.Image>();
        private SFXManager _sfxManager;

        /// <summary>Profile used when Fly is called without one.</summary>
        public UIFlyProfileSO DefaultProfile => _defaultProfile;

        private void Awake()
        {
            EnsureInitialized();
            ServiceLocator.AddService<UIFlyService>(gameObject, replaceExisting: true);
            // Targets kept from a previous scene are already started: they do not look for a new service
            foreach (UIFlyTarget target in FindObjectsByType<UIFlyTarget>(FindObjectsSortMode.None))
            {
                if (target.isActiveAndEnabled)
                {
                    target.Register(this);
                }
            }

            MUPLogger.Info("UIFlyService initialized.", this);
        }

        // Also called by Fly: another script may use the service in its Awake, before this one
        private void EnsureInitialized()
        {
            if (_pool.IsInitialized)
            {
                return;
            }

            if (_layer == null)
            {
                _layer = (RectTransform)transform;
            }

            UnityEngine.UI.Image prefab = _iconPrefab ? _iconPrefab : CreateTemplate();
            _pool.Initialize(_poolCapacity, _poolCapacity, 0, _layer, prefab);
        }

        private void OnDestroy()
        {
            ServiceLocator.RemoveService<UIFlyService>(this);
            _targets.Clear();
        }

        private UnityEngine.UI.Image CreateTemplate()
        {
            var go = new GameObject(TemplateName, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(_layer, false);
            go.SetActive(false);
            var image = go.GetComponent<UnityEngine.UI.Image>();
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        internal void RegisterTarget(UIFlyTarget target)
        {
            if (string.IsNullOrEmpty(target.Id))
            {
                MUPLogger.Warning($"UIFlyTarget on '{target.name}' has no id and cannot be reached by id.", target);
                return;
            }

            if (_targets.TryGetValue(target.Id, out UIFlyTarget existing) && existing && existing != target)
            {
                MUPLogger.Warning($"UIFlyService: target id '{target.Id}' is already used by '{existing.name}', replaced by '{target.name}'.", target);
            }

            _targets[target.Id] = target;
        }

        internal void UnregisterTarget(UIFlyTarget target)
        {
            if (!string.IsNullOrEmpty(target.Id) && _targets.TryGetValue(target.Id, out UIFlyTarget existing) && existing == target)
            {
                _targets.Remove(target.Id);
            }
        }

        /// <summary>Finds an enabled <see cref="UIFlyTarget"/> by id.</summary>
        public bool TryGetTarget(string targetId, out UIFlyTarget target)
        {
            target = null;
            return !string.IsNullOrEmpty(targetId) && _targets.TryGetValue(targetId, out target) && target && target.isActiveAndEnabled;
        }

        /// <summary>
        /// Flies icons from a world position (map object) to the target registered under <paramref name="targetId"/>.
        /// </summary>
        /// <param name="worldCamera">Camera rendering the world position; null uses Camera.main.</param>
        public async Awaitable Fly(Sprite icon, Vector3 worldPosition, Camera worldCamera, string targetId, int count,
                                   UIFlyProfileSO profile = null, Action<int> onIconArrived = null,
                                   CancellationToken cancellationToken = default)
        {
            Camera camera = worldCamera ? worldCamera : Camera.main;
            if (camera == null)
            {
                MUPLogger.Warning("UIFlyService: no camera to project the world position, gain applied without effect.", this);
                ArriveImmediately(profile, count, onIconArrived);
                return;
            }

            await FlyToId(icon, camera.WorldToScreenPoint(worldPosition), targetId, count, profile, onIconArrived, cancellationToken);
        }

        /// <summary>
        /// Flies icons from a UI element (reward panel, button...) to the target registered under <paramref name="targetId"/>.
        /// </summary>
        public async Awaitable Fly(Sprite icon, RectTransform origin, string targetId, int count,
                                   UIFlyProfileSO profile = null, Action<int> onIconArrived = null,
                                   CancellationToken cancellationToken = default)
        {
            if (origin == null)
            {
                MUPLogger.Warning("UIFlyService: origin is missing, gain applied without effect.", this);
                ArriveImmediately(profile, count, onIconArrived);
                return;
            }

            await FlyToId(icon, ScreenPointOf(origin), targetId, count, profile, onIconArrived, cancellationToken);
        }

        /// <summary>
        /// Flies icons from a screen point to any RectTransform. Completes when the last icon has arrived.
        /// <paramref name="onIconArrived"/> receives the arrival order (0 to icon count - 1, see
        /// <see cref="UIFlyProfileSO.ClampCount"/>). A cancellation releases every icon and throws
        /// <see cref="OperationCanceledException"/>; callbacks of icons still flying are not invoked. Destroying the
        /// service (scene change) is a cancellation too: apply the gain in a <c>finally</c>, or before the flight.
        /// If the target is destroyed, the icons land where it was.
        /// </summary>
        public async Awaitable Fly(Sprite icon, Vector2 originScreenPoint, RectTransform target, int count,
                                   UIFlyProfileSO profile = null, Action<int> onIconArrived = null,
                                   CancellationToken cancellationToken = default)
        {
            if (profile == null)
            {
                profile = _defaultProfile;
            }

            if (profile == null || target == null || count <= 0)
            {
                MUPLogger.Warning("UIFlyService: missing profile or target, gain applied without effect.", this);
                ArriveImmediately(profile, count, onIconArrived);
                return;
            }

            EnsureInitialized();
            string targetName = target.name;
            var run = new FlyRun
            {
                Profile = profile,
                Sprite = icon,
                Target = target,
                TargetCamera = CanvasCamera(target),
                LayerCamera = CanvasCamera(_layer),
                FlyTarget = target.GetComponent<UIFlyTarget>(),
                OnIconArrived = onIconArrived,
                IconCount = profile.ClampCount(count)
            };

            // The target may be destroyed before the icons leave the burst
            TargetInLayer(run);
            MUPLogger.Info($"UIFlyService: flying {run.IconCount} icon(s) to '{targetName}' with '{profile.name}'.", this, editorOnly: true);

            // Destroying the service (scene change) stops the icons it owns
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            Vector2 origin = ScreenToLayer(originScreenPoint, run.LayerCamera);
            var icons = new List<Awaitable>(run.IconCount);
            for (int i = 0; i < run.IconCount; i++)
            {
                icons.Add(FlyIcon(run, i, origin, linked.Token));
            }

            await AwaitableUtility.WhenAll(icons);
            MUPLogger.Info($"UIFlyService: {run.ArrivedCount} icon(s) arrived on '{targetName}'.", this, editorOnly: true);
        }

        /// <summary>Screen position of the center of a RectTransform, whatever its canvas render mode.</summary>
        public static Vector2 ScreenPointOf(RectTransform rect)
        {
            return RectTransformUtility.WorldToScreenPoint(CanvasCamera(rect), rect.TransformPoint(rect.rect.center));
        }

        private async Awaitable FlyToId(Sprite icon, Vector2 originScreenPoint, string targetId, int count,
                                        UIFlyProfileSO profile, Action<int> onIconArrived, CancellationToken cancellationToken)
        {
            if (!TryGetTarget(targetId, out UIFlyTarget target))
            {
                MUPLogger.Warning($"UIFlyService: no target registered as '{targetId}', gain applied without effect.", this);
                ArriveImmediately(profile, count, onIconArrived);
                return;
            }

            await Fly(icon, originScreenPoint, target.RectTransform, count, profile, onIconArrived, cancellationToken);
        }

        // Keeps the "gain after arrival" contract when the effect cannot play
        private void ArriveImmediately(UIFlyProfileSO profile, int count, Action<int> onIconArrived)
        {
            if (onIconArrived == null || count <= 0)
            {
                return;
            }

            if (profile == null)
            {
                profile = _defaultProfile;
            }

            int iconCount = profile ? profile.ClampCount(count) : count;
            for (int i = 0; i < iconCount; i++)
            {
                onIconArrived(i);
            }
        }

        private async Awaitable FlyIcon(FlyRun run, int index, Vector2 origin, CancellationToken cancellationToken)
        {
            UIFlyProfileSO profile = run.Profile;
            UnityEngine.UI.Image icon = Spawn(run.Sprite, profile.IconSize);
            RectTransform iconRect = icon.rectTransform;
            UnityEngine.UI.Image[] ghosts = profile.GhostCount > 0 ? new UnityEngine.UI.Image[profile.GhostCount] : Array.Empty<UnityEngine.UI.Image>();

            float spin = profile.SpinSpeed * (profile.SpinRandomDirection && UnityEngine.Random.value < HalfChance ? -1f : 1f);
            float side = profile.ArcRandomSide && UnityEngine.Random.value < HalfChance ? -1f : 1f;
            float phase = UnityEngine.Random.value * FullTurnDegrees * Mathf.Deg2Rad;
            float elapsed = 0f;
            bool arrived = false;

            try
            {
                // Burst: icons fan out from the origin while popping in
                float fan = run.IconCount > 1
                    ? Mathf.Lerp(-profile.BurstSpread * 0.5f, profile.BurstSpread * 0.5f, (index + 0.5f) / run.IconCount)
                    : 0f;
                float angle = (profile.BurstDirection + fan) * Mathf.Deg2Rad;
                float radius = profile.BurstRadius * (1f - UnityEngine.Random.value * profile.BurstRadiusJitter);
                Vector2 burstEnd = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                float burstDuration = profile.BurstDuration;
                await UITween.Run(burstDuration, t =>
                {
                    iconRect.localPosition = Vector2.LerpUnclamped(origin, burstEnd, UITween.Evaluate(profile.BurstEase, t));
                    iconRect.localScale = Vector3.one * (profile.PeakScale * UITween.Evaluate(profile.PopEase, t));
                    iconRect.localRotation = Quaternion.Euler(0f, 0f, spin * (elapsed + t * burstDuration));
                }, EaseType.Linear, profile.UnscaledTime, cancellationToken);
                elapsed += burstDuration;

                // Hang, staggered so the icons leave one after the other
                float wait = profile.HangTime + index * profile.Stagger;
                await UITween.Run(wait, t => iconRect.localRotation = Quaternion.Euler(0f, 0f, spin * (elapsed + t * wait)),
                                  EaseType.Linear, profile.UnscaledTime, cancellationToken);
                elapsed += wait;

                for (int g = 0; g < ghosts.Length; g++)
                {
                    ghosts[g] = Spawn(run.Sprite, profile.IconSize);
                    ghosts[g].color = Color.clear;
                }
                iconRect.SetAsLastSibling();

                // Travel: the path keeps running until the last ghost lands, the icon itself arrives first
                float pathDuration = profile.PathDuration;
                float totalDuration = pathDuration + ghosts.Length * profile.GhostSpacing;
                float ghostLag = profile.GhostSpacing / pathDuration;
                float scaleToPath = totalDuration / pathDuration;
                await UITween.Run(totalDuration, raw =>
                {
                    Vector2 end = TargetInLayer(run);
                    float t = Mathf.Min(raw * scaleToPath, 1f);

                    if (!arrived)
                    {
                        iconRect.localPosition = profile.EvaluatePath(burstEnd, end, t, side, phase);
                        iconRect.localScale = Vector3.one * profile.EvaluatePathScale(t);
                        iconRect.localRotation = Quaternion.Euler(0f, 0f, spin * (elapsed + raw * totalDuration));
                        if (t >= 1f)
                        {
                            arrived = true;
                            icon.enabled = false;
                            Arrive(run);
                        }
                    }

                    for (int g = 0; g < ghosts.Length; g++)
                    {
                        UpdateGhost(ghosts[g], profile, burstEnd, end, raw * scaleToPath - (g + 1) * ghostLag,
                                    g, ghosts.Length, side, phase);
                    }
                }, EaseType.Linear, profile.UnscaledTime, cancellationToken);
            }
            finally
            {
                Release(icon);
                for (int g = 0; g < ghosts.Length; g++)
                {
                    Release(ghosts[g]);
                }
            }
        }

        private static void UpdateGhost(UnityEngine.UI.Image ghost, UIFlyProfileSO profile, Vector2 start, Vector2 end,
                                        float ghostT, int ghostIndex, int ghostCount, float side, float phase)
        {
            // A ghost is visible only while it is on the path (it follows the icon with a time lag)
            if (ghostT <= 0f || ghostT >= 1f)
            {
                ghost.color = Color.clear;
                return;
            }

            float rank = (ghostIndex + 1f) / ghostCount;
            RectTransform rect = ghost.rectTransform;
            rect.localPosition = profile.EvaluatePath(start, end, ghostT, side, phase);
            rect.localScale = Vector3.one * (profile.EvaluatePathScale(ghostT) * Mathf.Lerp(1f, profile.GhostTailScale, rank));
            ghost.color = new Color(1f, 1f, 1f, profile.GhostAlpha * (1f - (float)ghostIndex / ghostCount));
        }

        private void Arrive(FlyRun run)
        {
            UIFlyProfileSO profile = run.Profile;
            int arrivalIndex = run.ArrivedCount++;

            if (run.FlyTarget)
            {
                run.FlyTarget.Punch(profile.PunchScale, profile.PunchDuration, profile.UnscaledTime);
            }

            PlayArrivalSound(profile, arrivalIndex);
            run.OnIconArrived?.Invoke(arrivalIndex);
        }

        private void PlayArrivalSound(UIFlyProfileSO profile, int arrivalIndex)
        {
            if (profile.ArrivalClip && _audioSource)
            {
                _audioSource.pitch = profile.ArrivalPitch(arrivalIndex);
                _audioSource.PlayOneShot(profile.ArrivalClip, profile.ArrivalClipVolume);
                return;
            }

            if (profile.ArrivalSound == null)
            {
                return;
            }

            if (_sfxManager == null)
            {
                _sfxManager = ServiceLocator.GetService<SFXManager>();
            }

            if (_sfxManager)
            {
                _sfxManager.PlayUI(profile.ArrivalSound);
            }
        }

        private UnityEngine.UI.Image Spawn(Sprite sprite, Vector2 size)
        {
            UnityEngine.UI.Image image = _pool.Get();
            image.sprite = sprite;
            image.color = Color.white;
            image.enabled = true;
            image.raycastTarget = false;

            RectTransform rect = image.rectTransform;
            rect.sizeDelta = size;
            rect.localScale = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            rect.SetAsLastSibling();
            return image;
        }

        private void Release(UnityEngine.UI.Image image)
        {
            // The pool may outlive its instances when the scene unloads mid-flight
            if (image)
            {
                _pool.Release(image);
            }
        }

        private Vector2 TargetInLayer(FlyRun run)
        {
            if (run.Target)
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(run.TargetCamera, run.Target.TransformPoint(run.Target.rect.center));
                run.TargetPosition = ScreenToLayer(screen, run.LayerCamera);
            }

            return run.TargetPosition;
        }

        private Vector2 ScreenToLayer(Vector2 screenPoint, Camera layerCamera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, screenPoint, layerCamera, out Vector2 local);
            return local;
        }

        // Overlay canvases convert with a null camera; Camera and World Space canvases use their render camera
        internal static Camera CanvasCamera(Component element)
        {
            Canvas canvas = element.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return null;
            }

            Canvas root = canvas.rootCanvas;
            if (root.renderMode == RenderMode.WorldSpace && root.worldCamera == null)
            {
                return Camera.main;
            }

            return root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        }
    }
}
