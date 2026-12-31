using System.Collections.Generic;
using UnityEngine;

// One crafting recipe. Make one: right-click in the Project panel > Create > Sea Sick > Crafting Recipe,
// then drag it into the Journal's Recipes list.
[CreateAssetMenu(menuName = "Sea Sick/Crafting Recipe", fileName = "NewRecipe")]
public class CraftingRecipe : ScriptableObject
{
    public ItemData output;
    [Min(1)] public int outputCount = 1;
    public List<ItemStack> ingredients = new List<ItemStack>();

    public bool CanCraft(Inventory inv)
    {
        if (inv == null || output == null) return false;
        foreach (var i in ingredients)
            if (i.item != null && !inv.Has(i.item, Mathf.Max(1, i.count))) return false;
        return inv.HasRoomFor(output);
    }

    public bool Craft(Inventory inv)
    {
        if (!CanCraft(inv)) return false;
        foreach (var i in ingredients)
            if (i.item != null) inv.Remove(i.item, Mathf.Max(1, i.count));
        inv.Add(output, outputCount);
        return true;
    }
}
