using UnityEngine;

// Anything that can be hit: enemies, training dummies, breakable crates...
public interface IDamageable
{
    void TakeHit(HitInfo hit);
}

public struct HitInfo
{
    public float damage;
    public Vector2 direction;   // which way the hit is pushing
    public float knockback;
    public int comboCount;      // hits landed so far in this combo
    public bool extended;       // true once the combo has looped via EXTEND
    public GameObject attacker;
}
