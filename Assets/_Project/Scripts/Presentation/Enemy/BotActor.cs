using System;
using System.Collections;
using UnityEngine;

// Put this on each enemy prefab. It knows how to arrive, die, and jump-scare the player.
// With an Animator it fires triggers. Without one it falls back to simple code animation,
// so you can test the whole flow before any animation exists.
public class BotActor : MonoBehaviour
{
    [Header("Model fine tuning (set per prefab)")]
    [Tooltip("Added to the spawn rotation. Try Y = 180 if the model faces backwards, X = -90 if it lies down.")]
    [SerializeField] Vector3 rotationOffset;
    [Tooltip("Raises (+) or lowers (-) the model from its spawn point.")]
    [SerializeField] float heightOffset;
    [Tooltip("Code lunge only (no Animator). Usually negative, so the face rather than the feet reaches the camera.")]
    [SerializeField] float jumpScareHeightOffset;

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
    [Header("Jump scare aim")]
    [SerializeField] Transform face;              // drag in the head bone
    [SerializeField] float faceDistance = 0.5f;   // how far in front of the camera

    [Header("Used when there is no Animator")]
    [SerializeField] float sinkDistance = 1f;
    [Tooltip("How close to the camera the lunge ends.")]
    [SerializeField] float lungeStopDistance = 0.8f;
    [SerializeField] float lungeScale = 1.4f;
    [SerializeField] float lungeSeconds = 0.25f;

    [Header("Extras")]
    [Tooltip("Optional. Smoke or sparks created when it dies.")]
    [SerializeField] GameObject deathEffectPrefab;
    [SerializeField] float shakeAmount = 0.03f;   // position jitter
    [SerializeField] float shakeAngle = 4f;       // rotation jitter in degrees

    // Where the spawner put us, before any offsets.
    Vector3 spawnPosition;
    Quaternion spawnRotation;
    bool placed;

      void ApplyOffsets()
    {
        transform.position = spawnPosition + Vector3.up * heightOffset;
        transform.rotation = spawnRotation * Quaternion.Euler(rotationOffset);
    }

    // Lets you tweak the values in the Inspector during Play mode and see the result.
    void OnValidate()
    {
        if (Application.isPlaying && placed) ApplyOffsets();
    }

    // The enemy arrives and takes its seat.
    public IEnumerator Enter()
    {
        if (!placed)
        {
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            placed = true;
        }
        ApplyOffsets();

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
        if (animator != null) animator.SetTrigger(jumpScareTrigger);

        if (target == null)
        {
            yield return new WaitForSeconds(jumpScareSeconds);
            yield break;
        }

        Vector3 start = transform.position;
        Vector3 startScale = transform.localScale;
        Vector3 aimPoint = target.position + target.forward * faceDistance;
        Quaternion startRotation = transform.rotation;

        for (float time = 0f; time < jumpScareSeconds; time += Time.deltaTime)
        {
            float k = Mathf.Clamp01(time / Mathf.Max(lungeSeconds, 0.01f));
            float fast = 1f - (1f - k) * (1f - k);

            transform.localScale = startScale * Mathf.Lerp(1f, lungeScale, fast);

            // Where the root must be for the face to sit in front of the camera.
            Vector3 faceOffset = face != null ? face.position - transform.position : Vector3.zero;
            Vector3 end = aimPoint - faceOffset + target.up * jumpScareHeightOffset;

            transform.position = Vector3.Lerp(start, end, fast)
                                + UnityEngine.Random.insideUnitSphere * shakeAmount;
            transform.rotation = startRotation
                                * Quaternion.Euler(UnityEngine.Random.insideUnitSphere * shakeAngle);
            yield return null;
        }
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