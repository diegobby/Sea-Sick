using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Player-only health rules. Put it on the Player next to Health.
//  - Armor: each hit is reduced by the gear's Defense (never below 1)
//  - Snacks: using a consumable with Heal > 0 in the journal heals you
//  - Death: screen fades out, you wake up at the last lantern (or where you started) with full health
[RequireComponent(typeof(Health))]
public class PlayerHealth : MonoBehaviour
{
    public Inventory inventory;
    [Tooltip("Where you respawn before touching any lantern. Empty = where the player starts.")]
    public Transform startPoint;
    public float fadeSeconds = 0.6f;
    public float deadPauseSeconds = 0.8f;
    public string respawnSound = "respawn";

    public UnityEvent onRespawned;

    public Health Health { get; private set; }
    public static PlayerHealth Instance { get; private set; }

    Vector3 respawnPosition;
    PlayerMovement movement;
    Image fader;

    void Awake()
    {
        Instance = this;
        Health = GetComponent<Health>();
        movement = GetComponent<PlayerMovement>();
        if (inventory == null) inventory = GetComponent<Inventory>();
        respawnPosition = startPoint != null ? startPoint.position : transform.position;

        Health.damageModifier = dmg => Mathf.Max(1f, dmg - (inventory != null ? inventory.TotalDefense : 0));
        Health.onDied.AddListener(OnDied);
        if (inventory != null) inventory.onItemUsed.AddListener(OnItemUsed);
    }

    void OnDestroy()
    {
        if (Health != null) Health.onDied.RemoveListener(OnDied);
        if (inventory != null) inventory.onItemUsed.RemoveListener(OnItemUsed);
    }

    void OnItemUsed(ItemData item)
    {
        if (item != null && item.heal > 0) Health.Heal(item.heal);
    }

    public void SetRespawnPoint(Vector3 position) => respawnPosition = position;

    void OnDied() => StartCoroutine(DeathRoutine());

    IEnumerator DeathRoutine()
    {
        if (movement != null) movement.SetFrozen(true);
        yield return new WaitForSeconds(deadPauseSeconds);
        yield return Fade(0f, 1f);

        transform.position = respawnPosition;
        var cam = FindAnyObjectByType<CameraFollow>();
        if (cam != null) cam.SnapToTarget();
        Health.Revive(1f);
        Sound.Play(respawnSound);

        yield return new WaitForSeconds(0.3f);
        yield return Fade(1f, 0f);
        if (movement != null) movement.SetFrozen(false);
        onRespawned?.Invoke();
    }

    IEnumerator Fade(float from, float to)
    {
        EnsureFader();
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
        {
            fader.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t / fadeSeconds));
            yield return null;
        }
        fader.color = new Color(0, 0, 0, to);
    }

    void EnsureFader()
    {
        if (fader != null) return;
        var go = new GameObject("DeathFade", typeof(RectTransform));
        DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var img = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
        img.transform.SetParent(go.transform, false);
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        img.color = new Color(0, 0, 0, 0);
        img.raycastTarget = false;
        fader = img;
    }
}
