using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Add one entry for every cheat you build. ChessGame.ApplyCheat decides what each one does.
// The NAMES are saved on disk, so don't rename an entry after players have unlocked it.
public enum CheatType { UndoTurn, ShowBestMove, Transfusion }

// Put this on every cheat item beside the board.
//   Hover: the item floats and shows what it does.
//   Click: ChessGame tries the cheat. If it works, the item is used up with a short animation.
//          If it can't be used right now (not your turn, nothing to undo...) the item shakes and stays.
//
// Setup per item:
//   Parent (this script + a Collider, slightly larger than the model)
//   └ Model (drag into "Visual", it is the part that floats and shrinks)
//   └ Title (optional world-space TextMeshPro text, drag into "Title Label")
//   └ Description (optional second TextMeshPro text, drag into "Description Label")
// The collider stays on the parent so it doesn't move while the model floats. Otherwise the
// item would flicker between hovered and not hovered at its edges.
public class CheatItem : MonoBehaviour
{
    [Header("What it does")]
    [SerializeField] CheatType cheat;
    [SerializeField] string title = "Undo";
    [TextArea] [SerializeField] string description = "Take back your last move and Death's reply.";

    [Header("References")]
    [Tooltip("Found automatically if left empty.")]
    [SerializeField] ChessGame game;
    [Tooltip("Optional. Found automatically if left empty.")]
    [SerializeField] ChessAudio audioFx;
    [Tooltip("The model. It floats, spins and shrinks; this object and its collider stay put.")]
    [SerializeField] Transform visual;
    [Tooltip("Optional. A world-space TextMeshPro (3D) text for the title. Give it the bigger font size.")]
    [SerializeField] TMP_Text titleLabel;
    [Tooltip("Optional. A second world-space TextMeshPro (3D) text for the description. Give it a smaller font size.")]
    [SerializeField] TMP_Text descriptionLabel;
    [Tooltip("Found automatically (Main Camera) if left empty.")]
    [SerializeField] Camera cam;
    [SerializeField] LayerMask hoverMask = ~0;

    [Header("Hover")]
    [SerializeField] float hoverHeight = 0.25f;
    [SerializeField] float hoverSpeed = 6f;       // how quickly it rises and settles
    [SerializeField] float hoverScale = 1.1f;
    [SerializeField] float bobHeight = 0.03f;
    [SerializeField] float bobSpeed = 2.5f;
    [SerializeField] float labelFadeSpeed = 8f;

    [Header("Use")]
    [SerializeField] float useSeconds = 0.6f;
    [SerializeField] float useRise = 0.6f;
    [SerializeField] float useSpinSpeed = 720f;   // degrees per second
    [Tooltip("Optional. Smoke or sparks created when it is used.")]
    [SerializeField] GameObject useEffectPrefab;

    public CheatType Cheat => cheat;
    public string Title => title;
    public string Description => description;

    [Header("Reward showcase")]
    [Tooltip("How fast the model spins when it is shown as a newly learned cheat.")]
    [SerializeField] float showcaseSpinSpeed = 90f;

    Vector3 visualRestPosition;
    Vector3 visualRestScale;
    float hover;          // 0 = resting, 1 = fully floating
    float denyShake;      // sideways wobble when the item can't be used
    bool wasHovered;
    bool used;
    bool showcase;        // true when RewardShowcase is displaying this item instead of the table using it

    [System.Obsolete]
    void Start()
    {
        if (cam == null) cam = Camera.main;
        if (game == null) game = FindFirstObjectByType<ChessGame>();
        if (audioFx == null) audioFx = FindFirstObjectByType<ChessAudio>();

        // Not unlocked, not brought on this run, or already used: this item isn't part of the run.
        if (!showcase && game != null && !game.IsCheatAvailable(cheat))
        {
            gameObject.SetActive(false);
            return;
        }

        if (GetComponent<Collider>() == null)
            Debug.LogError("CheatItem: " + name + " needs a Collider on the same object, or it can't be hovered.", this);

        if (visual == null)
        {
            visual = transform;
            Debug.LogWarning("CheatItem: " + name + " has no Visual set. Hovering may flicker at its edges.", this);
        }

        visualRestPosition = visual.localPosition;
        visualRestScale = visual.localScale;

        if (titleLabel != null)
        {
            titleLabel.text = title;
            titleLabel.alpha = 0f;
        }
        if (descriptionLabel != null)
        {
            descriptionLabel.text = description;
            descriptionLabel.alpha = 0f;
        }
    }

