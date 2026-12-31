using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Health for anything: the player, enemies, breakable crates.
// Works with the combat system automatically (it's an IDamageable, so punches hit it).
//   health.Damage(10, pushDirection * 5);
//   health.Heal(20);
public class Health : MonoBehaviour, IDamageable
{
    [Min(1)] public float maxHealth = 100f;
    [SerializeField] float current = -1f;

    [Header("Getting hit")]
    [Tooltip("Seconds of invincibility after a hit (blinks during this time).")]
    public float invincibleAfterHit = 0.7f;
    [Tooltip("Multiplies how far hits push this object.")]
    public float knockbackScale = 1f;
    public Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    [Tooltip("Sprites that flash/blink. Empty = every SpriteRenderer on this object and its children.")]
    public SpriteRenderer[] flashRenderers;
    public bool showDamageNumbers = true;
    public Color damageNumberColor = new Color(1f, 0.85f, 0.4f);

    [Header("Death")]
    public bool destroyOnDeath = false;
    public float destroyDelay = 0.6f;

    [Header("Sounds")]
    public string hurtSound = "hurt";
    public string deathSound = "death";

    [Header("Events")]
    public UnityEvent<float> onDamaged;            // amount taken
    public UnityEvent<float> onHealed;             // amount healed
    public UnityEvent<float, float> onChanged;     // current, max
    public UnityEvent onDied;

    // Optional: change incoming damage (armor, buffs). PlayerHealth uses this for Defense.
    public Func<float, float> damageModifier;

    public float Current => current;
    public float Max => maxHealth;
    public float Normalized => maxHealth > 0f ? current / maxHealth : 0f;
    public bool IsDead { get; private set; }
    public bool IsInvincible => Time.time < invincibleUntil;

    float invincibleUntil;
    Coroutine flashRoutine;
    PlayerMovement movement;
    Rigidbody2D body;

    void Awake()
    {
        if (current < 0f || current > maxHealth) current = maxHealth;
        if (flashRenderers == null || flashRenderers.Length == 0) flashRenderers = GetComponentsInChildren<SpriteRenderer>();
        movement = GetComponent<PlayerMovement>();
        body = GetComponent<Rigidbody2D>();
    }

    void Start() => onChanged?.Invoke(current, maxHealth);

    // ---- from the combat system ----
    public void TakeHit(HitInfo hit) => Damage(hit.damage, hit.direction.normalized * hit.knockback);

    public bool Damage(float amount, Vector2 push = default)
    {
        if (IsDead || IsInvincible || amount <= 0f) return false;

        if (damageModifier != null) amount = damageModifier(amount);
        amount = Mathf.Max(1f, Mathf.Round(amount));

        current = Mathf.Max(0f, current - amount);
        invincibleUntil = Time.time + invincibleAfterHit;

        onDamaged?.Invoke(amount);
        onChanged?.Invoke(current, maxHealth);
        if (showDamageNumbers) DamageNumber.Spawn(transform.position + Vector3.up * 1.6f, amount.ToString("0"), damageNumberColor);

        Push(push * knockbackScale);

        if (current <= 0f) { Die(); return true; }

        Sound.PlayAt(hurtSound, transform.position);
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashAndBlink());
        return true;
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f || current >= maxHealth) return;
        float before = current;
        current = Mathf.Min(maxHealth, current + amount);
        onHealed?.Invoke(current - before);
        onChanged?.Invoke(current, maxHealth);
        if (showDamageNumbers) DamageNumber.Spawn(transform.position + Vector3.up * 1.6f, "+" + (current - before).ToString("0"), new Color(0.5f, 1f, 0.55f));
    }

    public void HealFull() => Heal(maxHealth);

    // Bring back to life (respawn).
    public void Revive(float fraction = 1f)
    {
        IsDead = false;
        current = Mathf.Clamp(maxHealth * fraction, 1f, maxHealth);
        invincibleUntil = Time.time + 1f;
        SetSpriteColor(Color.white, 1f);
        onChanged?.Invoke(current, maxHealth);
    }

    // For dodge rolls later: can't be hit for a moment.
    public void MakeInvincible(float seconds) => invincibleUntil = Mathf.Max(invincibleUntil, Time.time + seconds);

    void Die()
    {
        IsDead = true;
        Sound.PlayAt(deathSound, transform.position);
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        SetSpriteColor(hitFlashColor, 1f);
        onDied?.Invoke();
        if (destroyOnDeath) Destroy(gameObject, destroyDelay);
    }

    void Push(Vector2 velocity)
    {
        if (velocity.sqrMagnitude < 0.0001f) return;
        if (movement != null) movement.Knockback(velocity, 0.15f);
        else if (body != null && body.bodyType == RigidbodyType2D.Dynamic) body.AddForce(velocity * body.mass, ForceMode2D.Impulse);
    }

    IEnumerator FlashAndBlink()
    {
        SetSpriteColor(hitFlashColor, 1f);
        yield return new WaitForSeconds(0.1f);
        while (IsInvincible && !IsDead)
        {
            SetSpriteColor(Color.white, 0.35f);
            yield return new WaitForSeconds(0.07f);
            SetSpriteColor(Color.white, 1f);
            yield return new WaitForSeconds(0.07f);
        }
        if (!IsDead) SetSpriteColor(Color.white, 1f);
    }

    void SetSpriteColor(Color c, float alpha)
    {
        c.a = alpha;
        foreach (var sr in flashRenderers) if (sr != null) sr.color = c;
    }
}
