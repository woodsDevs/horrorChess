using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

/// <summary>
/// Runs stockfish.exe in the background and communicates via UCI text commands
/// the owner must call Tick() every frame to process the output from stockfish.exe and Dispose() once finished
/// only one request can be active at a time, ask, wait for client to callback, then ask again
/// </summary>
public class StockfishEngine
{
    //define different kinds of answers we are waiting for
    enum Waiting
    {
        Nothing, //not waiting for anything, we can send a new request
        Ready, //waiting for stockfish to say "readyok" after sending "isready"
        LegalMoves, //waiting for stockfish to send all legal moves from current pos, we will return them to the client when ready
        BestMove, // waiting for stockfish to send best move from vurrent pos
        CheckInfo, // waiting for stockfish to check if any piece is in check or checkmate
        Candidates, // waiting for a multi-line search to finish, so the game can pick its own move

    }

    // One of the moves Stockfish suggested, and how good it thinks it is (centipawns).
    struct Candidate
    {
        public string move;
        public int score;
    }

    // A mate counts as this many centipawns, so a "mate in 1" doesn't drown out everything else.
    const int ScoreCap = 1000;

    readonly string executablePath;
    Process process;
    Thread readerThread;

    //the reader thread drops lines in here, Tick picks them up and processes them
    readonly ConcurrentQueue<string> incomingLines = new ConcurrentQueue<string>();

    Waiting waiting = Waiting.Nothing;//init waiting to nothing, we are not waiting for anything yet
    readonly List<string> legalMovesBuffer = new List<string>(); //buffer for legal moves, we will return this to the client when ready\

    // used by GetMoveForRating
    readonly Dictionary<int, Candidate> candidates = new Dictionary<int, Candidate>(); //rank (1 = best) -> move and score
    readonly Random random = new Random();
    float pickTemperature; // 0 = play Stockfish's own best move, higher = pick more randomly among the candidates

    //Action stores methods as variables, allowing us to call them later, this is how we return data to the client
    Action onReady;
    Action<List<string>> onLegalMoves;
    Action<string> onBestMove;
    Action<bool> onCheckInfo;

    
    
    //errors and warnings go here , game logic will decide how to print them'
    public event Action<string> ErrorLog;


    /// <summary>
    /// Initializes a new instance of the <see cref="StockfishEngine"/> class.
    /// </summary>
    /// <param name="executablePath">Location of the stockfish.exe</param>
    public StockfishEngine(string executablePath){
        this.executablePath = executablePath; 
    }

    //====== Starting + Stopping ======

    public void StartEngine(Action readyCallback){
        if(!File.Exists(executablePath)){
            ErrorLog?.Invoke($"StockfishEngine: Executable not found at {executablePath}");
            return;
        }

        //store the callback for when stockfish is ready
        ProcessStartInfo info = new ProcessStartInfo(executablePath);
        info.UseShellExecute = false;
        info.CreateNoWindow = true;
        info.RedirectStandardInput = true;
        info.RedirectStandardOutput = true;

        //start the process, this will launch stockfish.exe in the background
        process = new Process();
        process.StartInfo = info;
        process.Start();

        //start the reader thread, it will read lines from stockfish.exe and put them in a queue for us to process
        StreamReader output = process.StandardOutput;
        readerThread = new Thread(() => ReadOutputLoop(output));
        readerThread.IsBackground = true;
        readerThread.Start();

        onReady = readyCallback;
        waiting = Waiting.Ready;
        Send("uci");
        Send("isready");
    }

    void ReadOutputLoop(StreamReader output){
        try
        {
            string line;
            while ((line = output.ReadLine()) != null)
            {
                incomingLines.Enqueue(line);
            }
        }
        catch (Exception)
        {
            //this process was closed, so just stop reading it
        }
    }

    public void Dispose(){
        if (process == null) return;

        try{ process.Kill(); } catch (Exception) { }
        process.Dispose();
        process = null;
    }
    /// <summary>
    /// Call this every fram from mono update. It hands the stockfishs answes to our callbacks on the main thread
    /// </summary>
    public void Tick(){
        while (incomingLines.TryDequeue(out string line))
        {
            HandleLine(line);
        }
    }

    // ===== Requests to send ======

