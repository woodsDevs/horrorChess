using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Add one entry for every cheat you build. ChessGame.TryUseCheat decides what each one does.
public enum CheatType { UndoTurn }

// Put this on every cheat item beside the board.
//   Hover: the item floats and shows what it does.
//   Click: ChessGame tries the cheat. If it works, the item is used up with a short animation.
//          If it can't be used right now (not your turn, nothing to undo...) the item shakes and stays.
//
// Setup per item:
//   Parent (this script + a Collider, slightly larger than the model)
//   └ Model (drag into "Visual", it is the part that floats and shrinks)
//   └ Label (optional world-space TextMeshPro text, drag into "Label")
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
    [Tooltip("Optional.")]
    [SerializeField] ChessAudio audioFx;
    [Tooltip("The model. It floats, spins and shrinks; this object and its collider stay put.")]
    [SerializeField] Transform visual;
    [Tooltip("Optional. A world-space TextMeshPro (3D) text that shows the title and description while hovering.")]
    [SerializeField] TMP_Text label;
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

    Vector3 visualRestPosition;
    Vector3 visualRestScale;
    float hover;          // 0 = resting, 1 = fully floating
    float denyShake;      // sideways wobble when the item can't be used
    bool wasHovered;
    bool used;

    [System.Obsolete]
    void Start()
    {
        if (cam == null) cam = Camera.main;
        if (game == null) game = FindFirstObjectByType<ChessGame>();

        if (GetComponent<Collider>() == null)
            Debug.LogError("CheatItem: " + name + " needs a Collider on the same object, or it can't be hovered.", this);

        if (visual == null)
        {
            visual = transform;
            Debug.LogWarning("CheatItem: " + name + " has no Visual set. Hovering may flicker at its edges.", this);
        }

        visualRestPosition = visual.localPosition;
        visualRestScale = visual.localScale;

        if (label != null)
        {
            label.text = "<b>" + title + "</b>\n" + description;
            label.alpha = 0f;
        }
    }

    void Update()
    {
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

        UpdateLabel(hovered, dt);

        if (hovered && Mouse.current.leftButton.wasPressedThisFrame) Click();
    }

    bool PointerIsOverItem()
    {
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, 100f, hoverMask)) return false;
        return hit.collider.transform.IsChildOf(transform);
    }

    void UpdateLabel(bool hovered, float dt)
    {
        if (label == null) return;

        label.alpha = Mathf.MoveTowards(label.alpha, hovered ? 1f : 0f, labelFadeSpeed * dt);
        label.transform.rotation = cam.transform.rotation;   // always readable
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
            if (label != null) label.alpha = Mathf.Max(0f, 1f - k * 4f);

            yield return null;
        }

        Destroy(gameObject);
    }
}