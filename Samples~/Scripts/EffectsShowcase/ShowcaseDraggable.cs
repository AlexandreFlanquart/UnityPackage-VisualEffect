using MyUnityPackage.VisualEffect;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Sample drag handler mimicking the game's grimoire: the element is reparented to the canvas while held,
/// follows the pointer, and goes back to its slot unless a <see cref="ShowcaseDropSlot"/> took it. With a
/// <see cref="UIDragFeedback"/> next to it, it glides to its place instead of jumping there.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class ShowcaseDraggable : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("Canvas the element is moved under while dragged (drawn above everything).")]
    [SerializeField] private Canvas _dragCanvas;

    [Tooltip("Id compared with the drop slots' accepted id.")]
    [SerializeField] private string _itemId = "flower";

    [Tooltip("Slots told when this item is held, so the ones that accept it light up. Optional.")]
    [SerializeField] private ShowcaseDropSlot[] _slots = new ShowcaseDropSlot[0];

    private RectTransform _rect;
    private CanvasGroup _canvasGroup;
    private UIDragFeedback _feedback;
    private Transform _homeParent;
    private int _homeSiblingIndex;
    private Vector2 _homePosition;
    private Vector3 _homeScale;
    private Quaternion _homeRotation;
    private bool _placed;

    public string ItemId => _itemId;

    private void Awake()
    {
        _rect = (RectTransform)transform;
        _canvasGroup = GetComponent<CanvasGroup>();
        _feedback = GetComponent<UIDragFeedback>();
        _homeParent = _rect.parent;
        _homeSiblingIndex = _rect.GetSiblingIndex();
        _homePosition = _rect.anchoredPosition;
        _homeScale = _rect.localScale;
        _homeRotation = _rect.localRotation;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _placed = false;
        // Let the drop slot under the pointer receive the raycast.
        _canvasGroup.blocksRaycasts = false;
        _rect.SetParent(_dragCanvas.transform, true);
        _rect.SetAsLastSibling();
        foreach (ShowcaseDropSlot slot in _slots) slot.SetHeldItem(this);
    }

    public void OnDrag(PointerEventData eventData)
    {
        _rect.position = eventData.position;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        foreach (ShowcaseDropSlot slot in _slots) slot.SetHeldItem(null);
        // A placed item can no longer be caught.
        if (_placed) return;
        _canvasGroup.blocksRaycasts = true;
        Vector3 releasedAt = _rect.position;
        ReturnHome();
        if (_feedback != null) _ = _feedback.SettleFrom(releasedAt);
    }

    /// <summary>Called by the matching slot: puts the item at its center and completes once it has landed.</summary>
    public async Awaitable PlaceIn(Transform slot)
    {
        _placed = true;
        Vector3 releasedAt = _rect.position;
        _rect.SetParent(slot, true);
        _rect.localPosition = Vector3.zero;
        _rect.localScale = _homeScale;
        _rect.localRotation = _homeRotation;
        if (_feedback != null) await _feedback.SettleFrom(releasedAt);
    }

    /// <summary>Called by the slot once the item has landed: the slot now draws it, it disappears.</summary>
    public void Consume()
    {
        ReturnHome();
        gameObject.SetActive(false);
    }

    /// <summary>Puts the item back in its starting slot, visible.</summary>
    public void ResetItem()
    {
        // Awake has not run yet: the item has never left its place.
        if (_rect == null) return;
        _placed = false;
        _canvasGroup.blocksRaycasts = true;
        ReturnHome();
        gameObject.SetActive(true);
    }

    private void ReturnHome()
    {
        _rect.SetParent(_homeParent, false);
        _rect.SetSiblingIndex(_homeSiblingIndex);
        _rect.anchoredPosition = _homePosition;
        _rect.localScale = _homeScale;
        _rect.localRotation = _homeRotation;
    }
}
