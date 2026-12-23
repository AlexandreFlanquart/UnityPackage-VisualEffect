using MyUnityPackage.Toolkit;
using MyUnityPackage.VisualEffect;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Sample drop slot: accepts a <see cref="ShowcaseDraggable"/> with the matching id, swaps to the filled
/// sprite and plays its impact. A wrong item is refused, so it goes back.
/// </summary>
public class ShowcaseDropSlot : MonoBehaviour, IDropHandler
{
    [Tooltip("Item id this slot accepts.")]
    [SerializeField] private string _acceptedId = "flower";

    [Tooltip("Image swapped when the item is placed.")]
    [SerializeField] private Image _image;

    [Tooltip("Sprite of the empty slot.")]
    [SerializeField] private Sprite _emptySprite;

    [Tooltip("Sprite once the item is placed.")]
    [SerializeField] private Sprite _filledSprite;

    [Tooltip("Impact played when the item lands. Optional.")]
    [SerializeField] private UIPunchEffect _punch;

    [Tooltip("Lights up, pops or shakes with the item held. Optional.")]
    [SerializeField] private UIDropFeedback _feedback;

    public bool IsFilled { get; private set; }

    /// <summary>Tells the slot which item is being held; null once it is released.</summary>
    public void SetHeldItem(ShowcaseDraggable item)
    {
        // Once taken, the slot stays lit until the item lands: Accept then turns the light off.
        if (_feedback == null || IsFilled) return;
        _feedback.SetCandidate(item != null && item.ItemId == _acceptedId);
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (IsFilled || eventData.pointerDrag == null) return;
        var item = eventData.pointerDrag.GetComponent<ShowcaseDraggable>();
        if (item == null) return;
        if (item.ItemId != _acceptedId)
        {
            MUPLogger.Info($"ShowcaseDropSlot {name}: wrong item, goes back.", this);
            if (_feedback != null) _feedback.Reject();
            return;
        }

        IsFilled = true;
        _ = Place(item);
    }

    private async Awaitable Place(ShowcaseDraggable item)
    {
        await item.PlaceIn(transform);
        // Emptied while the item was landing.
        if (!IsFilled) return;

        item.Consume();
        _image.sprite = _filledSprite;
        if (_punch != null) _punch.Play();
        if (_feedback != null) _feedback.Accept();
        MUPLogger.Info($"ShowcaseDropSlot {name}: item placed.", this);
    }

    /// <summary>Empties the slot.</summary>
    public void ResetSlot()
    {
        IsFilled = false;
        _image.sprite = _emptySprite;
        if (_feedback != null) _feedback.SetCandidate(false);
    }
}
