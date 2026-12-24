using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyUnityPackage.VisualEffect
{
    /// <summary>
    /// Click feedback for a uGUI button: the target grows while the pointer is held on it and
    /// eases back to its original scale on release or when the pointer leaves. No DOTween needed.
    /// Add it next to the Button (or any Selectable); a non-interactable Selectable does not react.
    /// </summary>
    public class UIButtonClickEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [Tooltip("Transform that is scaled. Leave empty to scale this object.")]
        [SerializeField] private Transform _target;

        [Tooltip("Scale multiplier applied while the button is pressed (1.1 = 10% bigger).")]
        [SerializeField] private float _pressedScale = 1.12f;

        [Tooltip("Seconds to reach the pressed scale.")]
        [SerializeField] private float _growDuration = 0.08f;

        [Tooltip("Seconds to come back to the original scale.")]
        [SerializeField] private float _releaseDuration = 0.15f;

        private Selectable _selectable;
        private RestScale _restScale;
        private bool _pressed;
        private float _factor = 1f;

        private Transform Target => _target ? _target : transform;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        private void OnEnable() => _restScale = RestScale.Share(Target);

        private void OnDisable()
        {
            _pressed = false;
            if (!AtRest)
            {
                // Restore the original scale so a hidden button never stays enlarged
                _factor = 1f;
                _restScale.Apply(1f);
            }
            _restScale.Release();
        }

        private bool AtRest => Mathf.Approximately(_factor, 1f);

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable && !_selectable.IsInteractable()) return;
            _pressed = true;
        }

        public void OnPointerUp(PointerEventData eventData) => _pressed = false;

        public void OnPointerExit(PointerEventData eventData) => _pressed = false;

        private void Update()
        {
            _restScale.Follow();
            float goal = _pressed ? _pressedScale : 1f;
            if (Mathf.Approximately(_factor, goal)) return;

            // Unscaled time keeps the effect alive while the game is paused (menus, pause)
            float duration = _pressed ? _growDuration : _releaseDuration;
            float step = duration > 0f ? Mathf.Abs(_pressedScale - 1f) * Time.unscaledDeltaTime / duration : float.MaxValue;
            _factor = Mathf.MoveTowards(_factor, goal, step);
            _restScale.Apply(_factor);
        }
    }
}
