using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] float moveSpeed = 4f;

    Rigidbody2D rb;
    Animator anim;
    Vector2 input;
    Vector2 facing = Vector2.down;   // start facing the camera
    bool frozen;                     // fishing, menus, cutscenes
    bool attackLocked;               // mid-attack: can't walk, but can lunge
    Vector2 lunge;
    Vector2 knockVelocity;           // getting hit pushes him back for a moment
    float knockUntil;

    public Vector2 Facing => facing;
    public bool IsFrozen => frozen;

    static readonly int MoveX = Animator.StringToHash("MoveX");
    static readonly int MoveY = Animator.StringToHash("MoveY");
    static readonly int Speed = Animator.StringToHash("Speed");

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
    }

    // Stop the player completely (used by fishing). He keeps facing the same way.
    public void SetFrozen(bool value)
    {
        frozen = value;
        if (frozen) { input = Vector2.zero; rb.linearVelocity = Vector2.zero; }
        else unfrozenAt = Time.time;
    }

    // True for a moment after unfreezing, so the click that closed fishing/menus isn't read as an attack.
    float unfrozenAt = -1f;
    public bool JustUnfrozen => Time.time - unfrozenAt < 0.15f;

    // Used by PlayerCombat: no walking while attacking, facing stays locked.
    public void SetAttackLock(bool value)
    {
        attackLocked = value;
        if (!value) lunge = Vector2.zero;
    }

    // Small forward step during an attack's active frames.
    public void SetLunge(Vector2 velocity) => lunge = velocity;

    // Shoved by a hit (used by Health). He can't steer until it wears off.
    public bool IsKnockedBack => Time.time < knockUntil;
    public void Knockback(Vector2 velocity, float seconds)
    {
        knockVelocity = velocity;
        knockUntil = Time.time + seconds;
    }

    void Update()
    {
        if (frozen || attackLocked || IsKnockedBack)
        {
            input = Vector2.zero;
            anim.SetFloat(Speed, 0f);
            return;
        }

        var kb = Keyboard.current;
        if (kb == null) return;

        float x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
        float y = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0);
        input = new Vector2(x, y).normalized;

        // Remember which way he faces. Snap diagonals to the stronger
        // direction so he doesn't flicker between two sprites.
        if (input != Vector2.zero)
        {
            facing = Mathf.Abs(input.x) > Mathf.Abs(input.y)
                ? new Vector2(Mathf.Sign(input.x), 0)
                : new Vector2(0, Mathf.Sign(input.y));
        }

        anim.SetFloat(MoveX, facing.x);
        anim.SetFloat(MoveY, facing.y);
        anim.SetFloat(Speed, input.sqrMagnitude);
    }

    void FixedUpdate()
    {
        if (frozen) { rb.linearVelocity = Vector2.zero; return; }
        if (IsKnockedBack)
        {
            rb.linearVelocity = knockVelocity;
            knockVelocity = Vector2.Lerp(knockVelocity, Vector2.zero, 12f * Time.fixedDeltaTime);
            return;
        }
        rb.linearVelocity = attackLocked ? lunge : input * moveSpeed;
    }
}
