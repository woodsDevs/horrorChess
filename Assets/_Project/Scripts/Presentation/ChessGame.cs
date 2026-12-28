using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor.VersionControl;
using UnityEngine;
using UnityEngine.InputSystem;

// One prefab per piece type. Fill these in the Inspector.
[System.Serializable]
public class PieceSet
{
    public GameObject pawn;
    public GameObject knight;
    public GameObject bishop;
    public GameObject rook;
    public GameObject queen;
    public GameObject king;
}
public class ChessGame : MonoBehaviour
{
     [Header("Scene references")]
    [SerializeField] Camera cam;
    [Tooltip("Empty object at the CENTER of the a1 square. Its blue arrow (forward) points toward rank 8, red arrow (right) points toward the h-file.")]
    [SerializeField] Transform boardOrigin;

    [Header("Board")]
    [SerializeField] float squareSize = 1f;
    [SerializeField] float blackYRotation = 180f; // so black pieces face white

    [Header("Piece prefabs")]
    [SerializeField] PieceSet whiteSet;
    [SerializeField] PieceSet blackSet;

    [Header("Highlights")]
    [SerializeField] GameObject moveMarkerPrefab;  // shown on every square the selected piece can move to
    [SerializeField] float markerHeight = 0.01f;   // lifts the marker just above the board
    [SerializeField] Material selectedOutlineMaterial;    
    
    [Header("Engine")]
    [SerializeField] string engineExeName = "stockfish.exe"; // in Assets/StreamingAssets

    [Header("Game settings")]
    [SerializeField] bool playerIsWhite = true;
    [Range(200,3200)] [SerializeField] int botRating = 800;
    [SerializeField] int engineThinkTimeMs = 500;
    [SerializeField] float aiExtraDelayMax = 1.2f; // makes the AI feel like it is "thinking"
    [SerializeField] float aiExtraDelayMin = 0.2f; // adds variation to the AI's response time, so it doesn't always move at the same speed\

    [Header("Hover")]
    [SerializeField] float hoverHeight = 0.15f;
    [SerializeField] float hoverSpeed = 1.5f; // units per second

    ChessPiece hoveredPiece;

    [Header("Animation")]
    [SerializeField] float moveDuration = 0.35f;
    [SerializeField] float hopHeight = 0.15f; // set to 0 for a flat slide

    [SerializeField] CaptureEffects captureEffects;
    StockfishEngine engine;

    //our own copy of the board. stored as board[file, rank] where file and rank are 0-7. null means no piece on that square
    ChessPiece[,] board = new ChessPiece[8, 8];

    List<string> moveHistory = new List<string>(); //all moves made so far, in UCI format like "e2e4"
    List<string> legalMoves = new List<string>(); //legal moves for the current player, in UCI format like "e2e4"
    List<GameObject> markers = new List<GameObject>(); //visual markers for legal moves\

    [Header("Board orientation")]
    [Tooltip("Centred on the board.pa rent of the board model and boardOrigin. Turns 180° when the player sits on the far side.")]
    [SerializeField] Transform boardPivot;
    [SerializeField] float boardTurnDelay = 0.5f;   // pause before it starts turning
    [SerializeField] float boardTurnSeconds = 2f;
    [SerializeField] bool whiteIsNearCamera = true; //true if the white side of the board is near the camera, false if black is near the camera

    [Header("Blood and Candles")]
    [SerializeField] BloodMeter blood;
    [SerializeField] CandleController candles;
    [SerializeField] float bloodPerPlayerMove = 2f; // how much blood is lost per player move, before any judgement
    [SerializeField] float bloodGainPerValue = 3f; // how much blood is gained per centipawn of advantage, after judgement
    [SerializeField] float bloodLossPerValue = 5f; // how much blood is lost per centipawn of disadvantage, after judgement

    [Header("Cheats")]
    [Tooltip("Optional. If empty, every cheat is allowed.")]
    [SerializeField] CheatInventory cheats;
    [SerializeField] float transfusionAmount = 30f;
    int bestMovePly = -1;   // which move number the best-move analysis belongs to

    [Header("Tiers")]
    [SerializeField] TierLadder ladder;   // decides death rating

