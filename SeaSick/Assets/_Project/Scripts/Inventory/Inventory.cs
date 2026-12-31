using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[Serializable]
public class ItemStack
{
    public ItemData item;
    public int count;
    public ItemStack(ItemData item, int count) { this.item = item; this.count = count; }
    public bool IsEmpty => item == null || count <= 0;
}

// The player's backpack + equipment. Put it on the Player.
//   inventory.Add(item, 3)      -> returns how many didn't fit
//   inventory.Remove(item, 1)
//   inventory.Count(item)
[DefaultExecutionOrder(-50)]   // ready before the UI and pickups
public class Inventory : MonoBehaviour
{
    public const int WeaponSlots = 3;

    [Min(1)] public int size = 24;
    [Tooltip("Given to the player when the game starts (handy for testing).")]
    public List<ItemStack> startingItems = new List<ItemStack>();

    [Header("Events")]
    public UnityEvent onChanged;
    public UnityEvent<ItemData, int> onItemAdded;     // item, amount
    public UnityEvent<ItemData> onItemUsed;           // consumables
    public UnityEvent<ItemData> onWeaponChanged;      // new active weapon (can be null = fists)

    // NonSerialized: Unity must not save/restore these between script reloads (that left the backpack empty).
    [NonSerialized] ItemStack[] slotArray;
    ItemStack[] slots
    {
        get
        {
            int n = Mathf.Max(1, size);
            if (slotArray == null || slotArray.Length == 0) slotArray = new ItemStack[n];
            else if (slotArray.Length != n) System.Array.Resize(ref slotArray, n);
            return slotArray;
        }
    }
    [NonSerialized] ItemData[] weaponArray;
    ItemData[] weapons => (weaponArray != null && weaponArray.Length == WeaponSlots) ? weaponArray : (weaponArray = new ItemData[WeaponSlots]);
    [NonSerialized] ItemData head, body;
    int activeWeapon;

    public int ActiveWeaponIndex => activeWeapon;
    public ItemData ActiveWeapon => weapons[activeWeapon];
    public int SlotCount => slots.Length;
    public int TotalDefense => (head ? head.defense : 0) + (body ? body.defense : 0);
    public int TotalPlagueResist => (head ? head.plagueResist : 0) + (body ? body.plagueResist : 0);

    void Awake()
    {
        foreach (var s in startingItems)
            if (s != null && s.item != null) Add(s.item, Mathf.Max(1, s.count), announce: false);
    }

    // ---------------- backpack ----------------

    public ItemStack GetSlot(int i) => (i >= 0 && i < slots.Length) ? slots[i] : null;

    public int Add(ItemData item, int amount = 1, bool announce = true)
    {
        if (item == null || amount <= 0) return amount;
        int start = amount;
        int limit = item.StackLimit;

        for (int i = 0; i < slots.Length && amount > 0; i++)       // top up existing stacks
        {
            var s = slots[i];
            if (s == null || s.IsEmpty || s.item != item || s.count >= limit) continue;
            int put = Mathf.Min(limit - s.count, amount);
            s.count += put; amount -= put;
        }
        for (int i = 0; i < slots.Length && amount > 0; i++)       // then empty slots
        {
            if (slots[i] != null && !slots[i].IsEmpty) continue;
            int put = Mathf.Min(limit, amount);
            slots[i] = new ItemStack(item, put); amount -= put;
        }

        int added = start - amount;
        if (added > 0)
        {
            if (announce) onItemAdded?.Invoke(item, added);
            Changed();
        }
        return amount;
    }

    public bool Remove(ItemData item, int amount = 1)
    {
        if (Count(item) < amount) return false;
        for (int i = slots.Length - 1; i >= 0 && amount > 0; i--)
        {
            var s = slots[i];
            if (s == null || s.item != item) continue;
            int take = Mathf.Min(s.count, amount);
            s.count -= take; amount -= take;
            if (s.count <= 0) slots[i] = null;
        }
        Changed();
        return true;
    }

    public int Count(ItemData item)
    {
        int n = 0;
        foreach (var s in slots) if (s != null && s.item == item) n += s.count;
        return n;
    }

    public bool Has(ItemData item, int amount = 1) => Count(item) >= amount;

    public bool HasRoomFor(ItemData item)
    {
        foreach (var s in slots)
            if (s == null || s.IsEmpty || (s.item == item && s.count < item.StackLimit)) return true;
        return false;
    }

