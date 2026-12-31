using UnityEngine;

// Hurts whatever has Health and touches it: sea urchins, plague puddles, spikes, fire.
// Needs a Collider2D (Is Trigger). Pushes the victim away from the center.
[RequireComponent(typeof(Collider2D))]
public class DamageZone : MonoBehaviour
{
    public float damage = 10f;
    public float knockback = 6f;
    [Tooltip("Only hurt the player (not enemies walking through).")]
    public bool playerOnly = true;

    void Reset() { GetComponent<Collider2D>().isTrigger = true; }

    void OnTriggerEnter2D(Collider2D other) => TryHurt(other);
    void OnTriggerStay2D(Collider2D other) => TryHurt(other);   // keeps hurting after the invincibility blink

    void TryHurt(Collider2D other)
    {
        var h = other.GetComponentInParent<Health>();
        if (h == null || h.IsDead || h.IsInvincible) return;
        if (playerOnly && h.GetComponent<PlayerHealth>() == null) return;
        Vector2 away = ((Vector2)h.transform.position - (Vector2)transform.position).normalized;
        if (away.sqrMagnitude < 0.01f) away = Vector2.down;
        h.Damage(damage, away * knockback);
    }
}
