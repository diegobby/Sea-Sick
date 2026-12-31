#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Sea Sick > Create Inventory Setup
//  - makes starter items in Assets/_Project/Items (Swordfish, Bass Knuckles, armor, fish, kelp...)
//    and uses your Aseprite icons if it can find them by name
//  - adds an Inventory to the Player (with the weapons as starting items for testing)
//  - adds the InventoryUI object to the scene
//  - hooks fishing up so catches give fish items
//  - drops a couple of test pickups next to the player
public static class InventorySetupMenu
{
    const string Root = "Assets/_Project/Items";

    [MenuItem("Sea Sick/Create Inventory Setup")]
    static void Create()
    {
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        if (player == null)
        {
            EditorUtility.DisplayDialog("Inventory setup", "Couldn't find the Player (PlayerMovement) in this scene.", "OK");
            return;
        }

        // ---------- items ----------
        var swordfish = Item("Weapons", "Swordfish", ItemType.Weapon, "A sword with a fish's bill for a blade.",
                             i => { i.weaponType = WeaponType.Slash; i.damage = 14; i.sellValue = 120; }, "swordfish");
        var knuckles = Item("Weapons", "Bass Knuckles", ItemType.Weapon, "Bone and metal rings wrapped in fish scales.",
                            i => { i.weaponType = WeaponType.Fists; i.damage = 10; i.sellValue = 80; }, "bassknuckles", "knuckles");
        var hammer = Item("Weapons", "Hammerhead", ItemType.Weapon, "Heavy. Slow. Very convincing.",
                          i => { i.weaponType = WeaponType.Smash; i.damage = 18; i.sellValue = 150; }, "hammerhead");
        var helm = Item("Armor", "Barnacle Helm", ItemType.Head, "Crusty, but it stops a hit.",
                        i => { i.defense = 2; i.plagueResist = 5; i.sellValue = 60; }, "barnacle", "helm");
        var coat = Item("Armor", "Oilskin Coat", ItemType.Body, "Keeps the rain and the rot out.",
                        i => { i.defense = 3; i.plagueResist = 10; i.sellValue = 90; }, "oilskin", "coat");
        var kelp = Item("Materials", "Kelp", ItemType.Material, "Slimy. Useful for crafting.",
                        i => { i.maxStack = 99; i.sellValue = 2; }, "kelp");
        var snack = Item("Consumables", "Seaweed Snack", ItemType.Consumable, "Restores a little health.",
                         i => { i.maxStack = 20; i.heal = 10; i.sellValue = 5; }, "seaweed", "snack");

        // fish items, one per fish in the fishing settings (or the default list)
        var fishNames = new List<string> { "Minnow", "Lanternfish", "Archerfish", "Pike", "Swordfish", "Sawfish", "Hammerhead", "Anglerfish" };
        var fishingCtrl = Object.FindAnyObjectByType<FishingController>();
        var settings = AssetDatabase.FindAssets("t:FishingSettings");
        if (settings.Length > 0)
        {
            var fs = AssetDatabase.LoadAssetAtPath<FishingSettings>(AssetDatabase.GUIDToAssetPath(settings[0]));
            if (fs != null && fs.fish != null && fs.fish.Length > 0)
            {
                fishNames.Clear();
                foreach (var f in fs.fish) if (f != null && !string.IsNullOrEmpty(f.name)) fishNames.Add(f.name);
            }
        }
        var fishItems = new Dictionary<string, ItemData>();
        foreach (var n in fishNames)
            fishItems[n] = Item("Fish", n, ItemType.Fish, $"A fresh {n.ToLower()}.",
                                i => { i.maxStack = 20; i.sellValue = 10; i.id = "fish_" + n.ToLower().Replace(' ', '_'); },
                                "fish_" + n.ToLower(), n.ToLower() + "_fish");
        AssetDatabase.SaveAssets();

        // ---------- inventory on the player ----------
        var inv = player.GetComponent<Inventory>();
        if (inv == null) inv = Undo.AddComponent<Inventory>(player.gameObject);
        Undo.RecordObject(inv, "Inventory starting items");
        inv.startingItems = new List<ItemStack>
        {
            new ItemStack(swordfish, 1), new ItemStack(knuckles, 1), new ItemStack(hammer, 1),
            new ItemStack(helm, 1), new ItemStack(coat, 1), new ItemStack(snack, 3)
        };
        EditorUtility.SetDirty(inv);

        // ---------- UI ----------
        var ui = Object.FindAnyObjectByType<InventoryUI>();
        if (ui == null)
        {
            var go = new GameObject("InventoryUI");
            Undo.RegisterCreatedObjectUndo(go, "Inventory UI");
            ui = go.AddComponent<InventoryUI>();
        }
        ui.inventory = inv;
        ui.player = player;
        if (!ui.HasBuiltUI) BuildUI(ui);
        EditorUtility.SetDirty(ui);

        // ---------- fishing gives fish ----------
        if (fishingCtrl != null)
        {
            var link = fishingCtrl.GetComponent<FishCatchToItem>();
            if (link == null) link = Undo.AddComponent<FishCatchToItem>(fishingCtrl.gameObject);
            link.fishing = fishingCtrl;
            link.inventory = inv;
            link.rewards = new List<FishCatchToItem.FishReward>();
            foreach (var kv in fishItems) link.rewards.Add(new FishCatchToItem.FishReward { fishName = kv.Key, item = kv.Value });
            EditorUtility.SetDirty(link);
        }

        // ---------- test pickups ----------
        Vector3 p = player.transform.position;
        DropTest(kelp, 3, p + new Vector3(1.5f, -1f, 0));
        if (fishItems.TryGetValue(fishNames[0], out var firstFish)) DropTest(firstFish, 1, p + new Vector3(-1.5f, -1f, 0));

        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        EditorUtility.DisplayDialog("Inventory setup",
            "Done!\n\nItems: Assets/_Project/Items\nThe inventory window is now in the scene under InventoryUI > InventoryCanvas - move, resize and re-skin it.\nPress Play, then Tab or I to open it.\n" +
            "Walk over the test pickups next to the player to collect them.\n\nSave the scene (Ctrl+S).", "OK");
    }