    // Drag one slot onto another: merge if same item, otherwise swap.
    public void MoveSlot(int from, int to)
    {
        if (from == to || GetSlot(from) == null && GetSlot(to) == null) { return; }
        var a = slots[from]; var b = slots[to];
        if (a != null && b != null && a.item == b.item && b.count < b.item.StackLimit)
        {
            int put = Mathf.Min(b.item.StackLimit - b.count, a.count);
            b.count += put; a.count -= put;
            if (a.count <= 0) slots[from] = null;
        }
        else { slots[from] = b; slots[to] = a; }
        Changed();
    }

    public ItemStack TakeFromSlot(int i, int amount)
    {
        var s = GetSlot(i);
        if (s == null || s.IsEmpty) return null;
        int take = Mathf.Min(amount, s.count);
        s.count -= take;
        if (s.count <= 0) slots[i] = null;
        Changed();
        return new ItemStack(s.item, take);
    }

    // Click: equip equipment, use consumables.
    public void UseSlot(int i)
    {
        var s = GetSlot(i);
        if (s == null || s.IsEmpty) return;
        if (s.item.IsEquipment) { EquipFromSlot(i, null); return; }
        if (s.item.type == ItemType.Consumable)
        {
            var item = s.item;
            TakeFromSlot(i, 1);
            onItemUsed?.Invoke(item);
        }
    }

    // ---------------- equipment ----------------

    public ItemData GetEquipped(EquipSlot slot)
    {
        switch (slot)
        {
            case EquipSlot.Head: return head;
            case EquipSlot.Body: return body;
            default: return weapons[(int)slot];
        }
    }

    void SetEquipped(EquipSlot slot, ItemData item)
    {
        switch (slot)
        {
            case EquipSlot.Head: head = item; break;
            case EquipSlot.Body: body = item; break;
            default:
                weapons[(int)slot] = item;
                if ((int)slot == activeWeapon) onWeaponChanged?.Invoke(item);
                break;
        }
    }

    // Equip the item in backpack slot i. target = which equip slot (null = pick automatically).
    public bool EquipFromSlot(int i, EquipSlot? target)
    {
        var s = GetSlot(i);
        if (s == null || s.IsEmpty || !s.item.IsEquipment) return false;

        EquipSlot slot;
        if (target.HasValue) slot = target.Value;
        else if (s.item.type == ItemType.Head) slot = EquipSlot.Head;
        else if (s.item.type == ItemType.Body) slot = EquipSlot.Body;
        else slot = FirstEmptyWeaponSlot();

        if (!s.item.FitsSlot(slot)) return false;

        var old = GetEquipped(slot);
        SetEquipped(slot, s.item);
        slots[i] = old != null ? new ItemStack(old, 1) : null;   // old item takes its place
        Changed();
        return true;
    }

    public bool Unequip(EquipSlot slot, int toBackpackSlot = -1)
    {
        var item = GetEquipped(slot);
        if (item == null) return false;

        if (toBackpackSlot >= 0 && toBackpackSlot < slots.Length)
        {
            var there = slots[toBackpackSlot];
            if (there != null && !there.IsEmpty)
            {
                if (!there.item.FitsSlot(slot)) return false;   // can't swap a fish into a weapon slot
                SetEquipped(slot, there.item);
            }
            else SetEquipped(slot, null);
            slots[toBackpackSlot] = new ItemStack(item, 1);
            Changed();
            return true;
        }

        if (!HasRoomFor(item)) return false;
        SetEquipped(slot, null);
        Add(item, 1, announce: false);
        Changed();
        return true;
    }

    // Removes an equipped item without putting it in the backpack (used for dropping on the ground).
    public ItemData TakeEquipped(EquipSlot slot)
    {
        var item = GetEquipped(slot);
        if (item == null) return null;
        SetEquipped(slot, null);
        Changed();
        return item;
    }

    public void SwapEquipSlots(EquipSlot a, EquipSlot b)
    {
        var ia = GetEquipped(a); var ib = GetEquipped(b);
        if ((ib != null && !ib.FitsSlot(a)) || (ia != null && !ia.FitsSlot(b))) return;
        SetEquipped(a, ib); SetEquipped(b, ia);
        Changed();
    }

    EquipSlot FirstEmptyWeaponSlot()
    {
        for (int i = 0; i < WeaponSlots; i++) if (weapons[i] == null) return (EquipSlot)i;
        return (EquipSlot)activeWeapon;
    }

    public void SetActiveWeapon(int index)
    {
        activeWeapon = Mathf.Clamp(index, 0, WeaponSlots - 1);
        onWeaponChanged?.Invoke(ActiveWeapon);
        Changed();
    }

    public void CycleWeapon() => SetActiveWeapon((activeWeapon + 1) % WeaponSlots);

    void Changed() => onChanged?.Invoke();
}