    // Used by RewardShowcase: the item just spins and shows its name and description.
    public void BeginShowcase()
    {
        showcase = true;
        foreach (Collider hitArea in GetComponentsInChildren<Collider>()) hitArea.enabled = false;
    }

    void UpdateShowcase()
    {
        float dt = Time.unscaledDeltaTime;
        if (visual != null) visual.Rotate(0f, showcaseSpinSpeed * dt, 0f, Space.Self);

        FadeLabel(titleLabel, 1f, labelFadeSpeed * dt);
        FadeLabel(descriptionLabel, 1f, labelFadeSpeed * dt);
    }

    void Update()
    {
        if (showcase)
        {
            UpdateShowcase();
            return;
        }

        if (used || Mouse.current == null) return;

        bool hovered = PointerIsOverItem();
        if (hovered && !wasHovered && audioFx != null) audioFx.PlayCheatHover();
        wasHovered = hovered;

        // Unscaled time, so the capture hit-stop doesn't freeze the items.
        float dt = Time.unscaledDeltaTime;
        hover = Mathf.MoveTowards(hover, hovered ? 1f : 0f, hoverSpeed * dt);
        float eased = Mathf.SmoothStep(0f, 1f, hover);

        float bob = Mathf.Sin(Time.unscaledTime * bobSpeed) * bobHeight * eased;
        visual.localPosition = visualRestPosition
                             + Vector3.up * (eased * hoverHeight + bob)
                             + Vector3.right * denyShake;
        visual.localScale = visualRestScale * Mathf.Lerp(1f, hoverScale, eased);

        UpdateLabels(hovered, dt);

        if (hovered && Mouse.current.leftButton.wasPressedThisFrame) Click();
    }

    bool PointerIsOverItem()
    {
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, 100f, hoverMask)) return false;
        return hit.collider.transform.IsChildOf(transform);
    }

    void UpdateLabels(bool hovered, float dt)
    {
        float target = hovered ? 1f : 0f;
        FadeLabel(titleLabel, target, labelFadeSpeed * dt);
        FadeLabel(descriptionLabel, target, labelFadeSpeed * dt);
    }

    void FadeLabel(TMP_Text text, float target, float step)
    {
        if (text == null) return;

        text.alpha = Mathf.MoveTowards(text.alpha, target, step);
        text.transform.rotation = cam.transform.rotation;   // always readable
    }

    void SetLabelAlpha(TMP_Text text, float alpha)
    {
        if (text != null) text.alpha = alpha;
    }

    void Click()
    {
        // The item is only used up if ChessGame says the cheat really happened.
        if (game == null || !game.TryUseCheat(cheat))
        {
            if (audioFx != null) audioFx.PlayCheatDenied();
            StartCoroutine(DenyRoutine());
            return;
        }

        used = true;
        if (audioFx != null) audioFx.PlayCheatUse();
        StartCoroutine(UseRoutine());
    }

    // A quick shake: "not now".
    IEnumerator DenyRoutine()
    {
        const float seconds = 0.25f;
        for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime)
        {
            denyShake = Mathf.Sin(time * 60f) * 0.04f * (1f - time / seconds);
            yield return null;
        }
        denyShake = 0f;
    }

    // Swells a little, rises and spins, then shrinks to nothing and is gone.
    IEnumerator UseRoutine()
    {
        Vector3 startPosition = visual.localPosition;
        Vector3 startScale = visual.localScale;
        if (useEffectPrefab != null) Instantiate(useEffectPrefab, visual.position, Quaternion.identity);

        float duration = Mathf.Max(useSeconds, 0.01f);
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            float k = time / duration;   // 0 to 1
            float scale = k < 0.25f
                ? Mathf.Lerp(1f, 1.25f, k / 0.25f)
                : Mathf.Lerp(1.25f, 0f, (k - 0.25f) / 0.75f);

            visual.localPosition = startPosition + Vector3.up * (useRise * Mathf.SmoothStep(0f, 1f, k));
            visual.localScale = startScale * scale;
            visual.Rotate(0f, useSpinSpeed * Time.unscaledDeltaTime, 0f, Space.Self);

            float labelAlpha = Mathf.Max(0f, 1f - k * 4f);
            SetLabelAlpha(titleLabel, labelAlpha);
            SetLabelAlpha(descriptionLabel, labelAlpha);

            yield return null;
        }

        Destroy(gameObject);
    }
}