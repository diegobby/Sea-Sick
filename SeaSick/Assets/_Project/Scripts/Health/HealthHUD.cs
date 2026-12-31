using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The player's health bar (top-left). When you get hit, the red bar drops instantly and a lighter
// "chip" bar drains down to it a moment later. Flashes when health is low.
// Built into the scene by "Sea Sick > Create Health Setup" so you can move it and swap in your own art.
public class HealthHUD : MonoBehaviour
{
    public Health health;

    [Header("Look")]
    [Tooltip("Bar width per point of max health (so the bar grows when max health goes up).")]
    public float widthPerHealth = 3f;
    public float barHeight = 28f;
    public Color frameColor = new Color32(28, 24, 40, 255);
    public Color backColor = new Color32(60, 30, 36, 255);
    public Color fillColor = new Color32(214, 64, 58, 255);
    public Color chipColor = new Color32(255, 222, 160, 255);
    public Color lowColor = new Color32(255, 120, 90, 255);
    [Range(0f, 1f)] public float lowHealthAt = 0.25f;

    [Header("Feel")]
    public float chipDelay = 0.45f;
    public float chipSpeed = 0.9f;     // fraction of the bar per second

    [Header("Built UI (made by the setup menu)")]
    [SerializeField] Canvas canvas;
    [SerializeField] RectTransform bar, fill, chip;
    [SerializeField] Image fillImage;
    [SerializeField] TMP_Text label;

    public bool HasBuiltUI => canvas != null && bar != null && fill != null && chip != null;

    float shown = 1f, chipShown = 1f, chipWait;

    void Awake()
    {
        if (health == null)
        {
            var ph = FindAnyObjectByType<PlayerHealth>();
            if (ph != null) health = ph.GetComponent<Health>();
        }
        if (!HasBuiltUI) Build();
    }

    void OnEnable() { if (health != null) health.onChanged.AddListener(OnChanged); }
    void OnDisable() { if (health != null) health.onChanged.RemoveListener(OnChanged); }

    void Start()
    {
        if (health == null) return;
        shown = chipShown = health.Normalized;
        Apply();
    }

    void OnChanged(float current, float max)
    {
        float n = max > 0f ? current / max : 0f;
        if (n < shown) chipWait = chipDelay;          // took damage: chip waits, then drains
        else chipShown = Mathf.Max(chipShown, n);    // healed: chip follows straight up
        shown = n;
        bar.sizeDelta = new Vector2(max * widthPerHealth + 8f, barHeight);
        Apply();
    }

    void Update()
    {
        if (health == null) return;
        if (chipShown > shown)
        {
            if (chipWait > 0f) chipWait -= Time.unscaledDeltaTime;
            else chipShown = Mathf.Max(shown, chipShown - chipSpeed * Time.unscaledDeltaTime);
            Apply();
        }
        bool low = shown > 0f && shown <= lowHealthAt;
        fillImage.color = low ? Color.Lerp(fillColor, lowColor, (Mathf.Sin(Time.unscaledTime * 8f) + 1f) * 0.5f) : fillColor;
    }

    void Apply()
    {
        fill.anchorMax = new Vector2(Mathf.Clamp01(shown), 1f);
        chip.anchorMax = new Vector2(Mathf.Clamp01(chipShown), 1f);
        if (label != null && health != null) label.text = $"{Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Max)}";
    }

    // ---------------- building ----------------

    public void BuildForEditing()
    {
        if (canvas != null) DestroyImmediate(canvas.gameObject);
        Build();
    }

    void Build()
    {
        var cgo = new GameObject("HealthCanvas", typeof(RectTransform));
        cgo.layer = LayerMask.NameToLayer("UI");
        cgo.transform.SetParent(transform, false);
        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 15;
        var scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        float max = health != null ? health.Max : 100f;
        bar = Rect("HealthBar", cgo.transform);
        bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0, 1);
        bar.anchoredPosition = new Vector2(32, -32);
        bar.sizeDelta = new Vector2(max * widthPerHealth + 8f, barHeight);
        bar.gameObject.AddComponent<Image>().color = frameColor;

        var inner = Rect("Inside", bar);
        Stretch(inner, 4f);
        inner.gameObject.AddComponent<Image>().color = backColor;

        chip = Rect("Chip", inner); Stretch(chip, 0f);
        chip.gameObject.AddComponent<Image>().color = chipColor;
        fill = Rect("Fill", inner); Stretch(fill, 0f);
        fillImage = fill.gameObject.AddComponent<Image>(); fillImage.color = fillColor;

        var shine = Rect("Shine", fill);                 // light strip along the top, pixel-art style
        shine.anchorMin = new Vector2(0, 1); shine.anchorMax = new Vector2(1, 1);
        shine.pivot = new Vector2(0.5f, 1f); shine.sizeDelta = new Vector2(0, 4f); shine.anchoredPosition = Vector2.zero;
        shine.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.25f);

        var t = Rect("Label", bar);
        label = t.gameObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = 20; label.alignment = TextAlignmentOptions.Center; label.color = Color.white;
        label.outlineWidth = 0.2f; label.outlineColor = new Color32(28, 24, 40, 255);
        label.raycastTarget = false;
        Stretch(t, 0f);

        foreach (var img in cgo.GetComponentsInChildren<Image>()) img.raycastTarget = false;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }
}
