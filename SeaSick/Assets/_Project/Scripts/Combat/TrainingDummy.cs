using UnityEngine;

// Something to punch. Flashes, gets shoved a little, and tracks total damage.
public class TrainingDummy : MonoBehaviour, IDamageable
{
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Color hitColor = new Color(1f, 0.55f, 0.55f);

    public float TotalDamage { get; private set; }

    Transform visual;
    Vector3 basePos;
    Vector2 shove;
    float flash;

    void Awake()
    {
        if (!spriteRenderer) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        visual = spriteRenderer ? spriteRenderer.transform : transform;
        basePos = visual.localPosition;
    }

    public void TakeHit(HitInfo hit)
    {
        TotalDamage += hit.damage;
        flash = 0.1f;
        shove = hit.direction * Mathf.Min(0.3f, 0.06f * hit.knockback);
        Debug.Log($"Dummy took {hit.damage:0.#} (combo hit {hit.comboCount}{(hit.extended ? ", extended" : "")}). Total {TotalDamage:0.#}");
    }

    void Update()
    {
        flash -= Time.deltaTime;
        if (spriteRenderer) spriteRenderer.color = flash > 0f ? hitColor : Color.white;
        shove = Vector2.Lerp(shove, Vector2.zero, Time.deltaTime * 14f);
        if (visual != transform) visual.localPosition = basePos + (Vector3)shove;
    }
}
