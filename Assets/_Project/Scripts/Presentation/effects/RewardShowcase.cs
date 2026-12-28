using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Shows a newly learned cheat floating and rotating in front of the player, with its name and
// description, until the player clicks. It reuses your CheatItem prefabs, so it always matches
// what sits on the shelf.
//
// Setup: make an empty object as a CHILD OF THE CAMERA, about 1 to 1.5 units in front of it,
// and drag it into "Anchor". Drag in the same CheatItem prefabs the shelf uses.
public class RewardShowcase : MonoBehaviour
{
    [Tooltip("An empty object in front of the camera (make it a child of the camera).")]
    [SerializeField] Transform anchor;
    [Tooltip("The same CheatItem prefabs the shelf uses, one per cheat.")]
    [SerializeField] CheatItem[] prefabs;
    [Tooltip("How much bigger than on the table it appears.")]
    [SerializeField] float scale = 2.5f;
    [SerializeField] float appearSeconds = 0.5f;
    [SerializeField] float disappearSeconds = 0.4f;
    [Tooltip("The player can't skip it before this long.")]
    [SerializeField] float minSeconds = 1f;
    [Tooltip("Safety: it moves on by itself after this long, even if there is no click.")]
    [SerializeField] float maxSeconds = 15f;
    [Tooltip("Optional. Any text, for example 'Click to continue'. Shown while the cheat is on screen.")]
    [SerializeField] TMP_Text hint;
    [Tooltip("Found automatically if left empty.")]
    [SerializeField] ChessAudio audioFx;

    public IEnumerator Show(CheatType cheat)
    {
        CheatItem prefab = FindPrefab(cheat);
        if (prefab == null || anchor == null)
        {
            Debug.LogWarning("RewardShowcase: nothing to show for " + cheat + " (missing prefab or anchor).");
            yield break;
        }
        if (audioFx == null) audioFx = FindFirstObjectByType<ChessAudio>();

        CheatItem item = Instantiate(prefab, anchor.position, anchor.rotation, anchor);
        item.BeginShowcase();   // it spins and shows its name, and ignores hovering and clicks

        Vector3 fullScale = item.transform.localScale * scale;
        if (audioFx != null) audioFx.PlayCheatLearned();

        // Grows in.
        yield return Scale(item.transform, Vector3.zero, fullScale, appearSeconds);
        if (hint != null) hint.gameObject.SetActive(true);

        // Waits for a click.
        float waited = 0f;
        bool clicked = false;
        while (waited < maxSeconds && !(clicked && waited >= minSeconds))
        {
            waited += Time.unscaledDeltaTime;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) clicked = true;
            yield return null;
        }

        if (hint != null) hint.gameObject.SetActive(false);

        // Shrinks away.
        yield return Scale(item.transform, fullScale, Vector3.zero, disappearSeconds);
        Destroy(item.gameObject);
    }

    IEnumerator Scale(Transform target, Vector3 from, Vector3 to, float seconds)
    {
        float duration = Mathf.Max(seconds, 0.01f);
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            target.localScale = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, time / duration));
            yield return null;
        }
        target.localScale = to;
    }

    CheatItem FindPrefab(CheatType cheat)
    {
        foreach (CheatItem prefab in prefabs)
        {
            if (prefab != null && prefab.Cheat == cheat) return prefab;
        }
        return null;
    }
}