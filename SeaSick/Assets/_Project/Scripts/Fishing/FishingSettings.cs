using UnityEngine;

// All the tuning numbers for the fishing minigame, matching the browser prototype.
// Create one: right-click in the Project panel > Create > Sea Sick > Fishing Settings
[CreateAssetMenu(menuName = "Sea Sick/Fishing Settings", fileName = "FishingSettings")]
public class FishingSettings : ScriptableObject
{
    [Header("Hook (phase 1)")]
    [Tooltip("Degrees per second the needle sweeps")]
    public float needleSpeed = 300f;
    [Tooltip("Size of the hook zone in degrees")]
    public float hookZone = 50f;
    [Tooltip("Great zone, as a percent of the hook zone (sits at the start of it)")]
    [Range(0, 100)] public float greatPercent = 30f;
    [Tooltip("Random wait before a bite, in seconds (min, max)")]
    public Vector2 biteDelay = new Vector2(1.2f, 3.5f);

    [Header("Reel (phase 2)")]
    public float fishSpeed = 110f;
    [Range(0, 100)] public float erratic = 50f;
    [Tooltip("Size of the player's bar in degrees")]
    public float barSize = 50f;
    [Tooltip("Acceleration while holding (clockwise)")]
    public float reelPower = 520f;
    [Tooltip("Acceleration back while released (counter-clockwise)")]
    public float driftBack = 200f;
    public float damping = 2.2f;
    [Tooltip("Catch meter percent gained per second while on the fish")]
    public float fillPerSec = 22f;
    [Tooltip("Catch meter percent lost per second while off the fish")]
    public float drainPerSec = 14f;
    public float startMeter = 25f;
    public float greatStartMeter = 45f;

    [Header("Plague")]
    public bool plagueEnabled = false;
    [Range(0, 1)] public float sickChance = 0.6f;
    public float sickSpeedMultiplier = 1.25f;
    [Tooltip("Average sudden reversals per second for sick fish")]
    public float reversalsPerSec = 0.6f;

    [Header("Fish (placeholder list)")]
    public FishType[] fish =
    {
        new FishType("Minnow", 0.7f),
        new FishType("Lanternfish", 0.85f),
        new FishType("Archerfish", 0.95f),
        new FishType("Pike", 1f),
        new FishType("Swordfish", 1.1f),
        new FishType("Sawfish", 1.2f),
        new FishType("Hammerhead", 1.3f),
        new FishType("Anglerfish", 1.45f),
    };

    [Header("Paste from the browser prototype")]
    [Tooltip("Paste the text from the prototype's Copy settings button, then use the ⋮ menu > Apply pasted prototype settings")]
    [TextArea(3, 12)] public string prototypeJson;

    [ContextMenu("Apply pasted prototype settings")]
    void ApplyPrototypeJson()
    {
        if (string.IsNullOrWhiteSpace(prototypeJson)) { Debug.LogWarning("Paste the prototype settings first."); return; }
        var p = JsonUtility.FromJson<PrototypeValues>(prototypeJson);
        needleSpeed = p.needle; hookZone = p.hookZone; greatPercent = p.great;
        fishSpeed = p.fishSpeed; erratic = p.erratic; barSize = p.arc;
        reelPower = p.reel; driftBack = p.drift; fillPerSec = p.fill; drainPerSec = p.drain;
        plagueEnabled = p.plague;
        Debug.Log("Fishing settings updated from the prototype.");
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [System.Serializable]
    class PrototypeValues
    {
        public float needle, hookZone, great, fishSpeed, erratic, arc, reel, drift, fill, drain;
        public bool plague;
    }
}

[System.Serializable]
public class FishType
{
    public string name = "Fish";
    [Tooltip("1 = normal. Higher = faster, twitchier fish")]
    public float difficulty = 1f;
    public Sprite icon;

    public FishType() { }
    public FishType(string name, float difficulty) { this.name = name; this.difficulty = difficulty; }
}
