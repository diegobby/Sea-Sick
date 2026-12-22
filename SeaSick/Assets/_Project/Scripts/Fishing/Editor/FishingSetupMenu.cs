#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

// Adds the menu item  Sea Sick > Create Fishing Setup
// Builds the whole fishing UI in the open scene, wires every reference,
// creates the settings asset if needed, and drops a FishingSpot next to the player.
// Must live in a folder named "Editor".
public static class FishingSetupMenu
{
    const string SettingsPath = "Assets/_Project/FishingSettings.asset";
    const float RingSize = 320f;

    [MenuItem("Sea Sick/Create Fishing Setup")]
    static void Create()
    {
        // ---------- checks ----------
        var ringSprite = FindSprite("ring");
        var fishSprite = FindSprite("fish");
        if (ringSprite == null || fishSprite == null)
        {
            EditorUtility.DisplayDialog("Fishing setup",
                "Couldn't find ring.png and/or fish.png as sprites.\n\n" +
                "Put them in Assets/_Project/Art/UI and set Texture Type to 'Sprite (2D and UI)', then try again.",
                "OK");
            return;
        }

        var existing = GameObject.Find("FishingCanvas");
        if (existing != null)
        {
            if (!EditorUtility.DisplayDialog("Fishing setup",
                "This scene already has a FishingCanvas. Replace it (and the Fishing controller)?",
                "Replace", "Cancel")) return;
            Undo.DestroyObjectImmediate(existing);
            var oldCtrl = GameObject.Find("Fishing");
            if (oldCtrl != null) Undo.DestroyObjectImmediate(oldCtrl);
        }

        var settings = FindOrCreateSettings();
        var player = Object.FindAnyObjectByType<PlayerMovement>();

        Color white = Color.white;
        Color coral = new Color32(255, 107, 74, 255);

        // ---------- canvas ----------
        var canvasGO = new GameObject("FishingCanvas", typeof(RectTransform));
        canvasGO.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var uiRT = NewUI("FishingUI", canvasGO.transform);
        Stretch(uiRT);
        var group = uiRT.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
        var ui = uiRT.gameObject.AddComponent<FishingUI>();

        // ---------- ring ----------
        var ring = NewUI("Ring", uiRT);
        Center(ring, new Vector2(RingSize, RingSize), Vector2.zero);

        var track = AddImage(Stretched("Track", ring), ringSprite, new Color(1, 1, 1, 0.35f));
        var hookZone = AddArc(Stretched("HookZone", ring), ringSprite, white);
        var greatZone = AddArc(Stretched("GreatZone", ring), ringSprite, white);
        var playerArc = AddArc(Stretched("PlayerArc", ring), ringSprite, white);

        var needle = NewUI("Needle", ring);
        needle.anchorMin = needle.anchorMax = new Vector2(0.5f, 0.5f);
        needle.pivot = new Vector2(0.5f, 0f);
        needle.sizeDelta = new Vector2(6f, RingSize * 0.55f);
        needle.anchoredPosition = Vector2.zero;
        AddImage(needle, null, coral);

        var fakeFish = NewUI("FakeFish", ring);
        Center(fakeFish, new Vector2(32, 32), Vector2.zero);
        var fakeFishImg = AddImage(fakeFish, fishSprite, white);
        fakeFishImg.preserveAspect = true;

        var fish = NewUI("Fish", ring);
        Center(fish, new Vector2(32, 32), Vector2.zero);
        var fishImg = AddImage(fish, fishSprite, white);
        fishImg.preserveAspect = true;

        // ---------- meter ----------
        var meter = NewUI("Meter", ring);
        Center(meter, new Vector2(200, 200), Vector2.zero);
        AddImage(Stretched("MeterTrack", meter), ringSprite, new Color(1, 1, 1, 0.15f));
        var meterFill = AddArc(Stretched("MeterFill", meter), ringSprite, white);

        // ---------- text ----------
        var center = NewUI("CenterText", ring);
        Center(center, new Vector2(240, 80), new Vector2(0, 6));
        var centerText = AddText(center, 48, true);

        var sub = NewUI("SubText", ring);
        Center(sub, new Vector2(300, 40), new Vector2(0, -48));
        var subText = AddText(sub, 22, false);
        subText.color = new Color32(169, 195, 194, 255);

        var status = NewUI("StatusText", uiRT);
        status.anchorMin = status.anchorMax = new Vector2(0.5f, 0f);
        status.sizeDelta = new Vector2(1000, 50);
        status.anchoredPosition = new Vector2(0, 80);
        var statusText = AddText(status, 26, false);

        // ---------- wire FishingUI ----------
        // orbit = middle of the ring band (ring.png: outer radius 256, inner 220 of 512px)
        float orbit = RingSize * 0.5f * (238f / 256f);
        var so = new SerializedObject(ui);
        Set(so, "group", group);
        Set(so, "track", track);
        Set(so, "hookZone", hookZone);
        Set(so, "greatZone", greatZone);
        Set(so, "playerArc", playerArc);
        Set(so, "needle", needle);
        Set(so, "fish", fish);
        Set(so, "fishImage", fishImg);
        Set(so, "fakeFish", fakeFish);
        Set(so, "fakeFishImage", fakeFishImg);
        Set(so, "meterRoot", meter.gameObject);
        Set(so, "meterFill", meterFill);
        Set(so, "centerText", centerText);
        Set(so, "subText", subText);
        Set(so, "statusText", statusText);
        var orbitProp = so.FindProperty("orbitRadius");
        if (orbitProp != null) orbitProp.floatValue = orbit;
        so.ApplyModifiedPropertiesWithoutUndo();

        // ---------- controller ----------
        var ctrlGO = new GameObject("Fishing");
        var ctrl = ctrlGO.AddComponent<FishingController>();
        var cso = new SerializedObject(ctrl);
        Set(cso, "settings", settings);
        Set(cso, "ui", ui);
        Set(cso, "playerMovement", player);
        cso.ApplyModifiedPropertiesWithoutUndo();

        // ---------- fishing spot ----------
        var spotGO = new GameObject("FishingSpot");
        Vector3 spotPos = player ? player.transform.position + new Vector3(0f, -1.5f, 0f) : Vector3.zero;
        spotGO.transform.position = spotPos;
        var box = spotGO.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(2f, 1f);
        var spot = spotGO.AddComponent<FishingSpot>();
        var sso = new SerializedObject(spot);
        Set(sso, "controller", ctrl);
        sso.ApplyModifiedPropertiesWithoutUndo();

        // ---------- finish ----------
        Undo.RegisterCreatedObjectUndo(canvasGO, "Create Fishing Setup");
        Undo.RegisterCreatedObjectUndo(ctrlGO, "Create Fishing Setup");
        Undo.RegisterCreatedObjectUndo(spotGO, "Create Fishing Setup");
        EditorSceneManager.MarkSceneDirty(canvasGO.scene);
        Selection.activeGameObject = spotGO;

        string msg = "Fishing setup created.\n\n" +
                     "• Move 'FishingSpot' to the edge of your pond.\n" +
                     "• Press Play, walk into it, press E.\n" +
                     "• Space/click to act, hold to reel, Esc to cancel.";
        if (!player) msg += "\n\nNo PlayerMovement found in the scene: drag your Player into the Fishing controller's Player Movement slot.";
        EditorUtility.DisplayDialog("Fishing setup", msg, "Nice");
    }

