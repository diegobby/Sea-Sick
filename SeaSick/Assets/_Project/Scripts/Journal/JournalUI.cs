using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// The fisherman's journal: a book in the bottom-right corner that holds every menu.
//   Tab / I or click the book : open/close (book flies up, cover swings open)
//   Q / E or click a ribbon   : flip to the previous/next page
//   Esc                        : close
// Pages: Bag (inventory + gear), Crafting, Weapons, Map, Quests.
// Everything is built into the scene by "Sea Sick > Create Journal" so you can move it and swap the art.
public class JournalUI : MonoBehaviour, IInventorySlotHost
{
    public Inventory inventory;
    public PlayerMovement player;
    public List<CraftingRecipe> recipes = new List<CraftingRecipe>();

    [Header("Art (placeholder - swap for your own)")]
    public Sprite bookOpenSprite;
    public Sprite bookCoverSprite;
    public Sprite pageSprite;
    public Sprite bookIconSprite;
    public Sprite slotSprite;
    public Sprite ribbonSprite;
    public Sprite[] tabIcons = new Sprite[5];
    public TMP_FontAsset font;

    [Header("Size")]
    [Tooltip("1 = normal. 0.8 = smaller book, 1.2 = bigger. Updates live in the editor.")]
    [Range(0.4f, 1.6f)] public float bookScale = 1f;

    [Header("Feel")]
    public float flySeconds = 0.28f;
    [Tooltip("How long the cover takes to swing open/closed.")]
    public float openSeconds = 0.42f;
    public float pageFlipSeconds = 0.32f;
    [Tooltip("How dark the cover/page gets while it's turned edge-on.")]
    public Color turnShade = new Color(0.55f, 0.5f, 0.5f, 1f);
    [Tooltip("How much the cover/page swings toward you (perspective). 0 = flat.")]
    [Range(0f, 0.6f)] public float turnPerspective = 0.3f;
    public Color inkColor = new Color32(70, 46, 34, 255);
    public Color fadedInkColor = new Color32(70, 46, 34, 120);
    public Color highlightColor = new Color32(255, 214, 102, 255);

    public static readonly string[] PageNames = { "Bag", "Crafting", "Weapons", "Map", "Quests" };
    static readonly Color[] RibbonColors =
    {
        new Color32(200, 84, 70, 255), new Color32(104, 160, 96, 255), new Color32(96, 128, 200, 255),
        new Color32(214, 170, 80, 255), new Color32(156, 104, 180, 255)
    };

    // ---- built UI (made by the setup menu) ----
    [Header("Built UI (made by the setup menu)")]
    [SerializeField] Canvas canvas;
    [SerializeField] RectTransform bookButton, bookRoot, cover, flipper, toastArea;
    [SerializeField] RectTransform spreadLeft, spreadRight;   // the open book, split at the spine
    [SerializeField] GameObject coverFront, coverBack;          // the two faces of the swinging cover
    [SerializeField] CanvasGroup contentGroup, ribbonGroup;
    [SerializeField] List<RectTransform> ribbons = new List<RectTransform>();
    [SerializeField] List<RectTransform> pages = new List<RectTransform>();
    [SerializeField] List<InventorySlotView> backpack = new List<InventorySlotView>();
    [SerializeField] List<InventorySlotView> equip = new List<InventorySlotView>();
    [SerializeField] List<InventorySlotView> hotbar = new List<InventorySlotView>();
    [SerializeField] TMP_Text tooltipText, gearStatsText;
    [SerializeField] RectTransform recipeList;
    [SerializeField] Image craftIcon;
    [SerializeField] TMP_Text craftName, craftDesc, craftIngredients, craftButtonText;
    [SerializeField] Button craftButton;
    [SerializeField] List<Image> weaponIcons = new List<Image>();
    [SerializeField] List<TMP_Text> weaponTexts = new List<TMP_Text>();
    [SerializeField] Image ghost;

    public bool HasBuiltUI => canvas != null && bookRoot != null && spreadLeft != null && spreadRight != null && cover != null &&
                              coverFront != null && coverBack != null && coverFront.GetComponent<TurningGraphic>() != null &&
                              spreadLeft.GetComponent<TurningGraphic>() != null &&
                              flipper != null && flipper.GetComponent<TurningGraphic>() != null;
    public bool IsOpen => open;

    bool open, busy;
    int page;
    InventorySlotView dragging, hovered;
    bool dropHandled;
    CraftingRecipe selectedRecipe;
    Vector2 bookHome;
    const float BookW = 1024f, BookH = 640f;

