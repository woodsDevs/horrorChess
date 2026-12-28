using System;
using UnityEngine;

// The player's blood: the stake of the game. It holds the number and announces changes.
// knows nothing about chess or UI. ChessGame decides what drains it, BloodMeterUI draws it.
public class BloodMeter : MonoBehaviour
{
    [SerializeField] float max = 100f;
    [Range(0f, 1f)] [SerializeField] float startFraction = 1f;

    public float Current { get; private set; }
    public float Max => max;

    // 0 = empty, 1 = full. Handy later for speeding up a heartbeat sound as blood drops.
    public float Normalized => max > 0f ? Current / max : 0f;

    // Raised with (new amount, change). The change is negative when blood is lost.
    public event Action<float, float> Changed;

    // Raised once, when the blood reaches zero.
    public event Action Emptied;

    void Awake()
    {
        Current = max * startFraction;
    }
    // For perks that give more blood: raises the maximum, and the current amount with it.
    public void IncreaseMax(float amount)
    {
        max += amount;
        if (Current <= 0f) return;

        Current += amount;
        Changed?.Invoke(Current, amount);
    }

    // A new match: back to a full meter (including any extra maximum from perks) and alive again.
    public void Refill()
    {
        float before = Current;
        Current = max * startFraction;
        if (Current != before) Changed?.Invoke(Current, Current - before);
    }

    public void Lose(float amount) => Change(-amount);
    public void Restore(float amount) => Change(amount);

    void Change(float delta)
    {
        if (Current <= 0f) return;   // already bled out, nothing more can change

        float before = Current;
        Current = Mathf.Clamp(Current + delta, 0f, max);
        if (Current == before) return;

        Changed?.Invoke(Current, Current - before);
        if (Current <= 0f) Emptied?.Invoke();
    }
}