    // ---------- helpers ----------
    static FishingSettings FindOrCreateSettings()
    {
        var guids = AssetDatabase.FindAssets("t:FishingSettings");
        if (guids.Length > 0)
            return AssetDatabase.LoadAssetAtPath<FishingSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));

        if (!AssetDatabase.IsValidFolder("Assets/_Project")) AssetDatabase.CreateFolder("Assets", "_Project");
        var s = ScriptableObject.CreateInstance<FishingSettings>();
        AssetDatabase.CreateAsset(s, SettingsPath);
        AssetDatabase.SaveAssets();
        return s;
    }

    static Sprite FindSprite(string fileName)
    {
        foreach (var guid in AssetDatabase.FindAssets(fileName + " t:Sprite"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) != fileName) continue;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite) return sprite;
        }
        return null;
    }

    static RectTransform NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static RectTransform Stretched(string name, Transform parent)
    {
        var rt = NewUI(name, parent);
        Stretch(rt);
        return rt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void Center(RectTransform rt, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    static Image AddImage(RectTransform rt, Sprite sprite, Color color)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static RingArc AddArc(RectTransform rt, Sprite sprite, Color color)
    {
        var img = AddImage(rt, sprite, color);
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Radial360;
        img.fillOrigin = (int)Image.Origin360.Top;
        img.fillClockwise = true;
        return rt.gameObject.AddComponent<RingArc>();
    }

    static TextMeshProUGUI AddText(RectTransform rt, float size, bool bold)
    {
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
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
        if (p == null) { Debug.LogWarning($"Fishing setup: field '{prop}' not found on {so.targetObject.GetType().Name}"); return; }
        p.objectReferenceValue = value;
    }
}
#endif
