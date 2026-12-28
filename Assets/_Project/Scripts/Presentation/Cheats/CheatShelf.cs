using UnityEngine;

// Puts the cheats the player brought on this run onto the shelf beside the board, in neat slots.
// Optional: if you place every CheatItem in the scene by hand, you don't need this.
public class CheatShelf : MonoBehaviour
{
    [SerializeField] CheatInventory inventory;
    [Tooltip("One CheatItem prefab for every cheat in the game.")]
    [SerializeField] CheatItem[] prefabs;
    [Tooltip("Where the brought cheats stand, in order. Put them left and right of the board.")]
    [SerializeField] Transform[] slots;

    CheatItem[] placed;   // what stands in each slot (empty = nothing)

    void Start()
    {
        if (inventory == null)
        {
            Debug.LogError("CheatShelf: assign the Cheat Inventory.", this);
            return;
        }

        placed = new CheatItem[slots.Length];
        Refresh();
    }

    // Puts any brought cheat that isn't on the shelf yet into a free slot. Safe to call any time:
    // after a new cheat is learned, or when a new match brings used cheats back.
    public void Refresh()
    {
        if (inventory == null || placed == null) return;

        foreach (CheatType cheat in inventory.Selected)
        {
            if (!inventory.IsAvailable(cheat) || IsOnShelf(cheat)) continue;

            int slot = FirstEmptySlot();
            if (slot < 0) return;   // shelf is full

            CheatItem prefab = FindPrefab(cheat);
            if (prefab == null)
            {
                Debug.LogWarning("CheatShelf: no prefab assigned for " + cheat);
                continue;
            }

            placed[slot] = Instantiate(prefab, slots[slot].position, slots[slot].rotation, slots[slot]);
        }
    }

    bool IsOnShelf(CheatType cheat)
    {
        foreach (CheatItem item in placed)
        {
            if (item != null && item.Cheat == cheat) return true;   // a used-up item is destroyed, so it counts as empty
        }
        return false;
    }

    int FirstEmptySlot()
    {
        for (int i = 0; i < placed.Length; i++)
        {
            if (placed[i] == null) return i;
        }
        return -1;
    }

    public CheatItem FindPrefab(CheatType cheat)
    {
        foreach (CheatItem prefab in prefabs)
        {
            if (prefab != null && prefab.Cheat == cheat) return prefab;
        }
        return null;
    }
}