using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Draws the fishing ring. FishingController tells it what to show; it has no game logic.
public class FishingUI : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] CanvasGroup group;

    [Header("Ring")]
    [SerializeField] Image track;
    [SerializeField] RingArc hookZone;
    [SerializeField] RingArc greatZone;
    [SerializeField] RingArc playerArc;
    [SerializeField] RectTransform needle;

    [Header("Fish")]
    [SerializeField] RectTransform fish;
    [SerializeField] Image fishImage;
    [SerializeField] RectTransform fakeFish;
    [SerializeField] Image fakeFishImage;
    [Tooltip("Distance from the ring's center to the middle of the ring band, in UI units")]
    [SerializeField] float orbitRadius = 149f;

    [Header("Catch meter")]
    [SerializeField] GameObject meterRoot;
    [SerializeField] RingArc meterFill;

    [Header("Text")]
    [SerializeField] TMP_Text centerText;
    [SerializeField] TMP_Text subText;
    [SerializeField] TMP_Text statusText;

    [Header("Colors")]
    public Color zoneColor = new Color(0.93f, 0.95f, 0.92f, 0.55f);
    public Color greatColor = new Color32(242, 182, 50, 255);
    public Color barOnColor = new Color32(123, 211, 137, 255);
    public Color barOffColor = new Color32(242, 182, 50, 255);
    public Color fishColor = Color.white;
    public Color sickColor = new Color32(180, 140, 255, 255);
    public Color meterLow = new Color32(255, 107, 74, 255);
    public Color meterMid = new Color32(242, 182, 50, 255);
    public Color meterHigh = new Color32(123, 211, 137, 255);
    public Color goodText = new Color32(123, 211, 137, 255);
    public Color badText = new Color32(255, 107, 74, 255);

    float trackAlpha = 0.35f;

    void Awake()
    {
        if (track) trackAlpha = track.color.a;
        if (group) { group.interactable = false; group.blocksRaycasts = false; }
        Show(false);
    }

    public void Show(bool on)
    {
        if (group) group.alpha = on ? 1f : 0f;
        if (!on) SetParts(false, false, false);
    }

    void SetParts(bool ring, bool hook, bool reel)
    {
        On(track, ring);
        On(hookZone, hook);
        On(greatZone, hook);
        On(needle, hook);
        On(playerArc, reel);
        On(fish, reel);
        On(fakeFish, false);
        if (meterRoot) meterRoot.SetActive(reel);
    }

    static void On(Component c, bool value) { if (c) c.gameObject.SetActive(value); }

    public void SetStatus(string s) { if (statusText) statusText.text = s; }

    void SetCenter(string main, string sub, Color mainColor)
    {
        if (centerText) { centerText.text = main; centerText.color = mainColor; }
        if (subText) subText.text = sub;
    }

    public void ShowCasting()
    {
        SetParts(false, false, false);
        SetCenter("", "", Color.white);
        SetStatus("Casting…");
    }

    public void ShowHook(float zoneStart, float zoneWidth, float greatWidth, string fishName)
    {
        SetParts(true, true, false);
        SetTrackAlpha(trackAlpha);
        hookZone.Set(zoneStart, zoneWidth);
        hookZone.SetColor(zoneColor);
        greatZone.Set(zoneStart, greatWidth);
        greatZone.SetColor(greatColor);
        greatZone.gameObject.SetActive(greatWidth > 0f);
        UpdateNeedle(0f);
        SetCenter("!", fishName + "?", greatColor);
        SetStatus("Bite! Press when the needle hits the zone.");
    }

    public void UpdateNeedle(float angle) => needle.localEulerAngles = new Vector3(0f, 0f, -angle);

    public void ShowReel(string fishName, bool sick, bool great)
    {
        SetParts(true, false, true);
        if (fishImage) fishImage.color = sick ? sickColor : fishColor;
        if (fakeFishImage) fakeFishImage.color = sickColor;
        if (subText) subText.text = (sick ? "sick " : "") + fishName;
        SetStatus((great ? "Great hook! " : "Hooked! ") + (sick ? "This one looks sick… " : "") + "Hold to reel.");
    }

    public void UpdateReel(float barAngle, float barSize, float fishAngle, float fishVel,
                           float meter, bool onFish, bool sick, float glitch)
    {
        // Sick fish make the ring flicker
        float flicker = 1f;
        if (sick) flicker = glitch > 0f ? (Random.value < 0.5f ? 0.25f : 1f) : (Random.value < 0.03f ? 0.4f : 1f);
        SetTrackAlpha(trackAlpha * flicker);

        playerArc.SetCentered(barAngle, barSize);
        var c = onFish ? barOnColor : barOffColor;
        c.a *= flicker;
        playerArc.SetColor(c);

        PlaceOnRing(fish, fishAngle, fishVel);
        if (fakeFish)
        {
            bool showFake = sick && glitch > 0f;
            fakeFish.gameObject.SetActive(showFake);
            if (showFake) PlaceOnRing(fakeFish, fishAngle + 180f, -fishVel);
        }

        meterFill.Set(0f, meter * 360f);
        meterFill.SetColor(meter < 0.33f ? meterLow : meter < 0.66f ? meterMid : meterHigh);
        if (centerText) { centerText.text = Mathf.RoundToInt(meter * 100f) + "%"; centerText.color = Color.white; }
    }

    public void ShowResult(bool caught, string message)
    {
        if (fakeFish) fakeFish.gameObject.SetActive(false);
        SetCenter(caught ? "Caught!" : "Got away", message, caught ? goodText : badText);
        SetStatus("Space or click to continue");
    }

    void PlaceOnRing(RectTransform rt, float angle, float vel)
    {
        float r = angle * Mathf.Deg2Rad;
        rt.anchoredPosition = new Vector2(Mathf.Sin(r), Mathf.Cos(r)) * orbitRadius;
        bool reversed = vel < 0f;
        // Fish sprite faces right; turn it to swim along the ring, flipped when going counter-clockwise
        rt.localEulerAngles = new Vector3(0f, 0f, -angle + (reversed ? 180f : 0f));
        rt.localScale = new Vector3(1f, reversed ? -1f : 1f, 1f);
    }

    void SetTrackAlpha(float a)
    {
        if (!track) return;
        var c = track.color; c.a = a; track.color = c;
    }
}
