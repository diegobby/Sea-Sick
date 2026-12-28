using UnityEngine;

// Tuning for the barehanded combo. Create: right-click > Create > Sea Sick > Combat Settings
// Times are in seconds from the START of each move.
[CreateAssetMenu(menuName = "Sea Sick/Combat Settings", fileName = "CombatSettings")]
public class CombatSettings : ScriptableObject
{
    [Tooltip("The combo string, in order. The last move opens the EXTEND window.")]
    public ComboStep[] steps =
    {
        //            name     anim     dur   actS  actE  buf   chain dmg  range size                    lunge kb
        new ComboStep("Jab",   "Cross", 0.28f,0.06f,0.12f,0.05f,0.14f, 5f, 0.55f,new Vector2(0.7f,0.6f), 1.5f, 1f) { mirrorAnimation = true },
        new ComboStep("Cross", "Cross", 0.32f,0.08f,0.15f,0.06f,0.17f, 7f, 0.60f,new Vector2(0.8f,0.6f), 2.0f, 1.5f),
        new ComboStep("Kick",  "Kick",  0.45f,0.14f,0.24f,0f,   0f,   12f, 0.70f,new Vector2(0.9f,0.7f), 2.5f, 4f),
    };

    [Header("Chaining")]
    [Tooltip("Extra time after a move ends where a late press still continues the combo")]
    public float lateGrace = 0.15f;

    [Header("EXTEND window (after the last move)")]
    [Tooltip("ON: the EXTEND window only opens if the last move (the kick) connects.\nOFF: any hit during the string is enough.")]
    public bool extendNeedsFinisherHit = true;
    [Tooltip("How long the EXTEND cue stays open")]
    public float extendWindow = 0.3f;
    [Tooltip("Extra damage per successful extend (0.25 = +25% each loop)")]
    public float loopDamageBonus = 0.25f;
    public int maxLoops = 5;

    [Header("Hitbox")]
    [Tooltip("Height of the hitbox center above the player's feet")]
    public float hitboxHeight = 0.6f;
    public LayerMask hitMask = ~0;
}

[System.Serializable]
public class ComboStep
{
    public string name = "Move";
    [Tooltip("Exact name of the Animator state to play (e.g. a blend tree called Jab)")]
    public string animState = "Jab";
    [Tooltip("Play the animation mirrored left-right. Use it to make a left-hand Jab from the Cross animation.")]
    public bool mirrorAnimation;
    [Tooltip("Total length of the move. Match your clip: frames / samples (4 frames at 12 = 0.33)")]
    public float duration = 0.3f;
    [Tooltip("When the hitbox turns on")]
    public float activeStart = 0.06f;
    [Tooltip("When the hitbox turns off")]
    public float activeEnd = 0.12f;
    [Tooltip("From this time, pressing attack queues the next move")]
    public float bufferFrom = 0.05f;
    [Tooltip("Earliest time the queued next move can start")]
    public float chainFrom = 0.14f;
    public float damage = 5f;
    [Tooltip("How far in front of the player the hitbox sits")]
    public float range = 0.55f;
    [Tooltip("Hitbox size when facing left/right (swapped automatically for up/down)")]
    public Vector2 hitboxSize = new Vector2(0.7f, 0.6f);
    [Tooltip("Small step forward during the hit")]
    public float lungeSpeed = 1.5f;
    public float knockback = 1f;

    public ComboStep() { }
    public ComboStep(string name, string anim, float dur, float actS, float actE, float buf, float chain,
                     float dmg, float range, Vector2 size, float lunge, float kb)
    {
        this.name = name; animState = anim; duration = dur; activeStart = actS; activeEnd = actE;
        bufferFrom = buf; chainFrom = chain; damage = dmg; this.range = range; hitboxSize = size;
        lungeSpeed = lunge; knockback = kb;
    }
}
