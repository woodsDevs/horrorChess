using System;
using System.Collections;
using UnityEngine;

// Put this on each enemy prefab. It knows how to arrive, die, and jump-scare the player.
// With an Animator it fires triggers. Without one it falls back to simple code animation,
// so you can test the whole flow before any animation exists.
public class BotActor : MonoBehaviour
{
    [Header("Animator (optional)")]
    [SerializeField] Animator animator;
    [SerializeField] string enterTrigger = "Enter";
    [SerializeField] string dieTrigger = "Die";
    [SerializeField] string jumpScareTrigger = "JumpScare";

    [Header("Timing")]
    [Tooltip("How long to wait for each animation before the game moves on.")]
    [SerializeField] float enterSeconds = 1.2f;
    [SerializeField] float dieSeconds = 2f;
    [SerializeField] float jumpScareSeconds = 1.5f;

    [Header("Used when there is no Animator")]
    [SerializeField] float sinkDistance = 1f;
    [Tooltip("How close to the camera the lunge ends.")]
    [SerializeField] float lungeStopDistance = 0.8f;
    [SerializeField] float lungeScale = 1.4f;
    [SerializeField] float lungeSeconds = 0.25f;

    [Header("Extras")]
    [Tooltip("Optional. Smoke or sparks created when it dies.")]
    [SerializeField] GameObject deathEffectPrefab;

    // The enemy arrives and takes its seat.
    public IEnumerator Enter()
    {
        if (animator != null)
        {
            animator.SetTrigger(enterTrigger);
            yield return new WaitForSeconds(enterSeconds);
            yield break;
        }

        // No animator: grow in from nothing.
        Vector3 fullScale = transform.localScale;
        yield return Tween(enterSeconds, k => transform.localScale = fullScale * k);
        transform.localScale = fullScale;
    }

    // The enemy dies. The caller removes it afterwards.
    public IEnumerator Die()
    {
        if (deathEffectPrefab != null) Instantiate(deathEffectPrefab, transform.position, Quaternion.identity);

        if (animator != null)
        {
            animator.SetTrigger(dieTrigger);
            yield return new WaitForSeconds(dieSeconds);
            yield break;
        }

        // No animator: sink into the table while shrinking away.
        Vector3 startPosition = transform.position;
        Vector3 startScale = transform.localScale;
        yield return Tween(dieSeconds, k =>
        {
            transform.position = startPosition + Vector3.down * (sinkDistance * k);
            transform.localScale = startScale * (1f - k);
        });
    }

    // The enemy lunges at the player. Pass the camera as the target.
    public IEnumerator JumpScare(Transform target)
    {
        Debug.Log("JumpScare called", this);
        
        if (target != null) transform.rotation = Quaternion.LookRotation(target.position - transform.position);

        if (animator != null)
        {
            animator.SetTrigger(jumpScareTrigger);
            yield return new WaitForSeconds(jumpScareSeconds);
            yield break;
        }

        if (target == null)
        {
            yield return new WaitForSeconds(jumpScareSeconds);
            yield break;
        }

        // No animator: slam toward the camera, fast at first, growing as it comes.
        Vector3 start = transform.position;
        Vector3 startScale = transform.localScale;
        Vector3 awayFromCamera = (start - target.position).normalized;
        Vector3 end = target.position + awayFromCamera * lungeStopDistance;

        float lunge = Mathf.Min(lungeSeconds, jumpScareSeconds);
        yield return Tween(lunge, k =>
        {
            float fast = 1f - (1f - k) * (1f - k);   // starts quickly, settles
            transform.position = Vector3.Lerp(start, end, fast);
            transform.localScale = startScale * Mathf.Lerp(1f, lungeScale, fast);
        });

        // Stay there, in the player's face, for the rest of the time.
        yield return new WaitForSeconds(Mathf.Max(0f, jumpScareSeconds - lunge));
        transform.position = start;
        transform.localScale = startScale;
    }

    // Runs apply(0..1) smoothly over the given time.
    IEnumerator Tween(float seconds, Action<float> apply)
    {
        float duration = Mathf.Max(seconds, 0.01f);
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            apply(Mathf.SmoothStep(0f, 1f, time / duration));
            yield return null;
        }
        apply(1f);
    }
}