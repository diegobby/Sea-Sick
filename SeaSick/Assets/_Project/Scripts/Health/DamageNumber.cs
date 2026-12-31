using TMPro;
using UnityEngine;

// Floating "12" / "+10" that pops up, rises and fades. Spawned by Health.
public class DamageNumber : MonoBehaviour
{
    TextMeshPro text;
    float age;
    Vector3 velocity;
    const float Life = 0.8f;

    public static void Spawn(Vector3 position, string value, Color color)
    {
        var go = new GameObject("DamageNumber");
        go.transform.position = position + new Vector3(Random.Range(-0.2f, 0.2f), 0f, 0f);
        var t = go.AddComponent<TextMeshPro>();
        t.text = value;
        t.fontSize = 4f;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.fontStyle = FontStyles.Bold;
        t.outlineWidth = 0.25f;
        t.outlineColor = new Color32(28, 24, 40, 255);
        t.sortingOrder = 300;
        t.rectTransform.sizeDelta = new Vector2(3f, 1f);
        var n = go.AddComponent<DamageNumber>();
        n.text = t;
        n.velocity = new Vector3(Random.Range(-0.4f, 0.4f), 2.2f, 0f);
    }

    void Update()
    {
        age += Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
        velocity.y -= 5f * Time.deltaTime;                         // little hop
        float pop = age < 0.08f ? Mathf.Lerp(1.4f, 1f, age / 0.08f) : 1f;
        transform.localScale = Vector3.one * pop;
        if (text != null) text.alpha = Mathf.Clamp01((Life - age) / 0.3f);
        if (age >= Life) Destroy(gameObject);
    }
}
