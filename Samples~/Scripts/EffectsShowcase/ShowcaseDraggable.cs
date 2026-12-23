using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Sample drag handler mimicking the game's grimoire: the element is reparented to the canvas while held,
/// follows the pointer, and snaps back to its slot unless a <see cref="ShowcaseDropSlot"/> consumed it.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class ShowcaseDraggable : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("Canvas the element is moved under while dragged (drawn above everything).")]
    [SerializeField] private Canvas _dragCanvas;

    [Tooltip("Id compared with the drop slots' accepted id.")]
    [SerializeField] private string _itemId = "flower";

    private RectTransform _rect;
    private CanvasGroup _canvasGroup;
    private Transform _homeParent;
    private int _homeSiblingIndex;
    private Vector2 _homePosition;
    private Vector3 _homeScale;
    private Quaternion _homeRotation;
    private bool _consumed;

    public string ItemId => _itemId;

    private void Awake()
    {
        _rect = (RectTransform)transform;
        _canvasGroup = GetComponent<CanvasGroup>();
        _homeParent = _rect.parent;
        _homeSiblingIndex = _rect.GetSiblingIndex();
        _homePosition = _rect.anchoredPosition;
        _homeScale = _rect.localScale;
        _homeRotation = _rect.localRotation;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _consumed = false;
        // Let the drop slot under the pointer receive the raycast.
        _canvasGroup.blocksRaycasts = false;
        _rect.SetParent(_dragCanvas.transform, true);
        _rect.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData eventData)
    {
        _rect.position = eventData.position;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        _canvasGroup.blocksRaycasts = true;
        if (!_consumed) ReturnHome();
    }

    /// <summary>Called by the matching slot: the item is placed, it disappears.</summary>
    public void Consume()
    {
        _consumed = true;
        ReturnHome();
        gameObject.SetActive(false);
    }

    /// <summary>Puts the item back in its starting slot, visible.</summary>
    public void ResetItem()
    {
        _consumed = false;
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
