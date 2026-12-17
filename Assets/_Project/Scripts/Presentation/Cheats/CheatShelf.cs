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

    void Start()
    {
        if (inventory == null)
        {
            Debug.LogError("CheatShelf: assign the Cheat Inventory.", this);
            return;
        }

        int slot = 0;
        foreach (CheatType cheat in inventory.Selected)
        {
            if (slot >= slots.Length) break;
            if (!inventory.IsAvailable(cheat)) continue;

            CheatItem prefab = FindPrefab(cheat);
            if (prefab == null)
            {
                Debug.LogWarning("CheatShelf: no prefab assigned for " + cheat);
                continue;
            }

            Instantiate(prefab, slots[slot].position, slots[slot].rotation, slots[slot]);
            slot++;
        }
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