using System.Collections.Generic;
using UnityEngine;

public enum PieceType { Pawn, Knight, Bishop, Rook, Queen, King }

/// <summary>
/// Represents a chess piece on the board, holds the data, plus a reference to the visual representation of the piece
/// </summary>
public class ChessPiece
{
    public PieceType type;
    public bool isWhite;
    public int file;
    public int rank;
    public GameObject view;
    public float lift; // current hover height

    bool hasOutline;

    public ChessPiece(PieceType type, bool isWhite, int file, int rank, GameObject view = null)
    {
        this.type = type;
        this.isWhite = isWhite;
        this.file = file;
        this.rank = rank;
        this.view = view;
    }

    // Pass the outline material to show the outline, or null to remove it
    public void SetOutline(Material outlineMaterial)
    {
        bool wantOutline = outlineMaterial != null;
        if (view == null || wantOutline == hasOutline) return; // nothing to change
        hasOutline = wantOutline;

        foreach (Renderer r in view.GetComponentsInChildren<Renderer>())
        {
            List<Material> materials = new List<Material>(r.sharedMaterials);

            if (wantOutline) materials.Add(outlineMaterial);       // outline goes on the end
            else materials.RemoveAt(materials.Count - 1);          // take it off again

            r.sharedMaterials = materials.ToArray();
        }
    }
}