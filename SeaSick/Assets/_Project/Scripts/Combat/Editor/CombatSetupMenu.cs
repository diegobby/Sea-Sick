#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

// Adds the menu item  Sea Sick > Create Combat Setup
// Adds PlayerCombat to the Player, builds the combo UI, creates the settings asset,
// and drops a training dummy next to the player. Must live in a folder named "Editor".
public static class CombatSetupMenu
{
    const string SettingsPath = "Assets/_Project/CombatSettings.asset";

    [MenuItem("Sea Sick/Create Combat Setup")]
    static void Create()
    {
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        if (!player)
        {
            EditorUtility.DisplayDialog("Combat setup", "No Player with PlayerMovement found in this scene.", "OK");
            return;
        }

        var settings = FindOrCreateSettings();

        // ---------- UI ----------
        var oldCanvas = GameObject.Find("CombatCanvas");
        if (oldCanvas) Undo.DestroyObjectImmediate(oldCanvas);

        var canvasGO = new GameObject("CombatCanvas", typeof(RectTransform));
        canvasGO.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var comboUI = canvasGO.AddComponent<ComboUI>();

        var hits = NewText("HitsText", canvasGO.transform, 54, true);
        var hrt = (RectTransform)hits.transform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(1f, 0.6f);
        hrt.pivot = new Vector2(1f, 0.5f);
        hrt.sizeDelta = new Vector2(500, 160);
        hrt.anchoredPosition = new Vector2(-80, 0);
        hits.alignment = TextAlignmentOptions.Right;

        var cue = NewText("CueText", canvasGO.transform, 64, true);
        var crt = (RectTransform)cue.transform;
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.68f);
        crt.sizeDelta = new Vector2(700, 120);
        crt.anchoredPosition = Vector2.zero;

        var uso = new SerializedObject(comboUI);
        Set(uso, "hitsText", hits);
        Set(uso, "cueText", cue);
        uso.ApplyModifiedPropertiesWithoutUndo();

        // ---------- player ----------
        var combat = player.GetComponent<PlayerCombat>();
        if (!combat) combat = Undo.AddComponent<PlayerCombat>(player.gameObject);
        var pso = new SerializedObject(combat);
        Set(pso, "settings", settings);
        Set(pso, "ui", comboUI);
        pso.ApplyModifiedProperties();

        // ---------- dummy ----------
        GameObject dummyGO = null;
        if (!Object.FindAnyObjectByType<TrainingDummy>())
        {
            var sprite = PrepareDummySprite();
            dummyGO = new GameObject("TrainingDummy");
            dummyGO.transform.position = player.transform.position + new Vector3(2f, 0f, 0f);

            var feet = dummyGO.AddComponent<BoxCollider2D>();          // solid, at the base
            feet.size = new Vector2(0.6f, 0.3f);
            feet.offset = new Vector2(0f, 0.15f);

            var hurt = dummyGO.AddComponent<BoxCollider2D>();          // trigger, body (what attacks hit)
            hurt.isTrigger = true;
            hurt.size = new Vector2(0.8f, 1.6f);
            hurt.offset = new Vector2(0f, 0.8f);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(dummyGO.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            var playerSR = player.GetComponent<SpriteRenderer>();
            if (playerSR) sr.sortingLayerID = playerSR.sortingLayerID;

            var dummy = dummyGO.AddComponent<TrainingDummy>();
            var dso = new SerializedObject(dummy);
            Set(dso, "spriteRenderer", sr);
            dso.ApplyModifiedPropertiesWithoutUndo();
            Undo.RegisterCreatedObjectUndo(dummyGO, "Create Combat Setup");
        }

        Undo.RegisterCreatedObjectUndo(canvasGO, "Create Combat Setup");
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Selection.activeGameObject = player.gameObject;

        EditorUtility.DisplayDialog("Combat setup",
            "Combat setup created.\n\n" +
            "• Press Play and punch the dummy: J or left click.\n" +
            "• Keep pressing to chain Jab > Cross > Kick.\n" +
            "• Press again when EXTEND! shows to loop the combo.\n\n" +
            "Animations play once your Animator has states named Jab, Cross and Kick.",
            "Nice");
    }

    static CombatSettings FindOrCreateSettings()
    {
        var guids = AssetDatabase.FindAssets("t:CombatSettings");
        if (guids.Length > 0)
            return AssetDatabase.LoadAssetAtPath<CombatSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
        if (!AssetDatabase.IsValidFolder("Assets/_Project")) AssetDatabase.CreateFolder("Assets", "_Project");
        var s = ScriptableObject.CreateInstance<CombatSettings>();
        AssetDatabase.CreateAsset(s, SettingsPath);
        AssetDatabase.SaveAssets();
        return s;
    }

    // Finds dummy.png and gives it the pixel-art import settings (PPU 16, Point, Pivot Bottom).
    static Sprite PrepareDummySprite()
    {
        foreach (var guid in AssetDatabase.FindAssets("dummy t:Texture2D"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) != "dummy") continue;
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 16;
                ti.filterMode = FilterMode.Point;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                var st = new TextureImporterSettings();
                ti.ReadTextureSettings(st);
                st.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                ti.SetTextureSettings(st);
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        Debug.LogWarning("Combat setup: dummy.png not found; the dummy will be invisible until you give it a sprite.");
        return null;
    }

    static TextMeshProUGUI NewText(string name, Transform parent, float size, bool bold)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = "";
        t.fontSize = size;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    static void Set(SerializedObject so, string prop, Object value)
    {
        var p = so.FindProperty(prop);
        if (p == null) { Debug.LogWarning($"Combat setup: field '{prop}' not found on {so.targetObject.GetType().Name}"); return; }
        p.objectReferenceValue = value;
    }
}
#endif
