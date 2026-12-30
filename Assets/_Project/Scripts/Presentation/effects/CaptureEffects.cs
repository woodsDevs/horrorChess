using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;


// Plays the "juice" when a piece is captured: smoke, flying shards,
// a camera shake, a sound and a tiny freeze-frame at the moment of impact.
public class CaptureEffects : MonoBehaviour
{
    [Header("Optional references")]
    [SerializeField] CameraLook cameraLook;    // for the camera shake
    [SerializeField] AudioClip captureSound;

    [Header("Smoke")]
    [SerializeField] GameObject smokePrefab;   // a effect graph system 
    [SerializeField] float smokeLifetime = 1.5f; // at least the longest particle lifetime

    [Header("Shards")]
    [SerializeField] GameObject shardPrefab;   // optional broken-piece model. Leave empty to use small cubes.
    [SerializeField] int shardCount = 14;
    [SerializeField] float shardSize = 0.08f;  // world units, scale with your square size
    [SerializeField] float shardSpeed = 2f;

    [Header("Impact")]
    [SerializeField] float shakeStrength = 1.5f; // degrees
    [SerializeField] float shakeDuration = 0.25f;
    [SerializeField] float hitStopTime = 0.07f;  // seconds of near-freeze, 0 to turn off

    [Header("Vignette pulse")]
    [SerializeField] Volume globalVolume;           // drag your Global Volume here
    [SerializeField] float vignettePeak = 0.55f;    // 0 to 1
    [SerializeField] float vignetteFadeTime = 0.5f; // seconds to settle back

    Vignette vignette;
    float vignetteBase;
    Coroutine vignetteRoutine;
    void Awake()
    {
        // Find the camera's CameraLook automatically if the slot was left empty
        if (cameraLook == null && Camera.main != null)
            cameraLook = Camera.main.GetComponent<CameraLook>();
        if (globalVolume != null)
        {
            // .profile gives this scene its own copy, so the asset on disk is never changed
            if (globalVolume.profile.TryGet(out vignette))
                vignetteBase = vignette.intensity.value;
            else
                Debug.LogWarning("CaptureEffects: the Volume has no Vignette override.");
        }
    }
    // Use this instead of Destroy(captured.view).
    // Yield it from a coroutine so the game waits for the freeze-frame.
    public IEnumerator Play(GameObject capturedView)
    {
        if (cameraLook == null) Debug.LogWarning("CaptureEffects: no CameraLook found, so there will be no shake."); //DEBUG REMOVE LATER

        Vector3 position = capturedView.transform.position;
        float floorY = position.y; // pieces stand on the board, so this is the board height

        SpawnShards(capturedView, floorY);

        if (smokePrefab != null)
        {
            GameObject smoke = Instantiate(smokePrefab, position, Quaternion.identity);
            Destroy(smoke, smokeLifetime);
        }
        if (captureSound != null) AudioSource.PlayClipAtPoint(captureSound, position);
        if (cameraLook != null) cameraLook.Shake(shakeStrength, shakeDuration);
        if (vignette != null)
        {
            if (vignetteRoutine != null) StopCoroutine(vignetteRoutine);
            vignetteRoutine = StartCoroutine(PulseVignette());
        }
        Destroy(capturedView);

        yield return HitStop();
    }

    // Slows time to almost nothing for a moment, so the hit feels heavy
    IEnumerator HitStop()
    {
        if (hitStopTime <= 0f) yield break;

        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(hitStopTime);
        Time.timeScale = 1f;
    }
    // Snaps to the peak, then eases back to the normal value
    IEnumerator PulseVignette()
    {
        float time = 0f;
        while (time < vignetteFadeTime)
        {
            time += Time.unscaledDeltaTime; // unscaled, because HitStop slows Time.timeScale
            float t = 1f - Mathf.Clamp01(time / vignetteFadeTime);
            vignette.intensity.Override(Mathf.Lerp(vignetteBase, vignettePeak, t * t));
            yield return null;
        }
        vignette.intensity.Override(vignetteBase);
    }
    // Safety: never leave the game stuck in slow motion
    void OnDestroy()
    {
        Time.timeScale = 1f;
        if (vignette != null) vignette.intensity.Override(vignetteBase);
    }

    // ---------- Shards ----------

    void SpawnShards(GameObject pieceView, float floorY)
    {
        Renderer[] renderers = pieceView.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        // The box around the whole piece, shards start somewhere inside it
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);

        // Cubes use the piece's own material, so white pieces break into white shards
        Material pieceMaterial = renderers[0].sharedMaterial;

        for (int i = 0; i < shardCount; i++)
        {
            GameObject shard = CreateShard(pieceMaterial);

            Vector3 start = bounds.center + new Vector3(
                Random.Range(-bounds.extents.x, bounds.extents.x),
                Random.Range(-bounds.extents.y, bounds.extents.y),
                Random.Range(-bounds.extents.z, bounds.extents.z));

            shard.transform.position = start;
            shard.transform.rotation = Random.rotation;
            shard.transform.localScale = new Vector3(
                Random.Range(0.5f, 1.2f),
                Random.Range(0.5f, 1.2f),
                Random.Range(0.5f, 1.2f)) * shardSize;

            // Fly outward from the middle of the piece, with an upward kick
            Vector3 outward = new Vector3(start.x - bounds.center.x, 0f, start.z - bounds.center.z).normalized;
            Vector3 velocity = outward * Random.Range(0.5f, 1f) * shardSpeed
                             + Vector3.up * Random.Range(0.6f, 1.2f) * shardSpeed;

            StartCoroutine(FlyShard(shard.transform, velocity, floorY));
        }
    }

    GameObject CreateShard(Material material)
    {
        if (shardPrefab != null) return Instantiate(shardPrefab);

        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(cube.GetComponent<Collider>());
        cube.GetComponent<Renderer>().sharedMaterial = material;
        return cube;
    }

    // Simple fake physics: gravity, a bounce off the board, spin, then shrink away.
    // No colliders or rigidbodies needed.
    IEnumerator FlyShard(Transform shard, Vector3 velocity, float floorY)
    {
        float lifetime = Random.Range(0.9f, 1.7f);
        Vector3 startScale = shard.localScale;
        Vector3 spin = Random.insideUnitSphere * 540f;
        float time = 0f;

        while (time < lifetime)
        {
            time += Time.deltaTime;

            velocity += Physics.gravity * Time.deltaTime;
            shard.position += velocity * Time.deltaTime;
            shard.Rotate(spin * Time.deltaTime);

            // Bounce off the board
            if (shard.position.y < floorY && velocity.y < 0f)
            {
                Vector3 pos = shard.position;
                pos.y = floorY;
                shard.position = pos;

                velocity.y *= -0.35f;
                velocity.x *= 0.7f;
                velocity.z *= 0.7f;
            }

            // Shrink to nothing over the last part of its life
            float shrink = Mathf.InverseLerp(lifetime * 0.6f, lifetime, time);
            shard.localScale = startScale * (1f - shrink);

            yield return null;
        }

        Destroy(shard.gameObject);
    }
}