using System;

// What a given rating means in Stockfish terms.
public readonly struct BotSettings
{
    public readonly bool UseEloLimit;    // true = let Stockfish handicap itself (UCI_Elo)
    public readonly int Elo;
    public readonly int SearchDepth;     // 0 = search by time instead
    public readonly int MultiPv;         // how many candidate moves to ask for
    public readonly float Temperature;   // 0 = always play the engine's choice, higher = more random

    public BotSettings(bool useEloLimit, int elo, int searchDepth, int multiPv, float temperature)
    {
        UseEloLimit = useEloLimit;
        Elo = elo;
        SearchDepth = searchDepth;
        MultiPv = multiPv;
        Temperature = temperature;
    }
}

// Turns a rating from 200 to 3200 into Stockfish settings.
//
//   3200        full strength
//   1400-3199   Stockfish's own handicap (UCI_Elo), which only works from 1320 upward
//   200-1399    we weaken it ourselves: a shallow search that scores EVERY legal move, then
//               a weighted dice roll picks one. The lower the rating, the flatter the dice,
//               so weak bots hang pieces and miss tactics the way a beginner does.
//
// The numbers are a dial, not a promise. They sit on Stockfish's own scale, not chess.com's.
public static class BotRating
{
    public const int Min = 200;
    public const int Max = 3200;

    const int OwnWeakeningBelow = 1400;
    const int StockfishMaxElo = 3190;
    const float TemperatureAtMin = 1000f;  // 200 rating: almost any move is possible
    const float TemperatureAtTop = 40f;    // 1399 rating: mostly the best move, sometimes a slip

    public static BotSettings For(int rating)
    {
        rating = Math.Min(Math.Max(rating, Min), Max);

        if (rating >= Max)
            return new BotSettings(false, 0, 0, 1, 0f);

        if (rating >= OwnWeakeningBelow)
            return new BotSettings(true, Math.Min(rating, StockfishMaxElo), 0, 1, 0f);

        float t = (rating - Min) / (float)(OwnWeakeningBelow - Min);   // 0 at 200, 1 at 1400
        int depth = t < 0.33f ? 1 : (t < 0.66f ? 2 : 3);

        // Falls geometrically rather than in a straight line, so the bottom ratings stay clearly apart.
        float temperature = TemperatureAtMin * (float)Math.Pow(TemperatureAtTop / TemperatureAtMin, t);
        return new BotSettings(false, 0, depth, 40, temperature);
    }
}