    // ======================================================================
    void Awake()
    {
        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        if (inventory == null) { Debug.LogWarning("[Journal] No Inventory on the player."); enabled = false; return; }

        EnsureEventSystem();
        if (!HasBuiltUI)
        {
            // nothing built, or built by an older version: make a fresh one for this play session
            if (canvas != null) { Destroy(canvas.gameObject); canvas = null; }
            ClearBuiltLists();
            Build();
            if (bookRoot != null) Debug.Log("[Journal] Built a fresh book for this session. Run 'Sea Sick > Create Journal' to save it in the scene.");
        }

        foreach (var v in backpack) v.owner = this;
        foreach (var v in equip) v.owner = this;
        foreach (var v in hotbar) v.owner = this;

        for (int i = 0; i < ribbons.Count; i++)
        {
            int idx = i;
            var b = ribbons[i].GetComponent<Button>();
            if (b != null) b.onClick.AddListener(() => GoToPage(idx));
        }
        var bb = bookButton.GetComponent<Button>();
        if (bb != null) bb.onClick.AddListener(Toggle);
        if (craftButton != null) craftButton.onClick.AddListener(CraftSelected);

        inventory.onChanged.AddListener(Refresh);
        inventory.onItemAdded.AddListener(Toast);
    }

    void Start()
    {
        bookHome = Vector2.zero;
        bookRoot.gameObject.SetActive(false);
        bookButton.gameObject.SetActive(true);
        ghost.gameObject.SetActive(false);
        ShowPage(0);
        Refresh();
    }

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

        if (kb.tabKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame) Toggle();
        else if (open && kb.escapeKey.wasPressedThisFrame) Toggle();

        if (open && !busy)
        {
            if (kb.eKey.wasPressedThisFrame) GoToPage((page + 1) % pages.Count);
            if (kb.qKey.wasPressedThisFrame) GoToPage((page - 1 + pages.Count) % pages.Count);
        }
        else if (!open && !(player != null && player.IsFrozen))
        {
            if (kb.digit1Key.wasPressedThisFrame) inventory.SetActiveWeapon(0);
            if (kb.digit2Key.wasPressedThisFrame) inventory.SetActiveWeapon(1);
            if (kb.digit3Key.wasPressedThisFrame) inventory.SetActiveWeapon(2);
            if (kb.qKey.wasPressedThisFrame) inventory.CycleWeapon();
        }

