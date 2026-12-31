#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Sea Sick > Create Health Setup
//  - adds Health + PlayerHealth to the Player (100 HP)
//  - builds the health bar (top-left) into the scene so you can re-skin it
//  - drops a test Sea Urchin (hurts on touch) and a Lantern checkpoint next to the player
public static class HealthSetupMenu
{
    const string ArtFolder = "Assets/_Project/Art/Placeholders";

    [MenuItem("Sea Sick/Create Health Setup")]
    static void Create()
    {
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        if (player == null)
        {
            EditorUtility.DisplayDialog("Health setup", "Couldn't find the Player (PlayerMovement) in this scene.", "OK");
            return;
        }

        // ---------- player ----------
        var health = player.GetComponent<Health>();
        if (health == null) health = Undo.AddComponent<Health>(player.gameObject);
        health.maxHealth = 100f;
        health.hurtSound = "player_hurt";
        health.deathSound = "player_death";
        var sr = player.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) health.flashRenderers = new[] { sr };
        EditorUtility.SetDirty(health);

        var ph = player.GetComponent<PlayerHealth>();
        if (ph == null) ph = Undo.AddComponent<PlayerHealth>(player.gameObject);
        ph.inventory = player.GetComponent<Inventory>();
        EditorUtility.SetDirty(ph);

        // ---------- HUD ----------
        var hud = Object.FindAnyObjectByType<HealthHUD>();
        if (hud == null)
        {
            var go = new GameObject("HealthHUD");
            Undo.RegisterCreatedObjectUndo(go, "Health HUD");
            hud = go.AddComponent<HealthHUD>();
        }
        hud.health = health;
        hud.BuildForEditing();
        EditorUtility.SetDirty(hud);

        // ---------- test props ----------
        var urchinSprite = MakeSprite("urchin", UrchinPixels(), 16, 16);
        var lanternSprite = MakeSprite("lantern", LanternPixels(), 16, 24);
        Vector3 p = player.transform.position;

        if (Object.FindAnyObjectByType<DamageZone>() == null)
        {
            var u = new GameObject("SeaUrchin (test hazard)");
            Undo.RegisterCreatedObjectUndo(u, "Urchin");
            u.transform.position = p + new Vector3(2.5f, 1.5f, 0);
            var usr = u.AddComponent<SpriteRenderer>(); usr.sprite = urchinSprite; usr.sortingOrder = 50;
            var col = u.AddComponent<CircleCollider2D>(); col.isTrigger = true; col.radius = 0.4f; col.offset = new Vector2(0, 0.5f);
            var dz = u.AddComponent<DamageZone>(); dz.damage = 15f; dz.knockback = 7f;
        }

        if (Object.FindAnyObjectByType<Lantern>() == null)
        {
            var l = new GameObject("Lantern (checkpoint)");
            Undo.RegisterCreatedObjectUndo(l, "Lantern");
            l.transform.position = p + new Vector3(-2.5f, 1.5f, 0);
            var lsr = l.AddComponent<SpriteRenderer>(); lsr.sprite = lanternSprite; lsr.sortingOrder = 50;
            var col = l.AddComponent<BoxCollider2D>(); col.isTrigger = true; col.size = new Vector2(1.6f, 1.6f); col.offset = new Vector2(0, 0.6f);
            var lan = l.AddComponent<Lantern>(); lan.spriteRenderer = lsr;
        }

        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        EditorUtility.DisplayDialog("Health setup",
            "Done!\n\nPlayer: 100 health, armor from your gear, snacks heal.\nHealth bar: HealthHUD > HealthCanvas (top-left).\n\n" +
            "Test: walk into the purple Sea Urchin to take damage. Stand at the Lantern and press E to set your respawn point.\n" +
            "Die and you'll wake up at the last lantern.\n\nSave the scene (Ctrl+S).", "OK");
    }

    // ---------- placeholder pixel art ----------
    static Sprite MakeSprite(string name, Color32[] pixels, int w, int h)
    {
        Ensure(ArtFolder);
        string path = $"{ArtFolder}/{name}.png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 16;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.spritePivot = new Vector2(0.5f, 0f);
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            ti.SetTextureSettings(settings);
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Color32[] FromRows(string[] rows, int w, int h, System.Func<char, Color32> map)
    {
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = (y < rows.Length && x < rows[y].Length) ? rows[y][x] : '.';
                px[(h - 1 - y) * w + x] = map(c);   // rows are written top to bottom
            }
        return px;
    }

    static Color32[] UrchinPixels()
    {
        string[] r =
        {
            "................",
            ".......O........",
            "...O...O...O....",
            "....O..O..O.....",
            ".....OOOOO......",
            "..O.OPPPPPO.O...",
            "...OPPLPPPPO....",
            "OOOOPLPPPPPOOOO.",
            "...OPPPPPPDO....",
            "..O.OPPPPDO.O...",
            ".....ODDDO......",
            "....O..O..O.....",
            "...O...O...O....",
            ".......O........",
            "................",
            "................",
        };
        return FromRows(r, 16, 16, c =>
            c == 'O' ? new Color32(28, 24, 40, 255) :
            c == 'P' ? new Color32(126, 72, 160, 255) :
            c == 'L' ? new Color32(186, 130, 214, 255) :
            c == 'D' ? new Color32(80, 44, 110, 255) : new Color32(0, 0, 0, 0));
    }

    static Color32[] LanternPixels()
    {
        string[] r =
        {
            "......OOOO......",
            ".....O....O.....",
            "......OOOO......",
            ".....OMMMMO.....",
            "....OMWWWWMO....",
            "....OMWYYWMO....",
            "....OMWYYWMO....",
            "....OMWWWWMO....",
            ".....OMMMMO.....",
            "......OOOO......",
            ".......OO.......",
            ".......BB.......",
            ".......BB.......",
            ".......BB.......",
            ".......BB.......",
            ".......BB.......",
            ".......BB.......",
            ".......BB.......",
            ".......BB.......",
            ".......BB.......",
            "......OBBO......",
            ".....OBBBBO.....",
            "....OOOOOOOO....",
            "................",
        };
        return FromRows(r, 16, 24, c =>
            c == 'O' ? new Color32(28, 24, 40, 255) :
            c == 'M' ? new Color32(90, 96, 112, 255) :
            c == 'W' ? new Color32(250, 240, 210, 255) :
            c == 'Y' ? new Color32(255, 200, 80, 255) :
            c == 'B' ? new Color32(110, 72, 48, 255) : new Color32(0, 0, 0, 0));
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
