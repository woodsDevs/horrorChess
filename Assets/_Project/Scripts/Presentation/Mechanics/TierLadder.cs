using System;
using System.Collections.Generic;
using UnityEngine;

// One rung of the ladder: an aspect of Death of a certain strength, and the cheat you learn
// the first time you beat him.
[Serializable]
public class EnemyTier
{
    public string name = "Death";
    [Range(200, 3200)] public int rating = 200;
    [Tooltip("Tick if beating this tier teaches a cheat.")]
    public bool givesReward = true;
    public CheatType reward;
    [TextArea] public string introLine;   // optional: what Death says before the match
    [Tooltip("Optional. The enemy that sits across the table for this tier (needs a BotActor). Empty = the stage's default enemy.")]
    public BotActor enemyPrefab;
}

// The campaign: a list of tiers from weakest to strongest. Beat one to open the next.
// It remembers progress between sessions, and teaches the reward cheat on the first win.
public class TierLadder : MonoBehaviour
{
    [Tooltip("Needed to teach the reward cheats.")]
    [SerializeField] CheatInventory cheats;
    [SerializeField] EnemyTier[] tiers;

    const string BeatenKey = "ladder.beaten";
    const string CurrentKey = "ladder.current";

    readonly HashSet<int> beaten = new HashSet<int>();
    int current;

    public int Count => tiers.Length;
    public int CurrentIndex => current;
    public EnemyTier CurrentTier => tiers[current];
    public EnemyTier GetTier(int index) => tiers[index];

    // Raised whenever progress or the chosen tier changes, so a tier-select screen can refresh.
    public event Action Changed;

    void Awake()
    {
        if (tiers == null || tiers.Length == 0)
        {
            Debug.LogError("TierLadder: add at least one tier.", this);
            return;
        }
        Load();
    }

    public bool IsBeaten(int index) => beaten.Contains(index);

    // The first tier is always open. Each later one opens when the tier before it is beaten.
    public bool IsOpen(int index)
    {
        if (index < 0 || index >= tiers.Length) return false;
        return index == 0 || beaten.Contains(index - 1);
    }

    // Chooses which tier to fight next. Fails if it isn't open yet.
    public bool Select(int index)
    {
        if (!IsOpen(index)) return false;
        current = index;
        Save();
        return true;
    }

    // Call this when the player checkmates Death. Returns the cheat just learned,
    // or null if there was nothing new (a replayed tier, a tier with no reward, a cheat already owned).
    public CheatType? CompleteCurrent()
    {
        bool firstWin = beaten.Add(current);

        CheatType? learned = null;
        EnemyTier tier = tiers[current];
        if (firstWin && tier.givesReward && cheats != null && cheats.Unlock(tier.reward))
        {
            learned = tier.reward;
            cheats.Select(tier.reward);   // bring it along if there is a free slot (a loadout screen can change this later)
        }

        current = FirstUnbeaten();
        Save();
        return learned;
    }

    // The furthest tier you can fight that you haven't beaten. Stays on the last tier once all are beaten.
    int FirstUnbeaten()
    {
        for (int i = 0; i < tiers.Length; i++)
        {
            if (!beaten.Contains(i)) return i;
        }
        return tiers.Length - 1;
    }

    // ---------- Saving ----------

    void Save()
    {
        PlayerPrefs.SetString(BeatenKey, string.Join(",", beaten));
        PlayerPrefs.SetInt(CurrentKey, current);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    void Load()
    {
        beaten.Clear();
        foreach (string part in PlayerPrefs.GetString(BeatenKey, "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(part, out int index) && index >= 0 && index < tiers.Length) beaten.Add(index);
        }

        int saved = PlayerPrefs.GetInt(CurrentKey, 0);
        current = IsOpen(saved) ? saved : 0;
    }

    // ---------- Starting ladder ----------

    // Fills in a starting ladder when you add the component (or choose Reset in the menu). Edit freely.
    // Only three cheats exist so far, so only the first three tiers have a reward.
    void Reset()
    {
        tiers = new[]
        {
            Tier("The Pallbearer",   200, CheatType.UndoTurn),
            Tier("The Gravedigger",  500, CheatType.ShowBestMove),
            Tier("The Undertaker",   800, CheatType.Transfusion),
            Tier("The Reaper",      1100),
            Tier("The Herald",      1400),
            Tier("The Warden",      1800),
            Tier("The Executioner", 2200),
            Tier("Death Himself",   3200),
        };
    }

    static EnemyTier Tier(string name, int rating, CheatType? reward = null)
    {
        return new EnemyTier { name = name, rating = rating, givesReward = reward.HasValue, reward = reward ?? default };
    }

    // ---------- Testing ----------

    [ContextMenu("Testing: erase ladder progress")]
    void TestErase()
    {
        beaten.Clear();
        current = 0;
        PlayerPrefs.DeleteKey(BeatenKey);
        PlayerPrefs.DeleteKey(CurrentKey);
        Changed?.Invoke();
    }

    [ContextMenu("Testing: mark every tier as beaten")]
    void TestBeatAll()
    {
        for (int i = 0; i < tiers.Length; i++) beaten.Add(i);
        Save();
    }
}