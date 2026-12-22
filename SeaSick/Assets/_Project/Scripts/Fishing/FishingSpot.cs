using UnityEngine;
using UnityEngine.InputSystem;

// Put this on an object at the water's edge with a trigger collider.
// When the player stands in it and presses E, fishing starts.
[RequireComponent(typeof(Collider2D))]
public class FishingSpot : MonoBehaviour
{
    [SerializeField] FishingController controller;
    [Tooltip("Optional: a 'Press E to fish' label to show while the player is in range")]
    [SerializeField] GameObject prompt;

    bool playerInside;

    void Reset() => GetComponent<Collider2D>().isTrigger = true;

    void Start() { if (prompt) prompt.SetActive(false); }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerMovement>()) playerInside = true;
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerMovement>()) playerInside = false;
    }

    void Update()
    {
        if (!controller) return;

        bool canFish = playerInside && !controller.IsFishing;
        if (prompt && prompt.activeSelf != canFish) prompt.SetActive(canFish);

        if (canFish && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            controller.Begin();
    }
}
