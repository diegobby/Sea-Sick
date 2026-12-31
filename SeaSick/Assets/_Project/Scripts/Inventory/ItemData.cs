using UnityEngine;

public enum ItemType { Weapon, Head, Body, Fish, Material, Consumable, Key }
public enum WeaponType { Fists, Slash, Smash, Thrust }
public enum EquipSlot { Weapon1, Weapon2, Weapon3, Head, Body }

// One kind of item. Make one: right-click in the Project panel > Create > Sea Sick > Item
[CreateAssetMenu(menuName = "Sea Sick/Item", fileName = "NewItem")]
public class ItemData : ScriptableObject
{
    [Tooltip("Unique name used by saves and code. Filled from the file name if left empty.")]
    public string id;
    public string displayName = "New Item";
    [TextArea(2, 5)] public string description;
    [Tooltip("32x32 icon, PPU 32. Also used for the item lying on the ground.")]
    public Sprite icon;
    public ItemType type = ItemType.Material;

    [Tooltip("How many fit in one slot. Equipment is always 1.")]
    public int maxStack = 99;
    public int sellValue = 1;

    [Header("Weapon")]
    public WeaponType weaponType = WeaponType.Fists;
    public int damage;

    [Header("Armor")]
    public int defense;
    [Tooltip("Percent. Slows down plague sickness.")]
    public int plagueResist;

    [Header("Consumable")]
    public int heal;

    public bool IsEquipment => type == ItemType.Weapon || type == ItemType.Head || type == ItemType.Body;
    public int StackLimit => IsEquipment ? 1 : Mathf.Max(1, maxStack);

    public bool FitsSlot(EquipSlot slot)
    {
        switch (slot)
        {
            case EquipSlot.Head: return type == ItemType.Head;
            case EquipSlot.Body: return type == ItemType.Body;
            default: return type == ItemType.Weapon;
        }
    }

    void OnValidate()
    {
        if (string.IsNullOrEmpty(id)) id = name.ToLowerInvariant().Replace(' ', '_');
        if (IsEquipment) maxStack = 1;
    }
}
