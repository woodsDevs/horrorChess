using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Draws a BloodMeter on a Canvas. Works with a plain placeholder bar today, and with
// Aseprite art later, either as a Filled image or as a set of drawn frames.
public class BloodMeterUI : MonoBehaviour
{
    [SerializeField] BloodMeter meter;

    [Header("Images")]
    [Tooltip("The blood. Set its Image Type to Filled (it needs a sprite, even a plain white square).")]
    [SerializeField] Image fill;
    [Tooltip("Optional. A paler Filled image BEHIND the fill. It drains slowly, so you can see how much you just lost.")]
    [SerializeField] Image trail;
    [Tooltip("Optional. Shows the number.")]
    [SerializeField] TMP_Text valueText;

    [Header("Aseprite frames (optional)")]
    [Tooltip("Frames from EMPTY (first) to FULL (last). When set, they replace the Filled look; set the fill image's Type to Simple.")]
    [SerializeField] Sprite[] frames;

    [Header("Feel")]
    [Tooltip("How fast the blood moves, as a fraction of the whole bar per second.")]
    [SerializeField] float fillSpeed = 2f;
    [SerializeField] float trailSpeed = 0.35f;
    [SerializeField] Color flashColor = Color.white;
    [SerializeField] float flashFadeSpeed = 4f;
    [SerializeField] float shakePixels = 6f;
    [SerializeField] float shakeSeconds = 0.25f;

    float shown;        // the fraction currently drawn, 0 to 1
    float trailShown;
    float flash;        // 1 right after losing blood, fades to 0
    float shakeLeft;
    Color baseColor;
    RectTransform rect;
    Vector2 restPosition;

    void Start()
    {
        rect = transform as RectTransform;
        restPosition = rect.anchoredPosition;
        baseColor = fill.color;

        shown = meter.Normalized;
        trailShown = shown;
        meter.Changed += OnChanged;

        UpdateText(meter.Current);
        Draw();
    }

    void OnDestroy()
    {
        if (meter != null) meter.Changed -= OnChanged;
    }

    void OnChanged(float current, float change)
    {
        UpdateText(current);
        if (change < 0f)
        {
            flash = 1f;
            shakeLeft = shakeSeconds;
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;   // not slowed down by the capture hit-stop

        shown = Mathf.MoveTowards(shown, meter.Normalized, fillSpeed * dt);

        // The trail catches down slowly after a loss, and rises with the fill after a gain.
        trailShown = trailShown < shown ? shown : Mathf.MoveTowards(trailShown, shown, trailSpeed * dt);

        flash = Mathf.MoveTowards(flash, 0f, flashFadeSpeed * dt);
        fill.color = Color.Lerp(baseColor, flashColor, flash);

        shakeLeft = Mathf.Max(0f, shakeLeft - dt);
        float shakeAmount = shakePixels * (shakeLeft / Mathf.Max(shakeSeconds, 0.01f));
        rect.anchoredPosition = restPosition + Random.insideUnitCircle * shakeAmount;

        Draw();
    }

    void Draw()
    {
        if (frames != null && frames.Length > 0)
            fill.sprite = frames[Mathf.RoundToInt(shown * (frames.Length - 1))];
        else
            fill.fillAmount = shown;

        if (trail != null) trail.fillAmount = trailShown;
    }

    void UpdateText(float current)
    {
        if (valueText != null) valueText.text = Mathf.CeilToInt(current).ToString();
    }
}