    [Header("Extras")]
    [SerializeField] ChessAudio audioFx;
    [SerializeField] CapturedTray capturedTray;
    [SerializeField] int analysisThinkTimeMs = 300;
    [Header("TextDisplay")]
    [SerializeField] MessageText message;

    [Header("Enemies and rewards")]
    [SerializeField] EnemyStage enemy;
    [SerializeField] RewardShowcase showcase;
    [SerializeField] CheatShelf shelf;
    [SerializeField] CameraLook cameraLook;                 // shakes the camera during the jump scare
    [SerializeField] float jumpScareShake = 4f;
    [SerializeField] float darknessBeforeScare = 1.2f;      // seconds of dark before it strikes
    [SerializeField] float lingerAfterScare = 1.5f;         // seconds it stays in your face

    StockfishAnalyzer analyzer;
    int evalBeforeMove;            // evaluation just before the player's move (White's point of view)
    string bestMoveBeforeMove;     // what Stockfish would have played
    bool engineReady; //used in board pivot
    bool boardReady; //used ion board pviot
    bool whiteToMove = true; //true if it is white's turn to move, false if black's turn
    bool inputLocked = false; //true if we are waiting for the AI to move, or an animation to finish, etc
    bool gameOver; //true if the game is over, no more moves allowed
    ChessPiece selectedPiece; //the piece the player has clicked on, null if none
    // ============= SETUP  ==============
    // Start is called once before the first execution of Update after the MonoBehaviour is created

    public event System.Action<MoveQuality, int, string> MoveJudged;

    public event System.Action<Vector3> PieceCaptured;   // one of the player's pieces was taken
//cheat items
    int undoCount;
    public bool CanUseCheat => !inputLocked && !gameOver;

    void Start()
    {
        if (cam == null) cam = Camera.main;
        if (ladder != null) botRating = ladder.CurrentTier.rating;
        
        SpawnStartingPosition();
        StartCoroutine(TurnBoardToPlayer());
        
        string executablePath = Path.Combine(Application.streamingAssetsPath, engineExeName);
        engine = new StockfishEngine(executablePath);
        analyzer = new StockfishAnalyzer(executablePath);
        engine.ErrorLog += message => Debug.Log("Stockfish: " + message);
        engine.StartEngine(OnEngineReady);
        if (blood != null) blood.Emptied += OnBloodEmpty;      // in Start()
        
    }
    
    void OnDestroy()
    {
        if (engine != null) engine.Dispose();
        if (analyzer != null) analyzer.Dispose();  
        if (blood != null) blood.Emptied -= OnBloodEmpty;      

    }

    void OnEngineReady()
    {
        engineReady = true; //know when to switch board
        BeginWhenReady();
    }
    /// <summary>
    /// The game starts only once BOTH the engine and the board are ready.
    /// </summary>
    void BeginWhenReady()
    {
        if (engineReady && boardReady) StartTurn();
    }

