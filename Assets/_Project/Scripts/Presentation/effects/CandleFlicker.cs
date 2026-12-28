using System.Collections;
using UnityEngine;

// A soft flame flicker for one candle, which can also be blown out or made to burn brighter.
// Put it on the candle, on or above its Point Light.
// The light's Mode must be Realtime or Mixed. Baked lights can't change while the game runs.
public class CandleFlicker : MonoBehaviour
{
    [Header("Flame")]
    [Tooltip("Found automatically in this object's children if left empty.")]
    [SerializeField] Light flameLight;
    [Tooltip("Optional. Particle flames to stop when the candle goes out.")]
    [SerializeField] ParticleSystem[] flameParticles;
    [Tooltip("Optional. Flame models or sprites to hide when the candle goes out.")]
    [SerializeField] GameObject[] flameObjects;
    [Tooltip("Optional. A puff of smoke created when the candle goes out.")]
    [SerializeField] GameObject smokePrefab;

    [Header("Flicker")]
    [Tooltip("0.12 means the brightness wobbles up to 12% either way. Keep it low for a soft flicker.")]
    [Range(0f, 0.5f)] [SerializeField] float flickerAmount = 0.12f;
    [SerializeField] float flickerSpeed = 1.5f;

    [Header("Brighter / blow out")]
    [Tooltip("How fast the light changes to a new brightness (multiplier per second).")]
    [SerializeField] float brightnessChangeSpeed = 1.2f;
    [SerializeField] float blowOutSeconds = 0.12f;
    [Tooltip("Each candle waits a random moment up to this long, so they don't all vanish on the exact same frame.")]
    [SerializeField] float blowOutJitter = 0.08f;

    float baseIntensity;
    float noiseSeed;
    float boost = 1f;         // 1 = normal, above 1 = burning brighter
    float boostTarget = 1f;
    float fade = 1f;          // 1 = lit, 0 = out
    bool isOut;
    bool blowingOut;

    void Awake()
    {
        if (flameLight == null) flameLight = GetComponentInChildren<Light>();
        if (flameLight == null)
        {
            Debug.LogError("CandleFlicker: no Light found on " + name + " or its children.", this);
            enabled = false;
            return;
        }

        baseIntensity = flameLight.intensity;
        noiseSeed = Random.value * 100f;   // so every candle flickers differently
    }

    void Update()
    {
        if (isOut) return;

        boost = Mathf.MoveTowards(boost, boostTarget, brightnessChangeSpeed * Time.deltaTime);

        float noise = Mathf.PerlinNoise(noiseSeed, Time.time * flickerSpeed) * 2f - 1f;   // -1 to 1
        flameLight.intensity = baseIntensity * boost * fade * (1f + noise * flickerAmount);
    }

    // Makes the flame burn brighter, for example 1.8 for 80% brighter.
    public void BurnBrighter(float multiplier)
    {
        if (!isOut && !blowingOut) boostTarget = multiplier;
    }

    public void BlowOut()
    {
        if (isOut || blowingOut) return;
        StartCoroutine(BlowOutRoutine());
    }
 // Lights the candle again for a new match.
    public void Relight()
    {
        StopAllCoroutines();   // in case it was in the middle of going out
        isOut = false;
        blowingOut = false;
        fade = 1f;
        boost = 1f;
        boostTarget = 1f;

        flameLight.enabled = true;
        foreach (ParticleSystem flame in flameParticles) flame.Play(true);
        foreach (GameObject flameObject in flameObjects) flameObject.SetActive(true);
    }
    IEnumerator BlowOutRoutine()
    {
        blowingOut = true;
        yield return new WaitForSeconds(Random.Range(0f, blowOutJitter));

        // The light drops to nothing in a blink.
        float duration = Mathf.Max(blowOutSeconds, 0.01f);
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            fade = 1f - time / duration;
            yield return null;
        }

        isOut = true;
        flameLight.enabled = false;
        foreach (ParticleSystem flame in flameParticles) flame.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        foreach (GameObject flameObject in flameObjects) flameObject.SetActive(false);
        if (smokePrefab != null) Instantiate(smokePrefab, flameLight.transform.position, Quaternion.identity);
    }
}