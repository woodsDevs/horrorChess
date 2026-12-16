using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Lines up small copies of captured pieces beside the board, and remembers what was taken.
//
// Setup: make two empty objects (one for captured WHITE pieces, one for captured BLACK pieces)
// and put each where its first piece should stand. The red arrow is the direction a row grows,
// the blue arrow is where the next row starts, and the object's rotation is how the pieces face.
public class CapturedTray : MonoBehaviour
{
    [SerializeField] Transform whiteTray;
    [SerializeField] Transform blackTray;

    [SerializeField] float pieceScale = 0.5f;
    [SerializeField] float spacing = 0.35f;
    [SerializeField] int piecesPerRow = 8;
    [SerializeField] float popInSeconds = 0.25f;


    readonly List<GameObject> spawned = new List<GameObject>();
    // What has been taken so far, in capture order. Handy for a material score later.
    public List<PieceType> CapturedWhite = new List<PieceType>();
    public List<PieceType> CapturedBlack = new List<PieceType>();

    // Call this when a piece is captured. The prefab is the full-size model, shrunk for the tray.
    public void Add(PieceType type, bool isWhite, GameObject prefab)
    {
        List<PieceType> taken = isWhite ? CapturedWhite : CapturedBlack;
        int index = taken.Count;
        taken.Add(type);

        Transform tray = isWhite ? whiteTray : blackTray;
        if (tray == null || prefab == null) return;

        Vector3 slot = tray.position
                     + tray.right * ((index % piecesPerRow) * spacing)
                     + tray.forward * ((index / piecesPerRow) * spacing);

        GameObject copy = Instantiate(prefab, slot, tray.rotation);
        spawned.Add(copy);
        Vector3 finalScale = prefab.transform.localScale * pieceScale;
        StartCoroutine(PopIn(copy.transform, finalScale));
    }

    // Empties the tray, for example before the board is rebuilt after an undo.
    public void Clear()
    {
        foreach (GameObject copy in spawned)
        {
            if (copy != null) Destroy(copy);
        }
        spawned.Clear();
        CapturedWhite.Clear();
        CapturedBlack.Clear();
    }

    IEnumerator PopIn(Transform piece, Vector3 finalScale)
    {
        for (float time = 0f; time < popInSeconds; time += Time.deltaTime)
        {
            piece.localScale = finalScale * Mathf.SmoothStep(0f, 1f, time / popInSeconds);
            yield return null;
        }
        piece.localScale = finalScale;
    }
}