    IEnumerator TurnBoardToPlayer()
    {
        inputLocked = true;   // no clicking while the board moves

        bool needsTurn = (playerIsWhite != whiteIsNearCamera);
        if (needsTurn && boardPivot == null)
        {
            Debug.LogWarning("Playing from the far side: assign Board Pivot so the board can turn.");
        }
        else if (needsTurn)
        {
            yield return new WaitForSeconds(boardTurnDelay);
            audioFx.PlayBoardTurn();  

            Quaternion start = boardPivot.rotation;
            float duration = Mathf.Max(boardTurnSeconds, 0.01f);
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float angle = Mathf.SmoothStep(0f, 180f, time / duration);
                boardPivot.rotation = start * Quaternion.Euler(0f, angle, 0f);
                yield return null;
            }
            boardPivot.rotation = start * Quaternion.Euler(0f, 180f, 0f);
        }
        if (enemy != null && ladder != null) yield return enemy.Spawn(ladder.CurrentTier); //spawn new enemy
        boardReady = true;
        BeginWhenReady();
    }
    void SpawnStartingPosition()
    {
        PieceType[] backRank =
        {
            PieceType.Rook, PieceType.Knight, PieceType.Bishop, PieceType.Queen,
            PieceType.King, PieceType.Bishop, PieceType.Knight, PieceType.Rook
        };

        for (int file = 0; file < 8; file++)
        {
            //white pieces
            SpawnPiece(backRank[file], true, file, 0);
            SpawnPiece(PieceType.Pawn, true, file, 1);

            //black pieces
            SpawnPiece(backRank[file], false, file, 7);
            SpawnPiece(PieceType.Pawn, false, file, 6);
        }
    }
    /// <summary>
    /// Fills the board with pieces
    /// </summary>
    /// <param name="type"></param>
    /// <param name="isWhite"></param>
    /// <param name="file"></param>
    /// <param name="rank"></param>
    /// <returns></returns>
    ChessPiece SpawnPiece(PieceType type, bool isWhite, int file, int rank)
    {
        GameObject prefab = GetPrefab(type, isWhite);
        if (prefab == null) return null;
        Quaternion rotation = boardOrigin.rotation * Quaternion.Euler(0f, isWhite ? 0f : blackYRotation, 0f);
        GameObject view = Instantiate(prefab, SquareToWorld(file, rank), rotation, boardPivot); // parent to the board so it turns with it

        ChessPiece piece = new ChessPiece(type, isWhite, file, rank, view);
        board[file, rank] = piece;
        return piece;
    }
    /// <summary>
    /// Returns the prefab for a given piece type and color. Returns null if no prefab is assigned for that type.
    /// </summary>
    /// <param name="type"></param>
    /// <param name="isWhite"></param>
    /// <returns></returns>
    GameObject GetPrefab(PieceType type, bool isWhite)
    {
        PieceSet set = isWhite ? whiteSet : blackSet;
        return type switch
        {
            PieceType.Pawn => set.pawn,
            PieceType.Knight => set.knight,
            PieceType.Bishop => set.bishop,
            PieceType.Rook => set.rook,
            PieceType.Queen => set.queen,
            _ => set.king,
        };
    }

    // ================ TURN FLOW ================

    //ask stockfish for legal moves, then either unlcoks the player or starts AI
    void StartTurn()
    {
        if (gameOver) return;//checks if player is out of blood, won , or lost

        inputLocked = true;

        engine.GetLegalMoves(moveHistory, legalMovesList =>
        {
            legalMoves = legalMovesList;

            if (legalMoves.Count == 0)
            {
                //no legal moves, game over
                EndGame();
                return;
            }
            
            engine.IsKingInCheck(moveHistory, inCheck => //checks if the current player is in check, so we can play a sound effect
            {
                if (inCheck) audioFx.PlayCheck();

                bool isPlayersTurn = (whiteToMove == playerIsWhite);
                if (isPlayersTurn)
                {
                    inputLocked = false;
                    AnalyzeBeforePlayerMove();
                }
                else StartCoroutine(AiTurn());
            });
        });
    }
    
    IEnumerator AiTurn()
    {
        string bestMove = null;
        engine.GetMoveForRating(moveHistory, botRating, engineThinkTimeMs, move => bestMove = move);

        while (bestMove == null) yield return null; // wait for Stockfish to answer

        yield return new WaitForSeconds(Random.Range(aiExtraDelayMin, aiExtraDelayMax));
        yield return PlayMove(bestMove);
    }

    void EndGame()
    {
        gameOver = true;
        engine.IsKingInCheck(moveHistory, isInCheck =>
        {
            if (isInCheck)
            {
                Debug.Log("Checkmate! " + (whiteToMove ? "Black" : "White") + " wins!");
                bool playerWon = (whiteToMove != playerIsWhite);   // whiteToMove is the side that got mated
                if (playerWon) PlayerWon(); else PlayerLost();
            } 
            else
            {
                Debug.Log("Stalemate! Draw!");
                StartCoroutine(RestartAfterDraw());
            }
        });
    }

    // ========== PLAYER INPUT =============
    // Update is called once per frame
    void Update()
    {
        engine.Tick();  // lets Stockfish's answers reach the callbacks. Must run every frame.
        analyzer.Tick(); // lets Stockfish's analyzer reach the callbacks. Must run every frame.

        if (inputLocked || gameOver) return;
        if (Mouse.current == null) return; 

        // Which square is the mouse over?
        bool overBoard = TryGetSquareFromScreen(Mouse.current.position.ReadValue(), out int file, out int rank);

        // Hover only counts for the player's own pieces
        hoveredPiece = null;
        if (overBoard)
        {
            ChessPiece piece = board[file, rank];
            if (piece != null && piece.isWhite == playerIsWhite) hoveredPiece = piece;
        }
        UpdateLifts();

        if (!Mouse.current.leftButton.wasPressedThisFrame) return;

        if (overBoard) OnSquareClicked(file, rank);
        else Deselect();
    }
    // Raises the hovered or selected piece and lowers all the others
    void UpdateLifts()
    {
        foreach (ChessPiece piece in board)
        {
            if (piece == null) continue;

            bool shouldLift = (piece == hoveredPiece || piece == selectedPiece);
            float target = shouldLift ? hoverHeight : 0f;
            if (piece.lift == target) continue;

            piece.lift = Mathf.MoveTowards(piece.lift, target, hoverSpeed * Time.deltaTime);
            piece.view.transform.position = SquareToWorld(piece.file, piece.rank) + boardOrigin.up * piece.lift;
        }
    }

    // Puts every piece back on the board before a move animation starts
    void ResetLifts()
    {
        hoveredPiece = null;
        foreach (ChessPiece piece in board)
        {
            if (piece == null || piece.lift == 0f) continue;

            piece.lift = 0f;
            piece.view.transform.position = SquareToWorld(piece.file, piece.rank);
        }
    }
    /// <summary>
    /// Called when the player clicks on a square. If they have a piece selected, and the square is a legal destination, it plays the move. Otherwise, if they clicked on one of their own pieces, it selects that piece. Otherwise, it deselects.
    /// </summary>
    /// <param name="file"></param>
    /// <param name="rank"></param>
    void OnSquareClicked(int file, int rank)
    {
        // With a piece selected, clicking a legal destination plays the move
        if (selectedPiece != null)
        {
            string move = FindLegalMove(selectedPiece, file, rank);
            if (move != null)
            {
                StartCoroutine(PlayMove(move));
                return;
            }
        }

        // Otherwise, clicking one of our own pieces selects it
        ChessPiece clicked = board[file, rank];
        if (clicked != null && clicked.isWhite == playerIsWhite) SelectPiece(clicked);
        else Deselect();
    }
    /// <summary>
    /// returns the UCI string for a move if it is legal, or null if it is not legal. Legal moves can be like "e2e4" or "e7e8q" for pawn promotion
    /// </summary>
    /// <param name="piece"></param>
    /// <param name="toFile"></param>
    /// <param name="toRank"></param>
    /// <returns></returns>
    string FindLegalMove(ChessPiece piece, int toFile, int toRank)
    {
        string baseMove = SquareName(piece.file, piece.rank) + SquareName(toFile, toRank);

        foreach (string move in legalMoves)
        {
            if (!move.StartsWith(baseMove)) continue;

            // Promotion moves have a 5th letter. Always promote to a queen for now.
            return move.Length == 5 ? baseMove + "q" : baseMove;
        }
        return null;
    }
    
    void SelectPiece(ChessPiece piece)
    {
        Deselect();
        selectedPiece = piece;
        selectedPiece.SetOutline(selectedOutlineMaterial);

        string from = SquareName(piece.file, piece.rank);
        foreach (string move in legalMoves)
        {
            if (!move.StartsWith(from)) continue;
            if (move.Length == 5 && move[4] != 'q') continue; // only one marker per promotion square

            markers.Add(CreateMarker(move[2] - 'a', move[3] - '1'));
        }
        audioFx.PlaySelect();
    }

    void Deselect()
    {
        if (selectedPiece != null) selectedPiece.SetOutline(null);        
        selectedPiece = null;
        ClearHighlights();
    }

    GameObject CreateMarker(int file, int rank)
    {
        Vector3 position = SquareToWorld(file, rank) + boardOrigin.up * markerHeight;
        return Instantiate(moveMarkerPrefab, position, boardOrigin.rotation);
    }
    // ========== Playing A Move =============

    /// <summary>
    /// Plays a move on the board, animating it, and updating the game state. This is used for both player and AI moves.
    /// </summary>
    /// <param name="move"></param>
    /// <returns></returns>
    IEnumerator PlayMove(string move)
    {
        
        inputLocked = true;
        ResetLifts();
        Deselect();

        //parse the move string
        int fromFile = move[0] - 'a';
        int fromRank = move[1] - '1';
        int toFile = move[2] - 'a';
        int toRank = move[3] - '1';

        ChessPiece mover = board[fromFile, fromRank];
        ChessPiece captured = board[toFile, toRank];

        // En passant: a pawn moved diagonally onto an empty square
        // so the captured pawn is beside us, not on the target square.
        if (mover.type == PieceType.Pawn && fromFile != toFile && captured == null)
        {
            captured = board[toFile, fromRank];
            board[toFile, fromRank] = null;
        }

        // Castling: the king moves two squares, so the rook has to move as well
        bool isCastle = mover.type == PieceType.King && Mathf.Abs(toFile - fromFile) == 2;
        if (isCastle)
        {
            bool kingside = toFile > fromFile;
            int rookFromFile = kingside ? 7 : 0;
            int rookToFile = kingside ? 5 : 3;

            ChessPiece rook = board[rookFromFile, fromRank];
            MovePieceOnBoard(rook, rookToFile, fromRank);
            StartCoroutine(SlidePiece(rook.view.transform, SquareToWorld(rookToFile, fromRank)));
        }

        // update the data, then slide the model
        MovePieceOnBoard(mover, toFile, toRank);
        yield return SlidePiece(mover.view.transform, SquareToWorld(toFile, toRank));

        if (captured != null)
        {
            if (captured.isWhite == playerIsWhite) PieceCaptured?.Invoke(captured.view.transform.position + boardOrigin.up * 0.2f); //log the origin of capture
            audioFx.PlayCapture();   // starts together with the smoke, shards and shake
            if (captureEffects != null) yield return captureEffects.Play(captured.view);
            else Destroy(captured.view);

            if (capturedTray != null) capturedTray.Add(captured.type, captured.isWhite, GetPrefab(captured.type, captured.isWhite));
        }
        else if (isCastle) audioFx.PlayCastle();
        else audioFx.PlayMove();

        // Promotion: swap the pawn model for the new piece
        if (move.Length == 5)
        {
            bool isWhite = mover.isWhite;
            Destroy(mover.view);
            SpawnPiece(PromotionType(move[4]), isWhite, toFile, toRank);
            audioFx.PlayPromotion();
        }

        moveHistory.Add(move);
        ApplyBloodRules(mover.isWhite == playerIsWhite, captured);
        if (whiteToMove == playerIsWhite) JudgePlayerMove(move);   // only the player's moves are judged
        whiteToMove = !whiteToMove;

        if (gameOver) yield break;   // the player bled out on this move
        StartTurn();
    }
    //updates the board array to reflect that a piece has moved from its old square to its new square. Does not move the visual model, just updates the data.
    void MovePieceOnBoard(ChessPiece piece, int toFile, int toRank)
    {
        board[piece.file, piece.rank] = null;
        piece.file = toFile;
        piece.rank = toRank;
        board[toFile, toRank] = piece;
    }

    /// <summary>
    /// handles promotion of pieces
    /// </summary>
    /// <param name="letter"></param>
    /// <returns></returns>
    PieceType PromotionType(char letter)
    {
        return letter switch
        {
            'r' => PieceType.Rook,
            'b' => PieceType.Bishop,
            'n' => PieceType.Knight,
            _ => PieceType.Queen,
        };
    }


    IEnumerator SlidePiece (Transform piece, Vector3 target)
    {
        Vector3 start = piece.position;
        float time = 0f;

        while (time < moveDuration)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / moveDuration);// normalized time 0-1

            Vector3 pos = Vector3.Lerp(start, target, t);
            pos += boardOrigin.up * (Mathf.Sin(t * Mathf.PI) * hopHeight); // little hop
            piece.position = pos;

            yield return null;
        }
        piece.position = target;
    }

    //============== board coordintates ===============

    Vector3 SquareToWorld(int file, int rank)
    {
        return boardOrigin.position 
        + boardOrigin.right * (file * squareSize) 
        + boardOrigin.forward * (rank * squareSize);
    }

    // Shoots a ray from the mouse onto the flat board plane and works out which square was hit.
    // No colliders needed on the board or the pieces.
    bool TryGetSquareFromScreen(Vector2 screenPos, out int file, out int rank)
    {
        file = -1;
        rank = -1;

        Ray ray = cam.ScreenPointToRay(screenPos);
        Plane boardPlane = new Plane(boardOrigin.up, boardOrigin.position);
        if (!boardPlane.Raycast(ray, out float distance)) return false;

        Vector3 offset = ray.GetPoint(distance) - boardOrigin.position;
        file = Mathf.RoundToInt(Vector3.Dot(offset, boardOrigin.right) / squareSize);
        rank = Mathf.RoundToInt(Vector3.Dot(offset, boardOrigin.forward) / squareSize);

        return file >= 0 && file < 8 && rank >= 0 && rank < 8;
    }

    static string SquareName(int file, int rank)
    {
        return $"{(char)('a' + file)}{rank + 1}";
    }

    // ---------- Highlights ----------

    void ClearHighlights()
    {
        foreach (GameObject marker in markers) Destroy(marker);
        markers.Clear();
    }
    void OnDrawGizmos()
    {
        if (boardOrigin == null) return;

        for (int file = 0; file < 8; file++)
        {
            for (int rank = 0; rank < 8; rank++)
            {
                // a1 is red so you can spot the corner, everything else is cyan
                Gizmos.color = (file == 0 && rank == 0) ? Color.red : Color.cyan;
                Gizmos.DrawWireSphere(SquareToWorld(file, rank), squareSize * 0.1f);
            }
        }

        //  Put BoardPivot here.
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(boardOrigin.position + (boardOrigin.right + boardOrigin.forward) * (3.5f * squareSize), squareSize * 0.2f);
    }
    void AnalyzeBeforePlayerMove()
    {
        int ply = moveHistory.Count;   // which position this analysis is for
        analyzer.Analyze(moveHistory, analysisThinkTimeMs, (bestMove, eval) =>
        {
            bestMoveBeforeMove = bestMove;
            evalBeforeMove = eval;
            bestMovePly = ply;
        });
    }

    void JudgePlayerMove(string playedMove)
    {
         int version = undoCount;   // remember which "timeline" this move belongs to
         
        // Answers arrive in the order requested, so the "before" result is already stored.
        analyzer.Analyze(moveHistory, analysisThinkTimeMs, (bestReply, evalAfter) =>
        {
             if (version != undoCount) return;   // that move was undone before the answer arrived

            int loss = MoveJudge.CentipawnLoss(evalBeforeMove, evalAfter, playerIsWhite);
            MoveQuality quality = (playedMove == bestMoveBeforeMove) ? MoveQuality.Best : MoveJudge.Classify(loss);

            Debug.Log($"{playedMove}: {quality} (lost {loss} cp, best was {bestMoveBeforeMove})");
            audioFx.PlayJudgement(quality);
            MoveJudged?.Invoke(quality, loss, bestMoveBeforeMove);
        });
    }
    //====== CHEATS ========
    // Called by CheatItem. Returns false if the cheat can't be used right now,
    // so the item isn't used up.