    [MenuItem("Sea Sick/Build Inventory UI In Scene")]
    static void BuildFromMenu()
    {
        var ui = Object.FindAnyObjectByType<InventoryUI>();
        if (ui == null)
        {
            EditorUtility.DisplayDialog("Inventory UI", "Run 'Sea Sick > Create Inventory Setup' first.", "OK");
            return;
        }
        if (ui.HasBuiltUI && !EditorUtility.DisplayDialog("Inventory UI",
                "This replaces the current InventoryCanvas (and any layout/art changes you made to it). Continue?",
                "Rebuild", "Cancel")) return;
        BuildUI(ui);
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        Selection.activeObject = ui;
    }

    static void BuildUI(InventoryUI ui)
    {
        ui.BuildForEditing();
        var canvas = ui.GetComponentInChildren<Canvas>(true);
        if (canvas != null) Undo.RegisterCreatedObjectUndo(canvas.gameObject, "Build Inventory UI");
        EditorUtility.SetDirty(ui);
    }

    static void DropTest(ItemData item, int count, Vector3 pos)
    {
        var go = new GameObject("Pickup_" + item.displayName);
        go.transform.position = pos;
        Undo.RegisterCreatedObjectUndo(go, "Test pickup");
        var pick = go.AddComponent<ItemPickup>();
        pick.item = item; pick.count = count;
        if (item.icon != null) go.GetComponent<SpriteRenderer>().sprite = item.icon;
        go.GetComponent<SpriteRenderer>().sortingOrder = 50;
    }

    // Creates the item asset if it doesn't exist yet (never overwrites your edits).
    static ItemData Item(string folder, string displayName, ItemType type, string description,
                         System.Action<ItemData> setup, params string[] iconSearch)
    {
        string dir = Root + "/" + folder;
        Ensure(dir);
        string fileName = displayName.Replace(" ", "");
        if (type == ItemType.Fish) fileName = "Fish_" + fileName;
        string path = $"{dir}/{fileName}.asset";

        var existing = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (existing != null) return existing;

        var item = ScriptableObject.CreateInstance<ItemData>();
        item.displayName = displayName;
        item.description = description;
        item.type = type;
        item.id = displayName.ToLowerInvariant().Replace(' ', '_');
        setup?.Invoke(item);
        if (item.IsEquipment) item.maxStack = 1;
        item.icon = FindIcon(iconSearch);
        AssetDatabase.CreateAsset(item, path);
        return item;
    }

    static Sprite FindIcon(string[] searches)
    {
        foreach (var s in searches)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Replace("-", "").Replace("_", "").Replace(" ", "");
                if (!file.Contains(s.ToLowerInvariant().Replace("_", "").Replace(" ", ""))) continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null) return sprite;
            }
        }
        return null;
    }

    static void Ensure(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        Ensure(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
#endif