    /// <summary>
    /// Asks stockfish for all legal moves in the current position i.e "e2e4" "g1f3", returns them via callback
    /// </summary>
    /// <param name="moveHistory">list of all prior moves</param>
    /// <param name="callback">our action callback</param>
    public void GetLegalMoves(List<string> moveHistory, Action<List<string>> callback){
        if (!BeginRequest(Waiting.LegalMoves)) return;
        onLegalMoves = callback;
        legalMovesBuffer.Clear();
        Send(PositionCommand(moveHistory));
        Send("go perft 1");
    }
    /// <summary>
    /// Asks stockfish for the best move in the current position, returns it via callback
    /// </summary>
    /// <param name="moveHistory">List of all prior moves</param>
    /// <param name="callback">our action callback</param>
    public void GetBestMove(List<string> moveHistory, int thinkTimeMs, Action<string> callback)
    {
        if (!BeginRequest(Waiting.BestMove)) return;
        onBestMove = callback;
        Send(PositionCommand(moveHistory));
        Send("go movetime " + thinkTimeMs);
    }

    /// <summary>
    /// Asks for a move that a player of the given rating (200 to 3200) might play, returns it via callback.
    /// High ratings use Stockfish's own handicap. Low ratings search shallowly, score every legal move,
    /// and pick one by weighted chance, so the bot makes believable mistakes. See BotRating.
    /// </summary>
    /// <param name="moveHistory">List of all prior moves</param>
    /// <param name="rating">200 (beginner) to 3200 (full strength)</param>
    /// <param name="thinkTimeMs">Thinking time, used for ratings of 1400 and up</param>
    /// <param name="callback">our action callback</param>
    public void GetMoveForRating(List<string> moveHistory, int rating, int thinkTimeMs, Action<string> callback)
    {
        if (!BeginRequest(Waiting.Candidates)) return;
        onBestMove = callback;
        candidates.Clear();

        BotSettings settings = BotRating.For(rating);
        pickTemperature = settings.Temperature;

        // Skill Level would add its own handicap on top of ours, so always put it back to full.
        Send("setoption name Skill Level value 20");
        Send("setoption name UCI_LimitStrength value " + (settings.UseEloLimit ? "true" : "false"));
        if (settings.UseEloLimit) Send("setoption name UCI_Elo value " + settings.Elo);
        Send("setoption name MultiPV value " + settings.MultiPv);

        Send(PositionCommand(moveHistory));
        Send(settings.SearchDepth > 0 ? "go depth " + settings.SearchDepth : "go movetime " + thinkTimeMs);
    }

    /// <summary>
    /// used when there are no legal moves: in check = checkmate, not in check = stalemate
    /// </summary>
    /// <param name="moveHistory">List of all prior moves</param>
    /// <param name="callback">our action callback</param>
    public void IsKingInCheck(List<string> moveHistory, Action<bool> callback){
        if (!BeginRequest(Waiting.CheckInfo)) return;
        onCheckInfo = callback;
        Send(PositionCommand(moveHistory));
        Send("d"); //prints the board, and a "Checkers: " line if any king is in check
    }

    /// <summary>
    /// Sets the skill level of stockfish, 0 is weakest, 20 is strongest
    /// </summary>
    /// <param name="level">Int 0-20</param>
    public void SetSkillLevel(int level){
        Send("setoption name Skill Level value " + Math.Clamp(level, 0, 20)); 
    }

    //======== internals ========
    /// <summary>
    /// Begins a new request to stockfish, returns false if we are already waiting for a response
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    bool BeginRequest(Waiting type)
    {
        if(waiting != Waiting.Nothing){
            ErrorLog?.Invoke($"StockfishEngine: Cannot start new request, still waiting for {waiting}");
            return false;
        }
        waiting = type;
        return true;
    }

    /// <summary>
    /// Builds a position command for stockfish, either "position startpos" or "position startpos moves e2e4 g1f3"
    /// </summary>
    /// <param name="moves"></param>
    /// <returns> </returns>
    string PositionCommand(List<string> moves)
    {
        if (moves.Count == 0) return "position startpos";
        return "position startpos moves " + string.Join(" ", moves);
    }

