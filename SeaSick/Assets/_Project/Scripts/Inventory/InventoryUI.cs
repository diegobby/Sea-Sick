using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Builds the whole inventory screen when the game starts (placeholder look - restyle later).
//   Tab / I : open & close      Esc : close
//   Click   : equip / use / unequip      Right-click : drop one on the ground
//   Drag    : move, swap, equip, or drag outside the window to drop
//   1 2 3 / Q : pick the active weapon (shown bottom-left)
public class InventoryUI : MonoBehaviour, IInventorySlotHost
{
    public Inventory inventory;
    public PlayerMovement player;

    [Header("Look")]
    public int columns = 6;
    public float slotSize = 88f;
    public float gap = 8f;
    public Color panelColor = new Color(0.09f, 0.10f, 0.16f, 0.96f);
    public Color slotColor = new Color(0.18f, 0.20f, 0.29f, 1f);
    public Color highlightColor = new Color(0.98f, 0.78f, 0.30f, 1f);
    public Color textColor = new Color(0.95f, 0.91f, 0.84f, 1f);
    public Color dimTextColor = new Color(0.95f, 0.91f, 0.84f, 0.35f);

    // Filled in by "Sea Sick > Build Inventory UI In Scene". Move/resize/re-skin these objects freely.
    [Header("Built UI (made by the setup menu)")]
    [SerializeField] Canvas canvas;
    [SerializeField] RectTransform panel, tooltip, toastArea;
    [SerializeField] TMP_Text tooltipText, statsText;
    [SerializeField] Image ghost;
    [SerializeField] List<InventorySlotView> backpack = new List<InventorySlotView>();
    [SerializeField] List<InventorySlotView> equip = new List<InventorySlotView>();
    [SerializeField] List<InventorySlotView> hotbar = new List<InventorySlotView>();

    public bool HasBuiltUI => canvas != null && panel != null;

    bool open;
    InventorySlotView dragging, hovered;
    bool dropHandled;

    public bool IsOpen => open;

    void Awake()
    {
        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        if (inventory == null) { Debug.LogWarning("[Inventory] No Inventory found on the player."); enabled = false; return; }

        EnsureEventSystem();
        if (!HasBuiltUI) Build();             // nothing in the scene yet: make a default one
        foreach (var v in backpack) v.owner = this;
        foreach (var v in equip) v.owner = this;
        foreach (var v in hotbar) v.owner = this;
        inventory.onChanged.AddListener(Refresh);
        inventory.onItemAdded.AddListener(Toast);
    }

    void Start() { Refresh(); SetOpen(false); }

    void OnDestroy()
    {
        if (inventory == null) return;
        inventory.onChanged.RemoveListener(Refresh);
        inventory.onItemAdded.RemoveListener(Toast);
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.tabKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame) SetOpen(!open);
        else if (open && kb.escapeKey.wasPressedThisFrame) SetOpen(false);

