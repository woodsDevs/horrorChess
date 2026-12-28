using UnityEngine;

// Controls every candle at once. ChessGame calls these when the game ends.
public class CandleController : MonoBehaviour
{
    [Tooltip("Leave empty to find every CandleFlicker in the scene automatically.")]
    [SerializeField] CandleFlicker[] candles;
    [SerializeField] float brighterMultiplier = 1.8f;

    [System.Obsolete]
    void Awake()
    {
        if (candles == null || candles.Length == 0)
            candles = FindObjectsByType<CandleFlicker>(FindObjectsSortMode.None);
    }

    // The player was checkmated, or bled out.
    public void BlowOutAll()
    {
        foreach (CandleFlicker candle in candles) candle.BlowOut();
    }

    // The player checkmated Death.
    public void BurnBrighter()
    {
        foreach (CandleFlicker candle in candles) candle.BurnBrighter(brighterMultiplier);
    }
    // A new match: every candle burns normally again.
    public void RelightAll()
    {
        foreach (CandleFlicker candle in candles) candle.Relight();
    }
    // Right-click this component in Play mode to try them without finishing a game.
    [ContextMenu("Test: blow out")] void TestBlowOut() => BlowOutAll();
    [ContextMenu("Test: burn brighter")] void TestBrighter() => BurnBrighter();
}