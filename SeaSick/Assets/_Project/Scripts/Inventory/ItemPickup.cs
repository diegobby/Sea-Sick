using UnityEngine;

// An item lying in the world. Floats a little, flies to the player when close, and goes
// into their Inventory on touch. Place one by hand (set Item + Count) or spawn from code:
//   ItemPickup.Spawn(item, 1, position);
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(CircleCollider2D))]
public class ItemPickup : MonoBehaviour
{
    public ItemData item;
    [Min(1)] public int count = 1;

    [Header("Feel")]
    public float magnetRadius = 1.6f;
    public float magnetSpeed = 7f;
    [Tooltip("Seconds before it can be picked up (so dropped items don't jump straight back).")]
    public float pickupDelay = 0.6f;
    public float bobHeight = 0.06f;
    public float bobSpeed = 3f;
    public string pickupSound = "item_pickup";

    SpriteRenderer sr;
    Transform target;
    Vector3 basePos;
    Vector2 tossVelocity;
    float spawnTime;
    static Sprite placeholder;

    public static ItemPickup Spawn(ItemData item, int count, Vector3 position, Vector2 toss = default)
    {
        var go = new GameObject("Pickup_" + (item ? item.displayName : "Item"));
        go.transform.position = position;
        var p = go.AddComponent<ItemPickup>();
        p.item = item; p.count = count; p.tossVelocity = toss;
        p.Refresh();
        return p;
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        var col = GetComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.35f;
        spawnTime = Time.time;
        basePos = transform.position;
    }

    void Start() => Refresh();

    void OnValidate()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (item != null && sr != null && item.icon != null) sr.sprite = item.icon;
    }

    public void Refresh()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        sr.sprite = item != null && item.icon != null ? item.icon : Placeholder();
        sr.sortingOrder = 50;
    }

    void Update()
    {
        // toss (when dropped)
        if (tossVelocity.sqrMagnitude > 0.001f)
        {
            basePos += (Vector3)(tossVelocity * Time.deltaTime);
            tossVelocity = Vector2.Lerp(tossVelocity, Vector2.zero, 8f * Time.deltaTime);
        }

        bool canPick = Time.time - spawnTime > pickupDelay;
        if (canPick && target == null)
        {
            var hit = FindPlayerInRange();
            if (hit != null) target = hit;
        }

        if (target != null)
        {
            basePos = Vector3.MoveTowards(basePos, target.position, magnetSpeed * Time.deltaTime);
            if (Vector2.Distance(basePos, target.position) < 0.15f) TryCollect(target.GetComponentInParent<Inventory>());
        }

        transform.position = basePos + Vector3.up * (Mathf.Sin((Time.time - spawnTime) * bobSpeed) * bobHeight);
    }

    Transform FindPlayerInRange()
    {
        var hits = Physics2D.OverlapCircleAll(basePos, magnetRadius);
        foreach (var h in hits)
        {
            var inv = h.GetComponentInParent<Inventory>();
            if (inv != null && inv.HasRoomFor(item)) return inv.transform;
        }
        return null;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (Time.time - spawnTime < pickupDelay) return;
        TryCollect(other.GetComponentInParent<Inventory>());
    }

    void TryCollect(Inventory inv)
    {
        if (inv == null || item == null) return;
        int left = inv.Add(item, count);
        if (left < count && !string.IsNullOrEmpty(pickupSound)) Sound.Play(pickupSound);
        if (left <= 0) Destroy(gameObject);
        else { count = left; target = null; }      // backpack full: leave the rest
    }

    static Sprite Placeholder()
    {
        if (placeholder != null) return placeholder;
        var tex = new Texture2D(12, 12) { filterMode = FilterMode.Point };
        var px = new Color[144];
        for (int y = 0; y < 12; y++)
            for (int x = 0; x < 12; x++)
            {
                bool edge = x == 0 || y == 0 || x == 11 || y == 11;
                px[y * 12 + x] = edge ? new Color(0.11f, 0.12f, 0.22f) : new Color(1f, 0.85f, 0.3f);
            }
        tex.SetPixels(px); tex.Apply();
        placeholder = Sprite.Create(tex, new Rect(0, 0, 12, 12), new Vector2(0.5f, 0f), 16f);
        return placeholder;
    }
}
