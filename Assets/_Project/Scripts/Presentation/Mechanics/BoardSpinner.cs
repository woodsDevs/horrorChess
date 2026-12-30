using System.Collections;
using UnityEngine;

// Picks the player's colour and spins the whole board so that side faces the camera.
public class BoardSpinner : MonoBehaviour
{
    public enum SideMode { Random, AlwaysWhite, AlwaysBlack }

    [Tooltip("Centred on the board. Parent of the board model and boardOrigin.")]
    [SerializeField] Transform boardPivot;
    [Tooltip("True if White is nearest the camera in the editor, before any spinning.")]
    [SerializeField] bool whiteIsNearCamera = true;
    [SerializeField] SideMode sideMode = SideMode.Random; // force a side while testing

    [Header("Spin")]
    [SerializeField] float delay = 0.5f;
    [SerializeField] float seconds = 4f;
    [SerializeField] int extraFullSpins = 2;   // suspense before it lands
    [SerializeField] float spinHeight = 0.5f;  // world units above the resting position
    [Tooltip("Higher = quicker start and a longer, slower finish. 2 is symmetrical.")]
    [SerializeField, Range(2f, 6f)] float slowDown = 4f;
    [SerializeField] ChessAudio audioFx;       // optional

    Quaternion homeRotation;
    Vector3 homePosition;
    float angle;   // how far the board is currently turned from home

    public Transform Pivot => boardPivot;

    void Awake()
    {
        if (boardPivot == null)
        {
            Debug.LogError("BoardSpinner: assign Board Pivot.", this);
            return;
        }
        homeRotation = boardPivot.localRotation;
        homePosition = boardPivot.localPosition;
    }

    // True means the player is White.
    public bool RollSide()
    {
        if (sideMode == SideMode.AlwaysWhite) return true;
        if (sideMode == SideMode.AlwaysBlack) return false;
        return Random.value < 0.5f;
    }

    public IEnumerator Spin(bool playerIsWhite)
    {
        if (boardPivot == null) yield break;

        yield return new WaitForSeconds(delay);
        if (audioFx != null) audioFx.PlayBoardTurn();

        // An absolute target, so repeated matches never drift or flip the wrong way.
        float target = playerIsWhite == whiteIsNearCamera ? 0f : 180f;
        float start = angle;
        float end = start + 360f * extraFullSpins + Mathf.Repeat(target - start, 360f);
        float duration = Mathf.Max(seconds, 0.01f);

        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            float progress = Ease(time / duration);

            float a = Mathf.Lerp(start, end, progress);
            boardPivot.localRotation = homeRotation * Quaternion.Euler(0f, a, 0f);

            // Rises as it speeds up, then settles back down as it slows.
            float height = Mathf.Sin(progress * Mathf.PI) * spinHeight;
            boardPivot.localPosition = homePosition + Vector3.up * height;

            yield return null;
        }

        angle = target;
        boardPivot.localRotation = homeRotation * Quaternion.Euler(0f, angle, 0f);
        boardPivot.localPosition = homePosition;
    }

    // Goes from 0 to 1: eases in quickly, then takes a long time to come to rest.
    float Ease(float t)
    {
        return 1f - Mathf.Pow(1f - t, slowDown) * (1f + slowDown * t);
    }
}