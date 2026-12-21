using MyUnityPackage.Toolkit;
using MyUnityPackage.VisualEffect;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Sample drop slot: accepts a <see cref="ShowcaseDraggable"/> with the matching id, swaps to the filled
/// sprite and plays its impact. A wrong item is ignored, so it snaps back.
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

    [Tooltip("Impact played when the item lands.")]
    [SerializeField] private UIPunchEffect _punch;

    public bool IsFilled { get; private set; }

    public void OnDrop(PointerEventData eventData)
    {
        if (IsFilled || eventData.pointerDrag == null) return;
        var item = eventData.pointerDrag.GetComponent<ShowcaseDraggable>();
        if (item == null) return;
        if (item.ItemId != _acceptedId)
        {
            MUPLogger.Info($"ShowcaseDropSlot {name}: wrong item, snaps back.", this);
            return;
        }

        item.Consume();
        IsFilled = true;
        _image.sprite = _filledSprite;
        _punch.Play();
        MUPLogger.Info($"ShowcaseDropSlot {name}: item placed.", this);
    }

    /// <summary>Empties the slot.</summary>
    public void ResetSlot()
    {
        IsFilled = false;
        _image.sprite = _emptySprite;
    }
}