// Is this cheat unlocked, brought on this run, and not used yet? (With no inventory assigned, everything is allowed.)
public bool IsCheatAvailable(CheatType cheat) => cheats == null || cheats.IsAvailable(cheat);

// Called by CheatItem. Returns false if the cheat can't be used right now,
// so the item isn't used up.
public bool TryUseCheat(CheatType cheat)
{
    if (!CanUseCheat || !IsCheatAvailable(cheat)) return false;
    if (!ApplyCheat(cheat)) return false;

    if (cheats != null) cheats.MarkUsed(cheat);
    return true;
}

    // What each cheat does. Return false if it can't work right now.
    bool ApplyCheat(CheatType cheat)
    {
        switch (cheat)
        {
            case CheatType.UndoTurn:
                if (moveHistory.Count < 2) return false;   // nothing to take back yet
                StartCoroutine(UndoTurn());
                return true;

            case CheatType.ShowBestMove:
                return ShowBestMove();

            case CheatType.Transfusion:
                if (blood == null || blood.Normalized >= 1f) return false;   // already full
                blood.Restore(transfusionAmount);
                return true;

            // case CheatType.Something: ... add new cheats here
        }
        return false;
    }

    // Marks the two squares of the best move. Only if the analysis is for THIS position.
    bool ShowBestMove()
    {
        bool known = bestMovePly == moveHistory.Count && legalMoves.Contains(bestMoveBeforeMove);
        if (!known) return false;   // still thinking: try again in a moment

        Deselect();
        markers.Add(CreateMarker(bestMoveBeforeMove[0] - 'a', bestMoveBeforeMove[1] - '1'));   // from
        markers.Add(CreateMarker(bestMoveBeforeMove[2] - 'a', bestMoveBeforeMove[3] - '1'));   // to
        return true;
    }

    IEnumerator UndoTurn()
    {
        inputLocked = true;
        Deselect();
        ResetLifts();
        undoCount++;   // late judgements of the undone moves are ignored

        // Forget the last two moves: yours and Death's reply.
        moveHistory.RemoveRange(moveHistory.Count - 2, 2);

        // Tear the board down and rebuild it from the moves that are left.
        foreach (ChessPiece piece in board)
        {
            if (piece != null) Destroy(piece.view);
        }
        System.Array.Clear(board, 0, board.Length);
        if (capturedTray != null) capturedTray.Clear();

        SpawnStartingPosition();
        foreach (string move in moveHistory) ReplayMove(move);

        // The pieces re-appear instead of just snapping into place.
        foreach (ChessPiece piece in board)
        {
            if (piece != null) StartCoroutine(PopIn(piece.view.transform));
        }
        yield return new WaitForSeconds(0.35f);

        StartTurn();   // it is the player's turn again
    }

    // Plays a move on the data and snaps the models into place, with no animation or effects.
    void ReplayMove(string move)
    {
        int fromFile = move[0] - 'a';
        int fromRank = move[1] - '1';
        int toFile = move[2] - 'a';
        int toRank = move[3] - '1';

        ChessPiece mover = board[fromFile, fromRank];
        ChessPiece captured = board[toFile, toRank];

        // En passant
        if (mover.type == PieceType.Pawn && fromFile != toFile && captured == null)
        {
            captured = board[toFile, fromRank];
            board[toFile, fromRank] = null;
        }

        // Castling: the rook comes across too
        if (mover.type == PieceType.King && Mathf.Abs(toFile - fromFile) == 2)
        {
            bool kingside = toFile > fromFile;
            int rookFromFile = kingside ? 7 : 0;
            int rookToFile = kingside ? 5 : 3;

            ChessPiece rook = board[rookFromFile, fromRank];
            MovePieceOnBoard(rook, rookToFile, fromRank);
            rook.view.transform.position = SquareToWorld(rookToFile, fromRank);
        }

        MovePieceOnBoard(mover, toFile, toRank);
        mover.view.transform.position = SquareToWorld(toFile, toRank);

        if (captured != null)
        {
            Destroy(captured.view);
            if (capturedTray != null) capturedTray.Add(captured.type, captured.isWhite, GetPrefab(captured.type, captured.isWhite));
        }

        // Promotion
        if (move.Length == 5)
        {
            bool isWhite = mover.isWhite;
            Destroy(mover.view);
            SpawnPiece(PromotionType(move[4]), isWhite, toFile, toRank);
        }
    }

    IEnumerator PopIn(Transform piece)
    {
        const float seconds = 0.35f;
        Vector3 fullScale = piece.localScale;
        for (float time = 0f; time < seconds; time += Time.deltaTime)
        {
            if (piece == null) yield break;
            piece.localScale = fullScale * Mathf.SmoothStep(0f, 1f, time / seconds);
            yield return null;
        }
        if (piece != null) piece.localScale = fullScale;
    }

    //====== Blood and game over rules======
    void ApplyBloodRules(bool playerMoved, ChessPiece captured)
    {
        if (blood == null) return;

        if (playerMoved)
        {
            // Gain first, so a capture at 1 blood can't kill you before it heals you.
            if (captured != null) blood.Restore(PieceValue(captured.type) * bloodGainPerValue);
            blood.Lose(bloodPerPlayerMove);
        }
        else if (captured != null)
        {
            // Death took one of your pieces.
            blood.Lose(PieceValue(captured.type) * bloodLossPerValue);
        }
    }

    static int PieceValue(PieceType type)
    {
        return type switch
        {
            PieceType.Pawn => 1,
            PieceType.Knight => 3,
            PieceType.Bishop => 3,
            PieceType.Rook => 5,
            PieceType.Queen => 9,
            _ => 0,
        };
    }

    void OnBloodEmpty()
    {
        if (gameOver) return;
        gameOver = true;
        inputLocked = true;
        Debug.Log("You bled out. Death wins.");
        PlayerLost();
    }

    void PlayerWon() { StartCoroutine(WinSequence()); }
    void PlayerLost() { StartCoroutine(LoseSequence()); }

    IEnumerator WinSequence()
    {
        inputLocked = true;
        audioFx.PlayWin();
        audioFx.PlayCandlesBrighter();
        if (candles != null) candles.BurnBrighter();

        // Beating this tier teaches its cheat and opens the next tier.
        CheatType? learned = null;
        if (ladder != null) learned = ladder.CompleteCurrent();
        yield return new WaitForSeconds(0.8f);   // let the win sink in

        // 1. The enemy dies.
        if (enemy != null)
        {
            audioFx.PlayEnemyDeath();
            yield return enemy.KillCurrent();
        }

        // 2. The new cheat turns in front of the player until they click.
        if (learned.HasValue && showcase != null) yield return showcase.Show(learned.Value);

        // 3. The next enemy arrives while the board resets.
        Coroutine arriving = null;
        if (enemy != null && ladder != null)
        {
            audioFx.PlayEnemyEnter();
            arriving = StartCoroutine(enemy.Spawn(ladder.CurrentTier));
        }
        yield return ResetMatch();
        if (arriving != null) yield return arriving;

        StartTurn();
    }

    IEnumerator LoseSequence()
    {
        inputLocked = true;
        audioFx.PlayLose();
        audioFx.PlayCandlesOut();
        if (candles != null) candles.BlowOutAll();
        yield return new WaitForSeconds(darknessBeforeScare);

        // The enemy jumps at the player.
        audioFx.PlayJumpScare();
        if (cameraLook != null) cameraLook.Shake(jumpScareShake, 0.7f);
        if (enemy != null) yield return enemy.JumpScare(cam.transform);
        yield return new WaitForSeconds(lingerAfterScare);

        // Try again against the same tier, with a fresh enemy.
        Coroutine arriving = null;
        if (enemy != null)
        {
            EnemyTier tier = ladder != null ? ladder.CurrentTier : null;
            arriving = StartCoroutine(enemy.Spawn(tier));
        }
        yield return ResetMatch();
        if (arriving != null) yield return arriving;

        StartTurn();
    }

    // A draw: a short pause, then start again against the same enemy.
    IEnumerator RestartAfterDraw()
    {
        yield return new WaitForSeconds(2f);
        yield return ResetMatch();
        StartTurn();
    }

    // Everything back to a fresh match: board, blood, candles, cheats.
    IEnumerator ResetMatch()
    {
        ClearBoard();
        moveHistory.Clear();
        legalMoves.Clear();
        whiteToMove = true;
        gameOver = false;
        undoCount++;          // late judgements from the old match are ignored
        bestMovePly = -1;

        if (ladder != null) botRating = ladder.CurrentTier.rating;
        if (blood != null) blood.Refill();
        if (candles != null) candles.RelightAll();
        if (cheats != null) cheats.ClearUsed();    // everything you brought is usable again
        if (shelf != null) shelf.Refresh();        // including the cheat you just learned

        SpawnStartingPosition();
        foreach (ChessPiece piece in board)
        {
            if (piece != null) StartCoroutine(PopIn(piece.view.transform));
        }
        yield return new WaitForSeconds(0.5f);
    }

    void ClearBoard()
    {
        Deselect();
        ResetLifts();
        foreach (ChessPiece piece in board)
        {
            if (piece != null) Destroy(piece.view);
        }
        System.Array.Clear(board, 0, board.Length);
        if (capturedTray != null) capturedTray.Clear();
    }

}
