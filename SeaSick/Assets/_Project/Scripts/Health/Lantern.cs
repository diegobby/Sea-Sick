using UnityEngine;

// A checkpoint. Walk up and press E (or just walk in, if Auto Light is on):
// it lights up, heals you to full and becomes where you respawn.
[RequireComponent(typeof(Collider2D))]
public class Lantern : MonoBehaviour
{
    public bool autoLight = false;
    public SpriteRenderer spriteRenderer;
    public Sprite unlitSprite;
    public Sprite litSprite;
    public Color unlitColor = new Color(0.5f, 0.5f, 0.6f);
    public Color litColor = new Color(1f, 0.85f, 0.45f);
    public Vector2 respawnOffset = new Vector2(0f, -0.6f);
    public string lightSound = "lantern_light";

    static Lantern lastLit;
    bool playerNear;

    void Reset() { GetComponent<Collider2D>().isTrigger = true; }

    void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        SetLit(false);
    }

    void Update()
    {
        if (!playerNear || autoLight) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame) Light();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerHealth>() == null) return;
        playerNear = true;
        if (autoLight) Light();
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerHealth>() != null) playerNear = false;
    }

    public void Light()
    {
        var ph = PlayerHealth.Instance;
        if (ph == null) return;
        if (lastLit != null && lastLit != this) lastLit.SetLit(false);
        lastLit = this;
        SetLit(true);
        ph.SetRespawnPoint((Vector2)transform.position + respawnOffset);
        ph.Health.HealFull();
        Sound.PlayAt(lightSound, transform.position);
    }

    void SetLit(bool lit)
    {
        if (spriteRenderer == null) return;
        if (lit && litSprite != null) spriteRenderer.sprite = litSprite;
        if (!lit && unlitSprite != null) spriteRenderer.sprite = unlitSprite;
        if (litSprite == null || unlitSprite == null) spriteRenderer.color = lit ? litColor : unlitColor;
    }
}
