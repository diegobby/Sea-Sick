#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Sea Sick > Create Journal (Book Menu)
//  - sets up the placeholder book art (Assets/_Project/Art/UI/Journal) as crisp pixel sprites
//  - builds the book menu into the scene (move it / re-skin it like any UI)
//  - makes a few sample crafting recipes
//  - turns off the old InventoryUI window (the journal replaces it)
// Run "Sea Sick > Create Inventory Setup" first so the player has an Inventory and items exist.
public static class JournalSetupMenu
{
    const string ArtFolder = "Assets/_Project/Art/UI/Journal";
    const string RecipeFolder = "Assets/_Project/Items/Recipes";

    [MenuItem("Sea Sick/Create Journal (Book Menu)")]
    static void Create()
    {
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        var inv = Object.FindAnyObjectByType<Inventory>();
        if (player == null || inv == null)
        {
            EditorUtility.DisplayDialog("Journal", "Run 'Sea Sick > Create Inventory Setup' first (the player needs an Inventory).", "OK");
            return;
        }

        FixArtImport();

        var journal = Object.FindAnyObjectByType<JournalUI>();
        if (journal != null && journal.HasBuiltUI &&
            !EditorUtility.DisplayDialog("Journal", "Rebuild the journal? This resets any layout/art changes you made to it.", "Rebuild", "Cancel"))
            return;

        if (journal == null)
        {
            var go = new GameObject("Journal");
            Undo.RegisterCreatedObjectUndo(go, "Journal");
            journal = go.AddComponent<JournalUI>();
        }

        journal.inventory = inv;
        journal.player = player;
        journal.bookOpenSprite = Art("book_open");
        journal.bookCoverSprite = Art("book_cover");
        journal.pageSprite = Art("page");
        journal.bookIconSprite = Art("book_icon");
        journal.slotSprite = Art("slot");
        journal.ribbonSprite = Art("ribbon");
        journal.tabIcons = new[] { Art("icon_bag"), Art("icon_craft"), Art("icon_sword"), Art("icon_map"), Art("icon_quest") };
        if (journal.recipes == null || journal.recipes.Count == 0) journal.recipes = MakeRecipes();

        journal.BuildForEditing();
        var canvas = journal.GetComponentInChildren<Canvas>(true);
        if (canvas != null) Undo.RegisterCreatedObjectUndo(canvas.gameObject, "Journal UI");
        EditorUtility.SetDirty(journal);

        // the journal replaces the old inventory window
        var oldUI = Object.FindAnyObjectByType<InventoryUI>();
        if (oldUI != null)
        {
            Undo.RecordObject(oldUI.gameObject, "Disable InventoryUI");
            oldUI.gameObject.SetActive(false);
        }

        EditorSceneManager.MarkSceneDirty(journal.gameObject.scene);
        Selection.activeObject = journal;
        EditorUtility.DisplayDialog("Journal",
            "Done!\n\nThe book is in the scene under Journal > JournalCanvas (shown open while editing, hidden on Play).\n" +
            "The old InventoryUI object was turned off.\n\nPress Play, then Tab (or click the book bottom-right).\nQ / E or the ribbons flip pages.\n\nSave the scene (Ctrl+S).",
            "OK");
    }

    static Sprite Art(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtFolder}/{name}.png");

    // Pixel-perfect import for the journal art: Sprite, Point filter, no compression,
    // PPU 25 so a 4px border = 16 UI pixels, and 9-slice borders on the slot.
    static void FixArtImport()
    {
        if (!AssetDatabase.IsValidFolder(ArtFolder))
        {
            EditorUtility.DisplayDialog("Journal",
                $"Couldn't find {ArtFolder}.\n\nCopy the Art/Journal folder from the zip to Assets/_Project/Art/UI/Journal, then run this again.\n(Continuing with plain colors.)",
                "OK");
            return;
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.spritePixelsPerUnit = 25;
            string file = Path.GetFileNameWithoutExtension(path);
            ti.spriteBorder = file == "slot" ? new Vector4(4, 4, 4, 4) : Vector4.zero;
            ti.SaveAndReimport();
        }
    }

    static List<CraftingRecipe> MakeRecipes()
    {
        var list = new List<CraftingRecipe>();
        var kelp = FindItem("kelp");
        var snack = FindItem("seaweed_snack");
        var helm = FindItem("barnacle_helm");
        var minnow = FindItem("fish_minnow");
        var bait = FindOrMakeBait();

        if (kelp && snack) list.Add(Recipe("Recipe_SeaweedSnack", snack, 1, (kelp, 3)));
        if (minnow && bait) list.Add(Recipe("Recipe_Bait", bait, 3, (minnow, 1)));
        if (kelp && helm) list.Add(Recipe("Recipe_BarnacleHelm", helm, 1, (kelp, 5), (minnow, 2)));
        AssetDatabase.SaveAssets();
        return list;
    }

    static CraftingRecipe Recipe(string file, ItemData output, int count, params (ItemData item, int count)[] ingredients)
    {
        Ensure(RecipeFolder);
        string path = $"{RecipeFolder}/{file}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<CraftingRecipe>(path);
        if (existing != null) return existing;
        var r = ScriptableObject.CreateInstance<CraftingRecipe>();
        r.output = output; r.outputCount = count;
        foreach (var i in ingredients) if (i.item != null) r.ingredients.Add(new ItemStack(i.item, i.count));
        AssetDatabase.CreateAsset(r, path);
        return r;
    }

    static ItemData FindOrMakeBait()
    {
        var bait = FindItem("bait");
        if (bait != null) return bait;
        Ensure("Assets/_Project/Items/Materials");
        bait = ScriptableObject.CreateInstance<ItemData>();
        bait.id = "bait"; bait.displayName = "Bait"; bait.type = ItemType.Material;
        bait.description = "Fish like it. You don't want to know what's in it.";
        bait.maxStack = 99; bait.sellValue = 3;
        AssetDatabase.CreateAsset(bait, "Assets/_Project/Items/Materials/Bait.asset");
        return bait;
    }

    static ItemData FindItem(string id)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:ItemData"))
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null && item.id == id) return item;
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
