using System;
using System.Collections.Generic;
using UnityEngine;

// Which cheats the player owns, and which they brought on this run.
//
//   Unlocked  you own it for good. Saved between sessions. Earn these by losing, finding ruins...
//   Selected  you brought it on THIS run (the loadout, with limited slots). Also saved, so a
//             menu scene can set it and the game scene reads it.
//   Used      already consumed this run. Forgotten when the scene reloads.
//
// A cheat can be used only if it is unlocked AND selected AND not used yet.
public class CheatInventory : MonoBehaviour
{
    [Tooltip("How many cheats can be brought on one run.")]
    [SerializeField] int maxSelected = 3;

    const string UnlockedKey = "cheats.unlocked";
    const string SelectedKey = "cheats.selected";

    readonly HashSet<CheatType> unlocked = new HashSet<CheatType>();
    readonly List<CheatType> selected = new List<CheatType>();   // in loadout order
    readonly HashSet<CheatType> used = new HashSet<CheatType>();

    public IReadOnlyList<CheatType> Selected => selected;
    public int MaxSelected => maxSelected;

    // Raised whenever the unlocked or selected cheats change, so a loadout screen can refresh.
    public event Action Changed;

    void Awake()
    {
        Load();
    }

    public bool IsUnlocked(CheatType cheat) => unlocked.Contains(cheat);
    public bool IsSelected(CheatType cheat) => selected.Contains(cheat);
    public bool IsUsed(CheatType cheat) => used.Contains(cheat);

    // The question that matters during a run.
    public bool IsAvailable(CheatType cheat) => IsUnlocked(cheat) && IsSelected(cheat) && !IsUsed(cheat);

    // Gives the player a cheat for good. Returns false if they already had it.
    public bool Unlock(CheatType cheat)
    {
        if (!unlocked.Add(cheat)) return false;
        Save();
        return true;
    }

    // Unlocks a random cheat the player doesn't own yet. Returns null if they own them all.
    public CheatType? UnlockRandom()
    {
        List<CheatType> locked = new List<CheatType>();
        foreach (CheatType cheat in Enum.GetValues(typeof(CheatType)))
        {
            if (!unlocked.Contains(cheat)) locked.Add(cheat);
        }
        if (locked.Count == 0) return null;

        CheatType pick = locked[UnityEngine.Random.Range(0, locked.Count)];
        Unlock(pick);
        return pick;
    }

    // Brings an unlocked cheat on this run. Fails if it is locked, already brought, or the slots are full.
    public bool Select(CheatType cheat)
    {
        if (!IsUnlocked(cheat) || IsSelected(cheat) || selected.Count >= maxSelected) return false;
        selected.Add(cheat);
        Save();
        return true;
    }

    public bool Deselect(CheatType cheat)
    {
        if (!selected.Remove(cheat)) return false;
        Save();
        return true;
    }

    // ChessGame calls this when a cheat is used. It can't be used again this run.
    public void MarkUsed(CheatType cheat)
    {
        used.Add(cheat);
    }

    // A new match starts: everything you brought is back, ready to use again.
    public void ClearUsed()
    {
        used.Clear();
        Changed?.Invoke();
    }

    // ---------- Saving ----------

    void Save()
    {
        PlayerPrefs.SetString(UnlockedKey, string.Join(",", unlocked));
        PlayerPrefs.SetString(SelectedKey, string.Join(",", selected));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    void Load()
    {
        unlocked.Clear();
        selected.Clear();

        foreach (CheatType cheat in ParseNames(PlayerPrefs.GetString(UnlockedKey, "")))
        {
            unlocked.Add(cheat);
        }
        foreach (CheatType cheat in ParseNames(PlayerPrefs.GetString(SelectedKey, "")))
        {
            bool allowed = unlocked.Contains(cheat) && !selected.Contains(cheat) && selected.Count < maxSelected;
            if (allowed) selected.Add(cheat);
        }
    }

    // Names that no longer exist (a cheat you removed from the game) are skipped.
    static List<CheatType> ParseNames(string text)
    {
        List<CheatType> result = new List<CheatType>();
        foreach (string name in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (Enum.TryParse(name, out CheatType cheat)) result.Add(cheat);
        }
        return result;
    }

    // ---------- Testing ----------
    // Right-click the component in the Inspector. Do this in EDIT mode, before pressing Play.

    [ContextMenu("Testing: unlock everything and bring the first cheats")]
    void TestUnlockEverything()
    {
        foreach (CheatType cheat in Enum.GetValues(typeof(CheatType)))
        {
            unlocked.Add(cheat);
            if (selected.Count < maxSelected && !selected.Contains(cheat)) selected.Add(cheat);
        }
        Save();
    }

    [ContextMenu("Testing: erase saved cheats")]
    void TestErase()
    {
        unlocked.Clear();
        selected.Clear();
        used.Clear();
        PlayerPrefs.DeleteKey(UnlockedKey);
        PlayerPrefs.DeleteKey(SelectedKey);
        Changed?.Invoke();
    }
}