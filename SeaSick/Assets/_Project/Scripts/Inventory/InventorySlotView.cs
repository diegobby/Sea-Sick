using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Anything that shows inventory slots (InventoryUI, JournalUI) implements this.
public interface IInventorySlotHost
{
    void SlotClicked(InventorySlotView v, PointerEventData.InputButton button);
    void ShowTooltip(InventorySlotView v);
    void HideTooltip(InventorySlotView v);
    void BeginDrag(InventorySlotView v, PointerEventData e);
    void Drag(PointerEventData e);
    void EndDrag(PointerEventData e);
    void DropOn(InventorySlotView v);
}

// One square in the inventory screen. Created by the UI setup - you don't add this yourself.
public class InventorySlotView : MonoBehaviour,
    IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    public enum Kind { Backpack, Equip, Hotbar }

    public Kind kind;
    public int index;              // backpack slot, or weapon index for hotbar
    public EquipSlot equipSlot;

    public Image background;
    public Image icon;
    public TMP_Text countText;
    public TMP_Text labelText;

    [HideInInspector] public MonoBehaviour owner;      // InventoryUI or JournalUI
    IInventorySlotHost Host => owner as IInventorySlotHost;

    public void OnPointerClick(PointerEventData e)
    {
        if (e.dragging) return;
        Host?.SlotClicked(this, e.button);
    }

    public void OnPointerEnter(PointerEventData e) => Host?.ShowTooltip(this);
    public void OnPointerExit(PointerEventData e) => Host?.HideTooltip(this);
    public void OnBeginDrag(PointerEventData e) => Host?.BeginDrag(this, e);
    public void OnDrag(PointerEventData e) => Host?.Drag(e);
    public void OnEndDrag(PointerEventData e) => Host?.EndDrag(e);
    public void OnDrop(PointerEventData e) => Host?.DropOn(this);
}
