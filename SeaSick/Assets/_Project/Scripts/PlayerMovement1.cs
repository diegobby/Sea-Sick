using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] float moveSpeed = 4f;

    Rigidbody2D rb;
    Animator anim;
    Vector2 input;
    Vector2 facing = Vector2.down;   // start facing the camera
    bool frozen;                     // true while fishing, in menus, cutscenes, etc.

    public Vector2 Facing => facing;

    static readonly int MoveX = Animator.StringToHash("MoveX");
    static readonly int MoveY = Animator.StringToHash("MoveY");
    static readonly int Speed = Animator.StringToHash("Speed");

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
    }

    // Stop the player from moving (used by fishing). He keeps facing the same way.
    public void SetFrozen(bool value)
    {
        frozen = value;
        if (frozen)
        {
            input = Vector2.zero;
            rb.linearVelocity = Vector2.zero;
        }
    }

    void Update()
    {
        if (frozen)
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
        rb.linearVelocity = input * moveSpeed;
    }
}