        // gentle bob on the corner book
        if (!open && bookButton.gameObject.activeSelf)
            bookButton.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 2f) * 3f);
    }

    // ======================================================================
    // open / close animation

    public void Toggle()
    {
        if (busy) return;
        if (!open && player != null && player.IsFrozen) return;   // fishing, cutscene...
        StartCoroutine(open ? CloseRoutine() : OpenRoutine());
    }

    IEnumerator OpenRoutine()
    {
        busy = true; open = true;
        if (player != null) player.SetFrozen(true);
        Sound.Play("book_open");
        Refresh();

        Vector2 from = ButtonPositionInCanvas();
        Vector2 closedSpot = ClosedSpot();          // closed book = just the cover (right half), centered

        bookRoot.gameObject.SetActive(true);
        bookButton.gameObject.SetActive(false);
        spreadRight.gameObject.SetActive(true);     // right page waits under the cover
        spreadLeft.gameObject.SetActive(false);
        contentGroup.alpha = 0f; ribbonGroup.alpha = 0f;
        contentGroup.blocksRaycasts = false;
        flipper.gameObject.SetActive(false);
        cover.gameObject.SetActive(true);
        TurnCover(0f);

        // 1. fly up from the corner
        yield return Tween(flySeconds, t =>
        {
            float e = EaseOutBack(t);
            bookRoot.anchoredPosition = Vector2.LerpUnclamped(from, closedSpot, e);
            bookRoot.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1f, e) * bookScale;
            bookRoot.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-12f, 0f, t));
        });

        // 2. the cover swings over the spine in one motion while the book slides to the middle
        yield return Tween(openSeconds, t =>
        {
            TurnCover(EaseInOut(t));
            bookRoot.anchoredPosition = Vector2.Lerp(closedSpot, bookHome, EaseInOut(t));
        });
        cover.gameObject.SetActive(false);
        spreadLeft.gameObject.SetActive(true);      // identical to the cover's inside, so no pop

        // 3. pages and ribbons fade in
        yield return Tween(0.12f, t => { contentGroup.alpha = t; ribbonGroup.alpha = t; });
        contentGroup.blocksRaycasts = true;
        busy = false;
    }

    IEnumerator CloseRoutine()
    {
        busy = true;
        CancelDrag(); HideTooltipNow();
        Sound.Play("book_close");
        contentGroup.blocksRaycasts = false;
        Vector2 closedSpot = ClosedSpot();
        Vector2 to = ButtonPositionInCanvas();

        yield return Tween(0.08f, t => { contentGroup.alpha = 1f - t; ribbonGroup.alpha = 1f - t; });

        spreadLeft.gameObject.SetActive(false);
        cover.gameObject.SetActive(true);
        TurnCover(1f);
        yield return Tween(openSeconds, t =>
        {
            TurnCover(1f - EaseInOut(t));
            bookRoot.anchoredPosition = Vector2.Lerp(bookHome, closedSpot, EaseInOut(t));
        });

        yield return Tween(flySeconds * 0.8f, t =>
        {
            float e = EaseInOut(t);
            bookRoot.anchoredPosition = Vector2.Lerp(closedSpot, to, e);
            bookRoot.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, e) * bookScale;
            bookRoot.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, -12f, t));
        });

        bookRoot.gameObject.SetActive(false);
        bookButton.gameObject.SetActive(true);
        open = false; busy = false;
        if (player != null) player.SetFrozen(false);
    }

    // progress 0 = closed (cover on the right), 1 = fully open (cover lying on the left).
    void TurnCover(float progress)
    {
        float angle = Mathf.Clamp01(progress) * 180f;
        bool showBack = angle > 90f;
        if (coverFront.activeSelf == showBack) coverFront.SetActive(!showBack);
        if (coverBack.activeSelf != showBack) coverBack.SetActive(showBack);
        var shade = Color.Lerp(Color.white, turnShade, Mathf.Sin(angle * Mathf.Deg2Rad));
        foreach (var g in cover.GetComponentsInChildren<TurningGraphic>())
        {
            g.perspective = turnPerspective;
            g.color = shade;
            g.SetAngle(angle);
        }
    }

    Vector2 ClosedSpot() => bookHome + new Vector2(-BookW * 0.25f * bookScale, 0f);

    Vector2 ButtonPositionInCanvas()
    {
        var canvasRT = (RectTransform)canvas.transform;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, bookButton.position);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, screen, null, out var local);
        return local;
    }

    // ======================================================================
    // pages

    public void GoToPage(int index)
    {
        if (!open || busy || index == page || index < 0 || index >= pages.Count) return;
        StartCoroutine(FlipRoutine(index));
    }

    IEnumerator FlipRoutine(int index)
    {
        busy = true;
        CancelDrag(); HideTooltipNow();
        bool forward = index > page;
        Sound.Play("page_flip");
        contentGroup.blocksRaycasts = false;
        var flipPage = flipper.GetComponent<TurningGraphic>();
        flipPage.perspective = turnPerspective;
        bool swapped = false;

        flipper.gameObject.SetActive(true);
        yield return Tween(pageFlipSeconds, t =>
        {
            float p = EaseInOut(t);
            float angle = (forward ? p : 1f - p) * 180f;         // forward: right -> left
            flipPage.SetAngle(angle);
            flipPage.color = Color.Lerp(Color.white, turnShade, Mathf.Sin(angle * Mathf.Deg2Rad));

            if (!swapped && t >= 0.5f) { ShowPage(index); swapped = true; }
            contentGroup.alpha = Mathf.Abs(t - 0.5f) * 2f;      // old page fades out, new fades in
        });
        if (!swapped) ShowPage(index);
        flipper.gameObject.SetActive(false);
        contentGroup.alpha = 1f;
        contentGroup.blocksRaycasts = true;
        busy = false;
    }

    // The flipping page is hinged at the spine (its left edge).
    void PlaceFlipper()
    {
        flipper.anchorMin = flipper.anchorMax = new Vector2(0f, 0.5f);
        flipper.pivot = new Vector2(0f, 0.5f);
        flipper.anchoredPosition = new Vector2(BookW * 0.5f + 4f, -4f);
    }

    void ShowPage(int index)
    {
        page = index;
        for (int i = 0; i < pages.Count; i++) pages[i].gameObject.SetActive(i == index);
        for (int i = 0; i < ribbons.Count; i++)
        {
            var rt = ribbons[i];
            var p = rt.anchoredPosition;
            rt.anchoredPosition = new Vector2(i == index ? BookW - 34f : BookW - 52f, p.y);
            var img = rt.GetComponent<Image>();
            if (img != null) img.color = i == index ? RibbonColors[i % RibbonColors.Length]
                                                     : Color.Lerp(RibbonColors[i % RibbonColors.Length], Color.gray, 0.35f);
        }
        if (index == 1 && selectedRecipe == null && recipes.Count > 0) selectedRecipe = recipes[0];
        Refresh();
    }

    // ======================================================================
    // refresh everything

    void Refresh()
    {
        if (!HasBuiltUI) return;
        for (int i = 0; i < backpack.Count; i++)
        {
            var s = inventory.GetSlot(i);
            Fill(backpack[i], s != null && !s.IsEmpty ? s.item : null, s != null ? s.count : 0);
        }
        foreach (var v in equip) Fill(v, inventory.GetEquipped(v.equipSlot), 1);
        for (int i = 0; i < hotbar.Count; i++)
        {
            Fill(hotbar[i], inventory.GetEquipped((EquipSlot)i), 1);
            hotbar[i].background.color = i == inventory.ActiveWeaponIndex ? highlightColor : Color.white;
        }

        if (gearStatsText != null)
        {
            var w = inventory.ActiveWeapon;
            gearStatsText.text =
                $"Weapon: <b>{(w != null ? w.displayName : "Fists")}</b>\n" +
                $"Damage: {(w != null ? w.damage : 0)}\n" +
                $"Defense: {inventory.TotalDefense}\n" +
                $"Plague resist: {inventory.TotalPlagueResist}%";
        }

        RefreshWeaponsPage();
        RefreshCrafting();
        if (hovered != null) ShowTooltip(hovered);
    }

    void Fill(InventorySlotView v, ItemData item, int count)
    {
        v.icon.enabled = item != null;
        v.icon.sprite = item != null ? item.icon : null;
        v.icon.color = item != null && item.icon == null ? new Color(1f, 0.85f, 0.3f) : Color.white;
        v.countText.text = item != null && count > 1 ? count.ToString() : "";
        if (v.labelText != null) v.labelText.enabled = item == null;
    }

    void RefreshWeaponsPage()
    {
        for (int i = 0; i < weaponIcons.Count && i < Inventory.WeaponSlots; i++)
        {
            var w = inventory.GetEquipped((EquipSlot)i);
            weaponIcons[i].enabled = w != null;
            weaponIcons[i].sprite = w != null ? w.icon : null;
            weaponIcons[i].color = w != null && w.icon == null ? new Color(1f, 0.85f, 0.3f) : Color.white;
            string active = i == inventory.ActiveWeaponIndex ? "  <color=#b8452f>(in hand)</color>" : "";
            weaponTexts[i].text = w != null
                ? $"<b>{w.displayName}</b>{active}\n<size=80%>{w.weaponType} · Damage {w.damage}</size>"
                : $"<color=#00000055>Slot {i + 1} - empty</color>{active}";
        }
    }

    // ======================================================================
    // crafting

    void RefreshCrafting()
    {
        if (recipeList == null) return;
        for (int i = recipeList.childCount - 1; i >= 0; i--) Destroy(recipeList.GetChild(i).gameObject);

        for (int i = 0; i < recipes.Count; i++)
        {
            var r = recipes[i];
            if (r == null || r.output == null) continue;
            var row = NewRect("Recipe_" + r.output.displayName, recipeList);
            Place(row, 0, i * 62f, recipeList.rect.width > 0 ? recipeList.rect.width : 400f, 56f);
            var bg = row.gameObject.AddComponent<Image>();
            bg.sprite = slotSprite; bg.type = Image.Type.Sliced;
            bg.color = r == selectedRecipe ? highlightColor : (r.CanCraft(inventory) ? Color.white : new Color(1, 1, 1, 0.55f));
            var btn = row.gameObject.AddComponent<Button>();
            var captured = r;
            btn.onClick.AddListener(() => { selectedRecipe = captured; Sound.Play("ui_click"); Refresh(); });

            var icon = NewRect("Icon", row); Place(icon, 8, 6, 44, 44);
            var img = icon.gameObject.AddComponent<Image>();
            img.sprite = r.output.icon; img.preserveAspect = true; img.raycastTarget = false;
            if (r.output.icon == null) img.color = new Color(1f, 0.85f, 0.3f);

            var label = NewText("Name", row, r.output.displayName + (r.outputCount > 1 ? $" x{r.outputCount}" : ""), 26, TextAlignmentOptions.Left);
            Place(label.rectTransform, 62, 6, 320, 44);
        }

        var sel = selectedRecipe;
        bool has = sel != null && sel.output != null;
        craftIcon.enabled = has;
        craftIcon.sprite = has ? sel.output.icon : null;
        craftIcon.color = has && sel.output.icon == null ? new Color(1f, 0.85f, 0.3f) : Color.white;
        craftName.text = has ? sel.output.displayName + (sel.outputCount > 1 ? $" x{sel.outputCount}" : "") : "Pick a recipe";
        craftDesc.text = has ? sel.output.description : "";
        if (has)
        {
            var sb = new StringBuilder("<b>Needs</b>\n");
            foreach (var ing in sel.ingredients)
            {
                if (ing.item == null) continue;
                int need = Mathf.Max(1, ing.count), have = inventory.Count(ing.item);
                string col = have >= need ? "#3f7a3a" : "#b8452f";
                sb.AppendLine($"<color={col}>{ing.item.displayName}  {have}/{need}</color>");
            }
            craftIngredients.text = sb.ToString();
        }
        else craftIngredients.text = recipes.Count == 0 ? "No recipes yet." : "";

        bool can = has && sel.CanCraft(inventory);
        craftButton.interactable = can;
        craftButtonText.text = can ? "Craft" : "Can't craft";
    }

    void CraftSelected()
    {
        if (selectedRecipe != null && selectedRecipe.Craft(inventory)) Sound.Play("craft");
    }

    // ======================================================================
    // inventory slots (same rules as InventoryUI)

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

    public void BeginDrag(InventorySlotView v, PointerEventData e)
    {
        if (!open || busy || v.kind == InventorySlotView.Kind.Hotbar || !v.icon.enabled) return;
        dragging = v; dropHandled = false;
        ghost.sprite = v.icon.sprite; ghost.color = v.icon.color;
        ghost.gameObject.SetActive(true);
        ghost.transform.SetAsLastSibling();
        Drag(e);
    }

    public void Drag(PointerEventData e)
    {
        if (dragging != null) ghost.rectTransform.position = e.position;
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
        bool onBook = RectTransformUtility.RectangleContainsScreenPoint(bookRoot, e.position, null);
        if (!dropHandled && !onBook)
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
        Vector2 facing = player != null ? player.Facing : Vector2.down;
        if (facing.sqrMagnitude < 0.01f) facing = Vector2.down;
        ItemPickup.Spawn(stack.item, stack.count, inventory.transform.position + (Vector3)(facing * 0.4f), facing * 3f);
    }

    public void ShowTooltip(InventorySlotView v)
    {
        hovered = v;
        if (tooltipText == null) return;
        ItemData item = null; int count = 0;
        if (v.kind == InventorySlotView.Kind.Backpack)
        {
            var s = inventory.GetSlot(v.index);
            if (s != null && !s.IsEmpty) { item = s.item; count = s.count; }
        }
        else item = inventory.GetEquipped(v.kind == InventorySlotView.Kind.Hotbar ? (EquipSlot)v.index : v.equipSlot);

        if (item == null || !open) { tooltipText.text = "<color=#00000055>Hover an item to read about it.</color>"; return; }
        var sb = new StringBuilder();
        sb.Append($"<b>{item.displayName}</b>  <size=75%>{item.type}");
        if (item.type == ItemType.Weapon) sb.Append($" · {item.weaponType}");
        if (count > 1) sb.Append($" · x{count}");
        sb.AppendLine("</size>");
        if (!string.IsNullOrEmpty(item.description)) sb.AppendLine($"<size=85%><i>{item.description}</i></size>");
        if (item.damage > 0) sb.AppendLine($"Damage {item.damage}");
        if (item.defense > 0) sb.AppendLine($"Defense {item.defense}");
        if (item.plagueResist > 0) sb.AppendLine($"Plague resist {item.plagueResist}%");
        if (item.heal > 0) sb.AppendLine($"Heals {item.heal}");
        if (item.sellValue > 0) sb.Append($"<size=80%>Sells for {item.sellValue}</size>");
        tooltipText.text = sb.ToString();
    }

    public void HideTooltip(InventorySlotView v)
    {
        if (hovered == v) HideTooltipNow();
    }

    void HideTooltipNow()
    {
        hovered = null;
        if (tooltipText != null) tooltipText.text = "<color=#00000055>Hover an item to read about it.</color>";
    }

    // ======================================================================
    // toasts

    void Toast(ItemData item, int amount)
    {
        var t = NewText("Toast", toastArea, $"+{amount} {item.displayName}", 30, TextAlignmentOptions.BottomRight);
        t.color = Color.white;
        t.outlineWidth = 0.2f; t.outlineColor = new Color32(28, 24, 40, 255);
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

    // ======================================================================
    // tween helpers

    IEnumerator Tween(float seconds, System.Action<float> step)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            step(Mathf.Clamp01(t / seconds));
            yield return null;
        }
        step(1f);
    }

    static float EaseOutBack(float t) { const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(t - 1f, 3) + c1 * Mathf.Pow(t - 1f, 2); }
    static float EaseInOut(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2) / 2f;
    static float EaseIn(float t) => t * t;
    static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

    // ======================================================================
    // building the UI (runs from the setup menu, or at Play if nothing was built)

    void OnValidate()
    {
        if (!Application.isPlaying && bookRoot != null) bookRoot.localScale = Vector3.one * bookScale;
    }

    void ClearBuiltLists()
    {
        ribbons.Clear(); pages.Clear(); backpack.Clear(); equip.Clear(); hotbar.Clear();
        weaponIcons.Clear(); weaponTexts.Clear();
    }

    public void BuildForEditing()
    {
        if (canvas != null) DestroyImmediate(canvas.gameObject);
        ClearBuiltLists();
        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
        Build();
        bookRoot.localScale = Vector3.one * bookScale;
        bookRoot.gameObject.SetActive(true);   // visible while editing; hidden again on Play
        cover.gameObject.SetActive(false);
        flipper.gameObject.SetActive(false);
        for (int i = 0; i < pages.Count; i++) pages[i].gameObject.SetActive(i == 0);
    }

    void Build()
    {
        var cgo = new GameObject("JournalCanvas", typeof(RectTransform));
        cgo.layer = LayerMask.NameToLayer("UI");
        cgo.transform.SetParent(transform, false);
        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();

        // ---- corner book button ----
        bookButton = NewRect("BookButton", cgo.transform);
        bookButton.anchorMin = bookButton.anchorMax = new Vector2(1, 0);
        bookButton.pivot = new Vector2(0.5f, 0.5f);
        bookButton.anchoredPosition = new Vector2(-90, 100);
        bookButton.sizeDelta = new Vector2(112, 112);
        var bimg = bookButton.gameObject.AddComponent<Image>();
        bimg.sprite = bookIconSprite; bimg.preserveAspect = true;
        if (bookIconSprite == null) bimg.color = new Color32(108, 62, 40, 255);
        bookButton.gameObject.AddComponent<Button>();
        var hint = NewText("Hint", bookButton, "Tab", 24, TextAlignmentOptions.Center);
        hint.color = Color.white; hint.outlineWidth = 0.25f; hint.outlineColor = new Color32(28, 24, 40, 255);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        hint.rectTransform.pivot = new Vector2(0.5f, 1f);
        hint.rectTransform.anchoredPosition = new Vector2(0, 4);
        hint.rectTransform.sizeDelta = new Vector2(120, 30);

        // ---- the book ----
        bookRoot = NewRect("Book", cgo.transform);
        bookRoot.anchorMin = bookRoot.anchorMax = bookRoot.pivot = new Vector2(0.5f, 0.5f);
        bookRoot.sizeDelta = new Vector2(BookW, BookH);

        // ribbons first so they sit behind the pages
        var ribbonsRT = NewRect("Ribbons", bookRoot); Stretch(ribbonsRT);
        ribbonGroup = ribbonsRT.gameObject.AddComponent<CanvasGroup>();
        for (int i = 0; i < PageNames.Length; i++)
        {
            var r = NewRect("Ribbon_" + PageNames[i], ribbonsRT);
            Place(r, BookW - 52f, 70f + i * 72f, 150f, 64f);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = ribbonSprite; img.color = RibbonColors[i];
            r.gameObject.AddComponent<Button>();
            var ic = NewRect("Icon", r); Place(ic, 70f, 8f, 48f, 48f);
            var icImg = ic.gameObject.AddComponent<Image>();
            icImg.sprite = i < tabIcons.Length ? tabIcons[i] : null; icImg.raycastTarget = false; icImg.preserveAspect = true;
            if (icImg.sprite == null) icImg.enabled = false;
            ribbons.Add(r);
        }

        spreadLeft = HalfSpread("SpreadLeft", bookRoot, true);
        spreadRight = HalfSpread("SpreadRight", bookRoot, false);

        // ---- pages ----
        var contentRT = NewRect("Pages", bookRoot); Stretch(contentRT);
        contentGroup = contentRT.gameObject.AddComponent<CanvasGroup>();
        const float LX = 52f, RX = 548f, PY = 40f, PW = 424f, PH = 548f;

        // Bag
        var bag = NewPage(contentRT, "Page_Bag");
        Title(bag, "Backpack", LX, PY);
        float step = 84f;
        for (int i = 0; i < inventory.SlotCount; i++)
        {
            var v = NewSlot(bag, InventorySlotView.Kind.Backpack, i, null, 76f);
            Place((RectTransform)v.transform, LX + (i % 5) * step, PY + 54f + (i / 5) * step, 76f, 76f);
            backpack.Add(v);
        }
        Title(bag, "Gear", RX, PY);
        string[] labels = { "W1", "W2", "W3", "Head", "Body" };
        for (int i = 0; i < 5; i++)
        {
            var v = NewSlot(bag, InventorySlotView.Kind.Equip, i, labels[i], 76f);
            v.equipSlot = (EquipSlot)i;
            float x = i < 3 ? RX + i * step : RX + (i - 3) * step;
            float y = i < 3 ? PY + 54f : PY + 54f + step;
            Place((RectTransform)v.transform, x, y, 76f, 76f);
            equip.Add(v);
        }
        gearStatsText = NewText("Stats", bag, "", 24, TextAlignmentOptions.TopLeft);
        Place(gearStatsText.rectTransform, RX + 2 * step + 6f, PY + 54f + step, PW - 2 * step - 6f, 120f);
        tooltipText = NewText("ItemInfo", bag, "", 25, TextAlignmentOptions.TopLeft);
        Place(tooltipText.rectTransform, RX, PY + 54f + 2 * step + 60f, PW, PH - (54f + 2 * step + 60f));

        // Crafting
        var craft = NewPage(contentRT, "Page_Crafting");
        Title(craft, "Crafting", LX, PY);
        recipeList = NewRect("RecipeList", craft);
        Place(recipeList, LX, PY + 54f, PW, PH - 54f);
        var ci = NewRect("CraftIcon", craft); Place(ci, RX, PY + 10f, 96f, 96f);
        craftIcon = ci.gameObject.AddComponent<Image>(); craftIcon.preserveAspect = true;
        craftName = NewText("CraftName", craft, "", 34, TextAlignmentOptions.Left);
        Place(craftName.rectTransform, RX + 110f, PY + 20f, PW - 110f, 70f);
        craftDesc = NewText("CraftDesc", craft, "", 24, TextAlignmentOptions.TopLeft);
        Place(craftDesc.rectTransform, RX, PY + 120f, PW, 90f);
        craftIngredients = NewText("CraftNeeds", craft, "", 26, TextAlignmentOptions.TopLeft);
        Place(craftIngredients.rectTransform, RX, PY + 220f, PW, 220f);
        var cb = NewRect("CraftButton", craft); Place(cb, RX + PW * 0.5f - 110f, PY + PH - 80f, 220f, 64f);
        var cbImg = cb.gameObject.AddComponent<Image>(); cbImg.sprite = slotSprite; cbImg.type = Image.Type.Sliced;
        craftButton = cb.gameObject.AddComponent<Button>();
        var colors = craftButton.colors; colors.disabledColor = new Color(1, 1, 1, 0.45f); colors.highlightedColor = highlightColor; craftButton.colors = colors;
        craftButtonText = NewText("Label", cb, "Craft", 30, TextAlignmentOptions.Center);
        Stretch(craftButtonText.rectTransform);

        // Weapons
        var weapons = NewPage(contentRT, "Page_Weapons");
        Title(weapons, "Weapons", LX, PY);
        for (int i = 0; i < Inventory.WeaponSlots; i++)
        {
            var frame = NewRect("Weapon" + (i + 1), weapons); Place(frame, LX, PY + 60f + i * 150f, 120f, 120f);
            var fimg = frame.gameObject.AddComponent<Image>(); fimg.sprite = slotSprite; fimg.type = Image.Type.Sliced;
            var wi = NewRect("Icon", frame); Stretch(wi, 14f);
            var wimg = wi.gameObject.AddComponent<Image>(); wimg.preserveAspect = true; wimg.raycastTarget = false;
            weaponIcons.Add(wimg);
            var wt = NewText("Info", weapons, "", 26, TextAlignmentOptions.Left);
            Place(wt.rectTransform, LX + 140f, PY + 60f + i * 150f, PW - 140f, 120f);
            weaponTexts.Add(wt);
        }
        Title(weapons, "Upgrades", RX, PY);
        var up = NewText("UpgradesNote", weapons,
            "<i>Coming soon...</i>\n\nSharpen blades at the forge.\nCoat weapons against the plague.\nReforge with rare fish parts.", 26, TextAlignmentOptions.TopLeft);
        up.color = fadedInkColor;
        Place(up.rectTransform, RX, PY + 60f, PW, 300f);

        // Map
        var map = NewPage(contentRT, "Page_Map");
        Title(map, "Map", LX, PY);
        var mapNote = NewText("MapNote", map, "<i>Sketch of the coast goes here.</i>", 26, TextAlignmentOptions.TopLeft);
        mapNote.color = fadedInkColor; Place(mapNote.rectTransform, LX, PY + 60f, PW, 100f);
        Title(map, "Places", RX, PY);
        var places = NewText("Places", map, "• Home\n• The Pond\n• ???", 28, TextAlignmentOptions.TopLeft);
        Place(places.rectTransform, RX, PY + 60f, PW, 300f);

        // Quests
        var quests = NewPage(contentRT, "Page_Quests");
        Title(quests, "Quests", LX, PY);
        var q = NewText("QuestList", quests, "<b>Something in the water</b>\n<size=85%>The catch has been strange lately. Find out why.</size>", 26, TextAlignmentOptions.TopLeft);
        Place(q.rectTransform, LX, PY + 60f, PW, 400f);
        Title(quests, "Notes", RX, PY);
        var notes = NewText("Notes", quests, "<i>Write down what you learn about the plague here.</i>", 26, TextAlignmentOptions.TopLeft);
        notes.color = fadedInkColor; Place(notes.rectTransform, RX, PY + 60f, PW, 400f);

        // ---- flipping page + cover (on top) ----
        flipper = NewRect("FlipPage", bookRoot);
        flipper.sizeDelta = new Vector2(BookW * 0.5f - 34f, BookH - 48f);
        var fimg2 = flipper.gameObject.AddComponent<TurningGraphic>(); fimg2.sprite = pageSprite;
        if (pageSprite == null) fimg2.color = new Color32(240, 228, 198, 255);
        fimg2.raycastTarget = false;
        PlaceFlipper();

        // The cover: one hinge at the spine with two faces. It swings by flipping its X scale
        // from 1 (lying on the right, front showing) to -1 (lying on the left, inside showing).
        cover = NewRect("Cover", bookRoot);
        cover.anchorMin = cover.anchorMax = new Vector2(0f, 0.5f);
        cover.pivot = new Vector2(0f, 0.5f);
        cover.anchoredPosition = new Vector2(BookW * 0.5f, 0f);
        cover.sizeDelta = new Vector2(BookW * 0.5f, BookH);

        var front = NewRect("Front", cover);       // the leather cover, hinge = its left edge (the spine)
        front.anchorMin = Vector2.zero; front.anchorMax = Vector2.one;
        front.offsetMin = Vector2.zero; front.offsetMax = new Vector2(0f, -8f);   // lines up with the book's leather edge
        var cimg = front.gameObject.AddComponent<TurningGraphic>(); cimg.sprite = bookCoverSprite; cimg.raycastTarget = false;
        if (bookCoverSprite == null) cimg.color = new Color32(108, 62, 40, 255);
        coverFront = front.gameObject;

        var back = NewRect("Back", cover);         // the inside: the left half of the open book (spine side -> left edge)
        back.anchorMin = Vector2.zero; back.anchorMax = Vector2.one;
        back.offsetMin = back.offsetMax = Vector2.zero;
        var bimg2 = back.gameObject.AddComponent<TurningGraphic>(); bimg2.sprite = bookOpenSprite; bimg2.raycastTarget = false;
        bimg2.uvRangeX = new Vector2(0.5f, 0f);
        if (bookOpenSprite == null) bimg2.color = new Color32(240, 228, 198, 255);
        coverBack = back.gameObject;
        coverBack.SetActive(false);

        // ---- weapon hotbar (always visible, bottom-left) ----
        var bar = NewRect("WeaponHotbar", cgo.transform);
        bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero;
        bar.anchoredPosition = new Vector2(24, 24);
        bar.sizeDelta = new Vector2(3 * 78f, 72f);
        for (int i = 0; i < Inventory.WeaponSlots; i++)
        {
            var v = NewSlot(bar, InventorySlotView.Kind.Hotbar, i, (i + 1).ToString(), 72f);
            var rt = (RectTransform)v.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(i * 78f, 0);
            rt.sizeDelta = new Vector2(72f, 72f);
            hotbar.Add(v);
        }

        // ---- toasts + drag ghost ----
        toastArea = NewRect("Toasts", cgo.transform);
        toastArea.anchorMin = toastArea.anchorMax = toastArea.pivot = new Vector2(1, 0);
        toastArea.anchoredPosition = new Vector2(-180, 40);
        toastArea.sizeDelta = new Vector2(500, 200);

        var g = NewRect("DragGhost", cgo.transform);
        g.sizeDelta = new Vector2(64, 64);
        ghost = g.gameObject.AddComponent<Image>();
        ghost.raycastTarget = false; ghost.preserveAspect = true;
        g.gameObject.SetActive(false);
    }

    // One half of the open book, hinged at the spine. Drawn with TurningGraphic (no masks), so it stays
    // correct while the book is tilted/scaled during the fly-in. The left half is the same graphic turned
    // to 180 degrees - exactly where the cover's inside lands, so opening has no pop.
    RectTransform HalfSpread(string name, Transform parent, bool left)
    {
        var half = NewRect(name, parent);
        half.anchorMin = half.anchorMax = new Vector2(0f, 0.5f);
        half.pivot = new Vector2(0f, 0.5f);
        half.anchoredPosition = new Vector2(BookW * 0.5f, 0f);
        half.sizeDelta = new Vector2(BookW * 0.5f, BookH);
        var g = half.gameObject.AddComponent<TurningGraphic>();
        g.sprite = bookOpenSprite; g.raycastTarget = false;
        g.uvRangeX = left ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 1f);
        g.angle = left ? 180f : 0f;
        if (bookOpenSprite == null) g.color = new Color32(240, 228, 198, 255);
        return half;
    }

    RectTransform NewPage(Transform parent, string name)
    {
        var p = NewRect(name, parent); Stretch(p);
        pages.Add(p);
        return p;
    }

    void Title(Transform parent, string text, float x, float y)
    {
        var t = NewText("Title_" + text, parent, text, 38, TextAlignmentOptions.Left);
        t.fontStyle = FontStyles.Bold;
        Place(t.rectTransform, x, y, 424f, 48f);
    }

    InventorySlotView NewSlot(Transform parent, InventorySlotView.Kind kind, int index, string label, float size)
    {
        var rt = NewRect(kind + "Slot" + index, parent);
        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = slotSprite; bg.type = slotSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        if (slotSprite == null) bg.color = new Color32(218, 202, 166, 255);

        var iconRT = NewRect("Icon", rt); Stretch(iconRT, size * 0.12f);
        var icon = iconRT.gameObject.AddComponent<Image>();
        icon.preserveAspect = true; icon.raycastTarget = false;

        var count = NewText("Count", rt, "", 22, TextAlignmentOptions.BottomRight);
        Stretch(count.rectTransform, 4f);

        TMP_Text lab = null;
        if (!string.IsNullOrEmpty(label))
        {
            lab = NewText("Label", rt, label, 20, TextAlignmentOptions.Center);
            lab.color = fadedInkColor;
            Stretch(lab.rectTransform);
        }

        var v = rt.gameObject.AddComponent<InventorySlotView>();
        v.kind = kind; v.index = index; v.background = bg; v.icon = icon; v.countText = count; v.labelText = lab; v.owner = this;
        return v;
    }

    TMP_Text NewText(string name, Transform parent, string text, float size, TextAlignmentOptions align)
    {
        var rt = NewRect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text; t.fontSize = size; t.alignment = align; t.color = inkColor;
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

    static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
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
