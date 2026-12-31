using System;
using System.Collections.Generic;
using UnityEngine;

// Gives the player a fish item when they catch one in the fishing minigame.
// Put it on the same object as FishingController. Fill in which item each fish gives.
public class FishCatchToItem : MonoBehaviour
{
    [Serializable]
    public class FishReward
    {
        [Tooltip("Must match the fish name in FishingSettings.")]
        public string fishName;
        public ItemData item;
        [Tooltip("Optional: what a plague-sick catch gives instead.")]
        public ItemData sickItem;
    }

    public FishingController fishing;
    public Inventory inventory;
    public List<FishReward> rewards = new List<FishReward>();

    void Awake()
    {
        if (fishing == null) fishing = GetComponent<FishingController>();
        if (inventory == null) inventory = FindAnyObjectByType<Inventory>();
    }

    void OnEnable() { if (fishing != null) fishing.onCaught.AddListener(OnCaught); }
    void OnDisable() { if (fishing != null) fishing.onCaught.RemoveListener(OnCaught); }

    void OnCaught(FishType fish, bool sick)
    {
        if (inventory == null || fish == null) return;
        var r = rewards.Find(x => string.Equals(x.fishName, fish.name, StringComparison.OrdinalIgnoreCase));
        if (r == null) { Debug.LogWarning($"[Inventory] No item set for fish '{fish.name}' in FishCatchToItem."); return; }

        var item = sick && r.sickItem != null ? r.sickItem : r.item;
        if (item == null) return;
        int left = inventory.Add(item, 1);
        if (left > 0)   // backpack full: drop it at the player's feet
            ItemPickup.Spawn(item, left, inventory.transform.position + Vector3.down * 0.3f);
    }
}
