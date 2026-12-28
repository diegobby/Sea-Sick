using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// Barehanded combo: Jab > Cross > Kick, then an EXTEND window that loops back to Jab with bonus damage.
// Attack: J or left mouse. Attacks go the way the player is facing.
[RequireComponent(typeof(PlayerMovement))]
public class PlayerCombat : MonoBehaviour
{
    [SerializeField] CombatSettings settings;
    [SerializeField] ComboUI ui;
    [SerializeField] bool showHitboxGizmos = true;

    [Header("Events")]
    public UnityEvent<int> onHitLanded;   // hits in current combo
    public UnityEvent onExtend;

    enum Phase { Ready, Attacking, ExtendWindow }

    PlayerMovement move;
    Animator anim;
    SpriteRenderer sr;
    Phase phase = Phase.Ready;
    int step, loop, hits;
    float t;
    bool queued;
    bool hitThisLoop;    // landed anything since the string (re)started
    bool finisherHit;    // the last move of the string connected
    readonly HashSet<IDamageable> hitThisMove = new HashSet<IDamageable>();

    // for gizmos
    Vector2 lastBoxCenter, lastBoxSize;
    bool boxActive;

    static readonly int IdleHash = Animator.StringToHash("Idle");
    static readonly int MoveXHash = Animator.StringToHash("MoveX");
    static readonly int MoveYHash = Animator.StringToHash("MoveY");

    public bool IsAttacking => phase != Phase.Ready;

    void Awake()
    {
        move = GetComponent<PlayerMovement>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
    }

    static bool AttackPressed() =>
        (Keyboard.current != null && Keyboard.current.jKey.wasPressedThisFrame) ||
        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

    void Update()
    {
        if (settings == null || settings.steps == null || settings.steps.Length == 0) return;

        // No fighting while fishing / in menus (or right after closing them)
        if (move.IsFrozen || move.JustUnfrozen)
        {
            if (phase != Phase.Ready) EndCombo();
            return;
        }

        bool pressed = AttackPressed();
        float dt = Time.deltaTime;

        switch (phase)
        {
            case Phase.Ready:
                if (pressed) { loop = 0; hits = 0; StartMove(0); }
                break;

            case Phase.Attacking:
            {
                t += dt;
                var s = settings.steps[step];
                bool lastMove = step == settings.steps.Length - 1;

                // Queue the next move (the last move waits for the EXTEND window instead)
                if (pressed && !lastMove && t >= s.bufferFrom) queued = true;

                // Hitbox + small lunge during active frames
                boxActive = t >= s.activeStart && t <= s.activeEnd;
                if (boxActive) { DoHitbox(s); move.SetLunge(move.Facing * s.lungeSpeed); }
                else move.SetLunge(Vector2.zero);

                if (!lastMove && queued && t >= s.chainFrom) { StartMove(step + 1); break; }

                if (t >= s.duration)
                {
                    bool canExtend = settings.extendNeedsFinisherHit ? finisherHit : hitThisLoop;
                    if (lastMove && !canExtend)
                    {
                        EndCombo();   // whiffed: no EXTEND
                    }
                    else if (lastMove)
                    {
                        phase = Phase.ExtendWindow;
                        t = 0f;
                        boxActive = false;
                        move.SetLunge(Vector2.zero);
                        if (ui) ui.ShowExtend(true);
                    }
                    else if (t >= s.duration + settings.lateGrace)
                    {
                        EndCombo();
                    }
                }
                break;
            }

            case Phase.ExtendWindow:
                t += dt;
                if (pressed)
                {
                    loop = Mathf.Min(loop + 1, settings.maxLoops);
                    if (ui) { ui.ShowExtend(false); ui.ShowHits(hits, DamageMultiplier()); }
                    onExtend?.Invoke();
                    StartMove(0);
                }
                else if (t >= settings.extendWindow)
                {
                    EndCombo();
                }
                break;
        }
    }

    float DamageMultiplier() => 1f + settings.loopDamageBonus * loop;

    void StartMove(int index)
    {
        step = index;
        t = 0f;
        queued = false;
        if (index == 0) hitThisLoop = false;
        if (index == settings.steps.Length - 1) finisherHit = false;
        hitThisMove.Clear();
        phase = Phase.Attacking;
        move.SetAttackLock(true);
        ApplyMirror(settings.steps[index].mirrorAnimation);
        PlayAnim(settings.steps[index].animState);
    }

    // Mirrored moves: flip the sprite. For left/right facing, play the OPPOSITE side's
    // animation and flip it, so he still faces the right way (West cross flipped = left punch facing East).
    void ApplyMirror(bool mirror)
    {
        if (sr) sr.flipX = mirror;
        if (!anim) return;
        Vector2 f = move.Facing;
        bool sideways = Mathf.Abs(f.x) > 0.5f;
        anim.SetFloat(MoveXHash, mirror && sideways ? -f.x : f.x);
        anim.SetFloat(MoveYHash, f.y);
    }

    void EndCombo()
    {
        phase = Phase.Ready;
        boxActive = false;
        move.SetAttackLock(false);
        ApplyMirror(false);
        if (ui) { ui.ShowExtend(false); ui.EndCombo(); }
        if (anim && anim.HasState(0, IdleHash)) anim.Play(IdleHash, 0, 0f);
        loop = 0;
        hits = 0;
    }

    void PlayAnim(string stateName)
    {
        if (!anim || string.IsNullOrEmpty(stateName)) return;
        int hash = Animator.StringToHash(stateName);
        if (anim.HasState(0, hash)) anim.Play(hash, 0, 0f);
        // If the state doesn't exist yet, the combo still works without animation
    }

    void DoHitbox(ComboStep s)
    {
        Vector2 dir = move.Facing;
        bool vertical = Mathf.Abs(dir.y) > Mathf.Abs(dir.x);
        Vector2 size = vertical ? new Vector2(s.hitboxSize.y, s.hitboxSize.x) : s.hitboxSize;
        Vector2 center = (Vector2)transform.position + Vector2.up * settings.hitboxHeight + dir * s.range;
        lastBoxCenter = center;
        lastBoxSize = size;

        var cols = Physics2D.OverlapBoxAll(center, size, 0f, settings.hitMask);
        foreach (var c in cols)
        {
            if (c.transform.IsChildOf(transform)) continue;
            var target = c.GetComponentInParent<IDamageable>();
            if (target == null || hitThisMove.Contains(target)) continue;

            hitThisMove.Add(target);
            hits++;
            hitThisLoop = true;
            if (step == settings.steps.Length - 1) finisherHit = true;
            target.TakeHit(new HitInfo
            {
                damage = s.damage * DamageMultiplier(),
                direction = dir,
                knockback = s.knockback,
                comboCount = hits,
                extended = loop > 0,
                attacker = gameObject
            });
            if (ui) ui.ShowHits(hits, DamageMultiplier());
            onHitLanded?.Invoke(hits);
        }
    }

    void OnDrawGizmos()
    {
        if (!showHitboxGizmos || !Application.isPlaying || !boxActive) return;
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Gizmos.DrawWireCube(lastBoxCenter, lastBoxSize);
    }
}
