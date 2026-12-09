using UnityEngine;

public enum PieceType {Pawn, Knight, Bishop, Rook, Queen, King}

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

    public ChessPiece(PieceType type, bool isWhite, int file, int rank, GameObject view = null)
    {
        this.type = type;
        this.isWhite = isWhite;
        this.file = file;
        this.rank = rank;
        this.view = view;
    }
}

