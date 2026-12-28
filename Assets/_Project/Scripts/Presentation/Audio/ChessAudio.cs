using UnityEngine;

// Plays the sound for each chess event. Put it on any object (it adds an AudioSource itself)
// and fill in the clips. Every slot takes several clips and one is picked at random, so
// repeated moves don't sound identical. Leave a slot empty to skip that sound.
[RequireComponent(typeof(AudioSource))]
public class ChessAudio : MonoBehaviour
{
    [Header("Moves")]
    [SerializeField] AudioClip[] selectClips;
    [SerializeField] AudioClip[] moveClips;
    [SerializeField] AudioClip[] captureClips;
    [SerializeField] AudioClip[] castleClips;
    [SerializeField] AudioClip[] promotionClips;
    [SerializeField] AudioClip[] boardTurnClips;

    [Header("Game events")]
    [SerializeField] AudioClip[] checkClips;
    [SerializeField] AudioClip[] winClips;
    [SerializeField] AudioClip[] loseClips;
    [SerializeField] AudioClip[] candlesOutClips;       // a gust, when the candles go out
    [SerializeField] AudioClip[] candlesBrighterClips;  // a flare, when they burn brighter

    [Header("Cheat items")]
    [SerializeField] AudioClip[] cheatHoverClips;
    [SerializeField] AudioClip[] cheatUseClips;
    [SerializeField] AudioClip[] cheatDeniedClips;      // when you click one that can't be used right now

    [Header("Enemies and rewards")]
    [SerializeField] AudioClip[] enemyEnterClips;
    [SerializeField] AudioClip[] enemyDeathClips;
    [SerializeField] AudioClip[] jumpScareClips;
    [SerializeField] AudioClip[] cheatLearnedClips;     // a new cheat appears in front of you

    [Header("Move quality")]
    [SerializeField] AudioClip[] bestMoveClips;
    [SerializeField] AudioClip[] blunderClips;   // plays for mistakes and blunders

    [Tooltip("Random pitch change per sound. 0 = always the same.")]
    [SerializeField] float pitchVariation = 0.05f;

    AudioSource source;

    void Awake()
    {
        source = GetComponent<AudioSource>();
    }

    public void PlaySelect() => Play(selectClips);
    public void PlayMove() => Play(moveClips);
    public void PlayCapture() => Play(captureClips);
    public void PlayCastle() => Play(castleClips);
    public void PlayPromotion() => Play(promotionClips);
    public void PlayBoardTurn() => Play(boardTurnClips);
    public void PlayCheck() => Play(checkClips);
    public void PlayWin() => Play(winClips);
    public void PlayLose() => Play(loseClips);
    public void PlayCandlesOut() => Play(candlesOutClips);
    public void PlayCandlesBrighter() => Play(candlesBrighterClips);
    public void PlayCheatHover() => Play(cheatHoverClips);
    public void PlayCheatUse() => Play(cheatUseClips);
    public void PlayCheatDenied() => Play(cheatDeniedClips);
    public void PlayEnemyEnter() => Play(enemyEnterClips);
    public void PlayEnemyDeath() => Play(enemyDeathClips);
    public void PlayJumpScare() => Play(jumpScareClips);
    public void PlayCheatLearned() => Play(cheatLearnedClips);

    public void PlayJudgement(MoveQuality quality)
    {
        if (quality == MoveQuality.Best) Play(bestMoveClips);
        else if (quality >= MoveQuality.Mistake) Play(blunderClips);
    }

    void Play(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return;

        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clips[Random.Range(0, clips.Length)]);
    }
}