using System;

public enum MoveQuality { Best, Good, Inaccuracy, Mistake, Blunder }

// Turns two Stockfish evaluations into "how bad was that move?".
// Evaluations are in centipawns (100 = roughly one pawn) from WHITE's point of view.
public static class MoveJudge
{
    // How many centipawns a move can lose and still count as each grade. Tune to taste.
    const int BestLimit = 10;
    const int GoodLimit = 50;
    const int InaccuracyLimit = 100;
    const int MistakeLimit = 250;

    // Once a game is this lopsided it is basically decided, so bigger swings don't matter.
    const int EvalCap = 1000;

    // How much worse the position got for the player who just moved. Never negative.
    public static int CentipawnLoss(int evalBefore, int evalAfter, bool moverIsWhite)
    {
        int before = Cap(evalBefore);
        int after = Cap(evalAfter);

        int loss = moverIsWhite ? before - after : after - before;
        return loss > 0 ? loss : 0;
    }

    public static MoveQuality Classify(int centipawnLoss)
    {
        if (centipawnLoss <= BestLimit) return MoveQuality.Best;
        if (centipawnLoss <= GoodLimit) return MoveQuality.Good;
        if (centipawnLoss <= InaccuracyLimit) return MoveQuality.Inaccuracy;
        if (centipawnLoss <= MistakeLimit) return MoveQuality.Mistake;
        return MoveQuality.Blunder;
    }

    static int Cap(int eval)
    {
        if (eval > EvalCap) return EvalCap;
        if (eval < -EvalCap) return -EvalCap;
        return eval;
    }
}