        bool playerBusy = player != null && player.IsFrozen && !open;   // fishing, cutscene...
        if (!open && !playerBusy)
        {
            if (kb.digit1Key.wasPressedThisFrame) inventory.SetActiveWeapon(0);
            if (kb.digit2Key.wasPressedThisFrame) inventory.SetActiveWeapon(1);
            if (kb.digit3Key.wasPressedThisFrame) inventory.SetActiveWeapon(2);
            if (kb.qKey.wasPressedThisFrame) inventory.CycleWeapon();
        }
    }

    public void SetOpen(bool value)
    {
        if (value && player != null && player.IsFrozen) return;   // don't open mid-fishing
        if (open == value && panel.gameObject.activeSelf == value) return;
        open = value;
        panel.gameObject.SetActive(value);
        if (!value) { CancelDrag(); tooltip.gameObject.SetActive(false); }
        if (player != null) player.SetFrozen(value);
        Refresh();
    }

    // ---------------- refresh ----------------

    void Refresh()
    {
        for (int i = 0; i < backpack.Count; i++)
        {
            var s = inventory.GetSlot(i);
            Fill(backpack[i], s != null && !s.IsEmpty ? s.item : null, s != null ? s.count : 0);
        }
        foreach (var v in equip) Fill(v, inventory.GetEquipped(v.equipSlot), 1);
        for (int i = 0; i < hotbar.Count; i++)
        {
            Fill(hotbar[i], inventory.GetEquipped((EquipSlot)i), 1);
            hotbar[i].background.color = i == inventory.ActiveWeaponIndex ? highlightColor : slotColor;
        }
        if (hovered != null) ShowTooltip(hovered);
    }

    void Fill(InventorySlotView v, ItemData item, int count)
    {
        v.icon.enabled = item != null;
        v.icon.sprite = item != null ? item.icon : null;
        if (item != null && item.icon == null) v.icon.color = new Color(1f, 0.85f, 0.3f); else v.icon.color = Color.white;
        v.countText.text = item != null && count > 1 ? count.ToString() : "";
        if (v.labelText != null) v.labelText.enabled = item == null;
    }

    // ---------------- clicks ----------------

    public void SlotClicked(InventorySlotView v, PointerEventData.InputButton button)
    {
        switch (v.kind)
        {
            case InventorySlotView.Kind.Backpack:
                if (button == PointerEventData.InputButton.Right) DropToWorld(inventory.TakeFromSlot(v.index, 1));
                else inventory.UseSlot(v.index);
                break;
            case InventorySlotView.Kind.Equip:
                if (button == PointerEventData.InputButton.Left) inventory.Unequip(v.equipSlot);
                break;
            case InventorySlotView.Kind.Hotbar:
                inventory.SetActiveWeapon(v.index);
                break;
        }
    }

    // ---------------- drag & drop ----------------

    public void BeginDrag(InventorySlotView v, PointerEventData e)
    {
        if (!open || v.kind == InventorySlotView.Kind.Hotbar || !v.icon.enabled) return;
        dragging = v;
        dropHandled = false;
        ghost.sprite = v.icon.sprite;
        ghost.color = v.icon.color;
        ghost.gameObject.SetActive(true);
        ghost.transform.SetAsLastSibling();
        Drag(e);
    }

    public void Drag(PointerEventData e)
    {
        if (dragging == null) return;
        ghost.rectTransform.position = e.position;
    }

    public void DropOn(InventorySlotView target)
    {
        if (dragging == null || target == dragging) return;
        dropHandled = true;
        var from = dragging;

        if (from.kind == InventorySlotView.Kind.Backpack && target.kind == InventorySlotView.Kind.Backpack)
            inventory.MoveSlot(from.index, target.index);
        else if (from.kind == InventorySlotView.Kind.Backpack && target.kind == InventorySlotView.Kind.Equip)
            inventory.EquipFromSlot(from.index, target.equipSlot);
        else if (from.kind == InventorySlotView.Kind.Equip && target.kind == InventorySlotView.Kind.Backpack)
            inventory.Unequip(from.equipSlot, target.index);
        else if (from.kind == InventorySlotView.Kind.Equip && target.kind == InventorySlotView.Kind.Equip)
            inventory.SwapEquipSlots(from.equipSlot, target.equipSlot);
    }

    public void EndDrag(PointerEventData e)
    {
        if (dragging == null) return;
        bool insideWindow = RectTransformUtility.RectangleContainsScreenPoint(panel, e.position, null);
        if (!dropHandled && !insideWindow)
        {
            if (dragging.kind == InventorySlotView.Kind.Backpack)
            {
                var s = inventory.GetSlot(dragging.index);
                if (s != null) DropToWorld(inventory.TakeFromSlot(dragging.index, s.count));
            }
            else if (dragging.kind == InventorySlotView.Kind.Equip)
            {
                var item = inventory.TakeEquipped(dragging.equipSlot);
                if (item != null) DropToWorld(new ItemStack(item, 1));
            }
        }
        CancelDrag();
    }

    void CancelDrag()
    {
        dragging = null;
        if (ghost != null) ghost.gameObject.SetActive(false);
    }

    void DropToWorld(ItemStack stack)
    {
        if (stack == null || stack.IsEmpty) return;
        Vector3 origin = inventory.transform.position;
        Vector2 facing = player != null ? player.Facing : Vector2.down;
        if (facing.sqrMagnitude < 0.01f) facing = Vector2.down;
        ItemPickup.Spawn(stack.item, stack.count, origin + (Vector3)(facing * 0.4f), facing * 3f);
    }

    // ---------------- tooltip ----------------

    public void ShowTooltip(InventorySlotView v)
    {
        hovered = v;
        ItemData item = null; int count = 0;
        if (v.kind == InventorySlotView.Kind.Backpack)
        {
            var s = inventory.GetSlot(v.index);
            if (s != null && !s.IsEmpty) { item = s.item; count = s.count; }
        }
        else item = inventory.GetEquipped(v.kind == InventorySlotView.Kind.Hotbar ? (EquipSlot)v.index : v.equipSlot);

        if (item == null || !open) { tooltip.gameObject.SetActive(false); return; }
        tooltip.gameObject.SetActive(true);

        tooltipText.text = $"<b>{item.displayName}</b>  <size=70%><color=#9aa3c0>{item.type}" +
                           (item.type == ItemType.Weapon ? $" · {item.weaponType}" : "") +
                           (count > 1 ? $" · x{count}" : "") + "</color></size>\n" +
                           $"<size=80%>{item.description}</size>";

        var sb = new StringBuilder();
        if (item.damage > 0) sb.AppendLine($"Damage  {item.damage}");
        if (item.defense > 0) sb.AppendLine($"Defense  {item.defense}");
        if (item.plagueResist > 0) sb.AppendLine($"Plague resist  {item.plagueResist}%");
        if (item.heal > 0) sb.AppendLine($"Heals  {item.heal}");
        if (item.sellValue > 0) sb.AppendLine($"<color=#9aa3c0>Sells for {item.sellValue}</color>");
        statsText.text = sb.ToString();
    }

    public void HideTooltip(InventorySlotView v)
    {
        if (hovered == v) { hovered = null; tooltip.gameObject.SetActive(false); }
    }

    // ---------------- toasts ("+1 Bass") ----------------

    void Toast(ItemData item, int amount)
    {
        var t = NewText("Toast", toastArea, $"+{amount} {item.displayName}", 30, TextAlignmentOptions.BottomRight);
        var rt = t.rectTransform;
        rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(1, 0);
        rt.sizeDelta = new Vector2(0, 40);
        for (int i = 0; i < toastArea.childCount; i++)
            ((RectTransform)toastArea.GetChild(i)).anchoredPosition = new Vector2(0, (toastArea.childCount - 1 - i) * 42f);
        StartCoroutine(FadeToast(t));
    }

    IEnumerator FadeToast(TMP_Text t)
    {
        yield return new WaitForSecondsRealtime(1.6f);
        for (float a = 1f; a > 0f; a -= Time.unscaledDeltaTime * 2f)
        {
            if (t == null) yield break;
            t.alpha = a;
            yield return null;
        }
        if (t != null) Destroy(t.gameObject);
    }

    // ---------------- building the UI ----------------

    // Called by the editor menu to put the UI into the scene so you can edit it.
    public void BuildForEditing()
    {
        if (canvas != null) DestroyImmediate(canvas.gameObject);
        backpack.Clear(); equip.Clear(); hotbar.Clear();
        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
        Build();
        panel.gameObject.SetActive(true);    // visible while editing; hidden again on Play
    }

    void Build()
    {
        var cgo = new GameObject("InventoryCanvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();

        float step = slotSize + gap;
        int rows = Mathf.CeilToInt(inventory.SlotCount / (float)columns);
        float equipX = 24f, gridX = equipX + slotSize + 40f, top = 100f;
        float gridW = columns * step - gap, gridH = rows * step - gap;
        float tipH = 150f;
        float width = gridX + gridW + 24f;
        float height = top + Mathf.Max(gridH + 16f + tipH, 5 * step) + 24f;

        // window
        panel = NewRect("InventoryWindow", cgo.transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(width, height);
        panel.gameObject.AddComponent<Image>().color = panelColor;

        var title = NewText("Title", panel, "Inventory", 36, TextAlignmentOptions.Left);
        Place(title.rectTransform, 24, 18, width - 48, 40);

        var bagTitle = NewText("BagTitle", panel, "Backpack", 22, TextAlignmentOptions.Left);
        bagTitle.color = dimTextColor;
        Place(bagTitle.rectTransform, gridX, top - 30, 200, 26);

        var equipTitle = NewText("EquipTitle", panel, "Gear", 22, TextAlignmentOptions.Left);
        equipTitle.color = dimTextColor;
        Place(equipTitle.rectTransform, equipX, top - 30, 120, 26);

        // equipment column
        string[] labels = { "W1", "W2", "W3", "Head", "Body" };
        for (int i = 0; i < 5; i++)
        {
            var v = NewSlot(panel, InventorySlotView.Kind.Equip, i, labels[i]);
            v.equipSlot = (EquipSlot)i;
            Place((RectTransform)v.transform, equipX, top + i * step, slotSize, slotSize);
            equip.Add(v);
        }

        // backpack grid
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            var v = NewSlot(panel, InventorySlotView.Kind.Backpack, i, null);
            Place((RectTransform)v.transform, gridX + (i % columns) * step, top + (i / columns) * step, slotSize, slotSize);
            backpack.Add(v);
        }

        // tooltip
        tooltip = NewRect("Tooltip", panel);
        Place(tooltip, gridX, top + gridH + 16f, gridW, tipH);
        tooltip.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.25f);
        tooltipText = NewText("Text", tooltip, "", 28, TextAlignmentOptions.TopLeft);
        Place(tooltipText.rectTransform, 14, 10, gridW * 0.62f, tipH - 20);
        statsText = NewText("Stats", tooltip, "", 24, TextAlignmentOptions.TopRight);
        Place(statsText.rectTransform, gridW * 0.62f, 10, gridW * 0.38f - 14, tipH - 20);
        tooltip.gameObject.SetActive(false);

        // weapon hotbar (always visible)
        var bar = NewRect("WeaponHotbar", cgo.transform);
        bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero;
        bar.anchoredPosition = new Vector2(24, 24);
        float hs = 72f;
        bar.sizeDelta = new Vector2(3 * (hs + 6), hs);
        for (int i = 0; i < Inventory.WeaponSlots; i++)
        {
            var v = NewSlot(bar, InventorySlotView.Kind.Hotbar, i, (i + 1).ToString());
            var rt = (RectTransform)v.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(i * (hs + 6), 0);
            rt.sizeDelta = new Vector2(hs, hs);
            hotbar.Add(v);
        }

        // toasts (bottom-right)
        toastArea = NewRect("Toasts", cgo.transform);
        toastArea.anchorMin = toastArea.anchorMax = toastArea.pivot = new Vector2(1, 0);
        toastArea.anchoredPosition = new Vector2(-32, 32);
        toastArea.sizeDelta = new Vector2(500, 200);

        // drag ghost
        var g = NewRect("DragGhost", cgo.transform);
        g.sizeDelta = new Vector2(slotSize * 0.8f, slotSize * 0.8f);
        ghost = g.gameObject.AddComponent<Image>();
        ghost.raycastTarget = false;
        ghost.preserveAspect = true;
        g.gameObject.SetActive(false);
    }

    InventorySlotView NewSlot(Transform parent, InventorySlotView.Kind kind, int index, string label)
    {
        var rt = NewRect(kind + "Slot" + index, parent);
        var bg = rt.gameObject.AddComponent<Image>();
        bg.color = slotColor;

        var iconRT = NewRect("Icon", rt);
        iconRT.anchorMin = Vector2.zero; iconRT.anchorMax = Vector2.one;
        iconRT.offsetMin = new Vector2(10, 10); iconRT.offsetMax = new Vector2(-10, -10);
        var icon = iconRT.gameObject.AddComponent<Image>();
        icon.preserveAspect = true; icon.raycastTarget = false;

        var count = NewText("Count", rt, "", 24, TextAlignmentOptions.BottomRight);
        count.rectTransform.anchorMin = Vector2.zero; count.rectTransform.anchorMax = Vector2.one;
        count.rectTransform.offsetMin = new Vector2(4, 2); count.rectTransform.offsetMax = new Vector2(-6, -2);

        TMP_Text lab = null;
        if (!string.IsNullOrEmpty(label))
        {
            lab = NewText("Label", rt, label, 20, TextAlignmentOptions.Center);
            lab.color = dimTextColor;
            lab.rectTransform.anchorMin = Vector2.zero; lab.rectTransform.anchorMax = Vector2.one;
            lab.rectTransform.offsetMin = lab.rectTransform.offsetMax = Vector2.zero;
        }

        var v = rt.gameObject.AddComponent<InventorySlotView>();
        v.kind = kind; v.index = index; v.background = bg; v.icon = icon; v.countText = count; v.labelText = lab; v.owner = this;
        return v;
    }

    TMP_Text NewText(string name, Transform parent, string text, float size, TextAlignmentOptions align)
    {
        var rt = NewRect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.alignment = align; t.color = textColor;
        t.raycastTarget = false; t.richText = true;
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    // position from the parent's top-left corner, in pixels
    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }
}