    /// <summary>
    /// Sends a command to stockfish.exe via standard input
    /// </summary>
    /// <param name="command">any stockfish valid input</param>
    void Send(string command)
    {
        process.StandardInput.WriteLine(command);
    }

    void HandleLine(string line)
    {
        switch(waiting)
        {
            case Waiting.Ready:
                if(line == "readyok"){
                    waiting = Waiting.Nothing;
                    onReady?.Invoke();
                }
                break;
            case Waiting.LegalMoves:
                if(line.StartsWith("Nodes searched")){
                    waiting = Waiting.Nothing;
                    onLegalMoves?.Invoke(new List<string>(legalMovesBuffer));
                } else if (line.Contains(": "))
                {
                    //lines look like "e2e4: 1" we only want the move part
                    string moveText = line.Split(": ")[0].Trim();
                    if(moveText.Length == 4 || moveText.Length == 5) //only accept moves like "e2e4" or "e7e8q"
                    {
                        legalMovesBuffer.Add(moveText);
                    }
                }
                break;
            case Waiting.BestMove:
                if(line.StartsWith("bestmove")){
                    waiting = Waiting.Nothing;
                    string bestMove = line.Split(' ')[1];
                    onBestMove?.Invoke(bestMove);
                }
                break;
            case Waiting.CheckInfo:
                if(line.StartsWith("Checkers:")){
                    waiting = Waiting.Nothing;
                    bool inCheck = line.Substring("Checkers:".Length).Trim().Length > 0;
                    onCheckInfo?.Invoke(inCheck);
                }
                break;
            case Waiting.Candidates:
                if (line.StartsWith("info "))
                {
                    ReadCandidateLine(line);
                }
                else if (line.StartsWith("bestmove"))
                {
                    waiting = Waiting.Nothing;
                    onBestMove?.Invoke(ChooseMove(line));
                }
                break;
        }
    }

    // ===== Picking a move for a rating =====

    // Reads a line like "info depth 2 multipv 3 score cp 31 ... pv e2e4 e7e5" and remembers
    // the move and score for that rank. Later lines are deeper searches, so they replace earlier ones.
    void ReadCandidateLine(string line)
    {
        if (line.Contains("lowerbound") || line.Contains("upperbound")) return;

        string[] tokens = line.Split(' ');
        int multipvAt = Array.IndexOf(tokens, "multipv");
        int scoreAt = Array.IndexOf(tokens, "score");
        int pvAt = Array.IndexOf(tokens, "pv");
        if (multipvAt < 0 || scoreAt < 0 || pvAt < 0) return;
        if (multipvAt + 1 >= tokens.Length || scoreAt + 2 >= tokens.Length || pvAt + 1 >= tokens.Length) return;

        if (!int.TryParse(tokens[multipvAt + 1], out int rank)) return;
        if (!int.TryParse(tokens[scoreAt + 2], out int value)) return;

        int score;
        if (tokens[scoreAt + 1] == "cp") score = value;
        else score = value > 0 ? ScoreCap : -ScoreCap;   // "score mate N"
        score = Math.Max(-ScoreCap, Math.Min(ScoreCap, score));

        candidates[rank] = new Candidate { move = tokens[pvAt + 1], score = score };
    }

    // Stockfish's own pick for strong bots. For weak bots, a weighted dice roll over every candidate:
    // a move that is 100 centipawns worse than the best gets exp(-100 / temperature) times the weight.
    string ChooseMove(string bestMoveLine)
    {
        string[] parts = bestMoveLine.Split(' ');
        string best = parts.Length > 1 ? parts[1] : null;

        if (pickTemperature <= 0f || candidates.Count < 2) return best;

        int topScore = int.MinValue;
        foreach (Candidate c in candidates.Values) topScore = Math.Max(topScore, c.score);

        double total = 0;
        foreach (Candidate c in candidates.Values) total += Weight(c.score, topScore);

        double roll = random.NextDouble() * total;
        foreach (Candidate c in candidates.Values)
        {
            roll -= Weight(c.score, topScore);
            if (roll <= 0) return c.move;
        }
        return best;
    }

    double Weight(int score, int topScore)
    {
        return Math.Exp((score - topScore) / (double)pickTemperature);
    }
}