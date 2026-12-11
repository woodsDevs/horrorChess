using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

// A second, full-strength Stockfish that only judges positions. It is separate from your
// playing engine, so the opponent's skill level never weakens the judging, and the two
// searches can run at the same time.
//
// Use it like your other engine: call Analyze(...), and call Tick() every frame so the
// answers are delivered on Unity's main thread.
public class StockfishAnalyzer : IDisposable
{
    class Job
    {
        public string moves;
        public int thinkTimeMs;
        public bool whiteToMove;
        public Action<string, int> onDone;
    }

    const int MateScore = 10000;

    readonly Process process;
    readonly BlockingCollection<Job> jobs = new BlockingCollection<Job>();
    readonly ConcurrentQueue<Action> finished = new ConcurrentQueue<Action>();

    public StockfishAnalyzer(string exePath)
    {
        process = new Process();
        process.StartInfo = new ProcessStartInfo(exePath)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        process.Start();

        Thread worker = new Thread(WorkLoop);
        worker.IsBackground = true;   // never keeps the game open after you quit
        worker.Start();
    }

    // Asks Stockfish for the best move and evaluation of the position after moveHistory.
    // onDone(bestMove, evalCentipawns) runs from Tick(). Eval is from WHITE's point of view.
    // Jobs run one after another, so answers always arrive in the order you asked.
    public void Analyze(List<string> moveHistory, int thinkTimeMs, Action<string, int> onDone)
    {
        if (jobs.IsAddingCompleted) return;

        jobs.Add(new Job
        {
            moves = string.Join(" ", moveHistory),     // copied now, so later moves don't change it
            thinkTimeMs = thinkTimeMs,
            whiteToMove = moveHistory.Count % 2 == 0,
            onDone = onDone
        });
    }

    // Call every frame from Update().
    public void Tick()
    {
        Action callback;
        while (finished.TryDequeue(out callback)) callback();
    }

    // ---------- Background thread ----------

    void WorkLoop()
    {
        try
        {
            Send("uci");
            ReadUntil("uciok");
            Send("isready");
            ReadUntil("readyok");

            foreach (Job job in jobs.GetConsumingEnumerable())
            {
                Send(job.moves.Length == 0 ? "position startpos" : "position startpos moves " + job.moves);
                Send("go movetime " + job.thinkTimeMs);

                List<string> reply = ReadUntil("bestmove");
                string bestMove = ParseBestMove(reply);
                int eval = ParseEval(reply, job.whiteToMove);

                Action<string, int> onDone = job.onDone;
                finished.Enqueue(() => onDone(bestMove, eval));
            }
        }
        catch (Exception)
        {
            // The engine closed (the game is quitting). Nothing left to do.
        }
    }

    void Send(string command)
    {
        process.StandardInput.WriteLine(command);
        process.StandardInput.Flush();
    }

    List<string> ReadUntil(string prefix)
    {
        List<string> lines = new List<string>();
        string line;
        while ((line = process.StandardOutput.ReadLine()) != null)
        {
            lines.Add(line);
            if (line.StartsWith(prefix, StringComparison.Ordinal)) return lines;
        }
        throw new InvalidOperationException("Stockfish closed unexpectedly.");
    }

    // "bestmove e2e4 ponder e7e5" -> "e2e4". "(none)" means the game is already over.
    static string ParseBestMove(List<string> reply)
    {
        string[] parts = reply[reply.Count - 1].Split(' ');
        if (parts.Length < 2 || parts[1] == "(none)") return null;
        return parts[1];
    }

    // Finds the last "score cp 31" or "score mate 3" line and converts it to White's point of view.
    static int ParseEval(List<string> reply, bool whiteToMove)
    {
        for (int i = reply.Count - 1; i >= 0; i--)
        {
            string line = reply[i];
            if (!line.StartsWith("info ", StringComparison.Ordinal)) continue;
            if (line.Contains("lowerbound") || line.Contains("upperbound")) continue;

            string[] tokens = line.Split(' ');
            int scoreIndex = Array.IndexOf(tokens, "score");
            if (scoreIndex < 0 || scoreIndex + 2 >= tokens.Length) continue;

            int value = int.Parse(tokens[scoreIndex + 2]);
            int fromSideToMove;
            if (tokens[scoreIndex + 1] == "cp") fromSideToMove = value;
            else if (value == 0) fromSideToMove = -MateScore;                         // already checkmated
            else fromSideToMove = Math.Sign(value) * (MateScore - Math.Abs(value));   // faster mate = bigger score

            return whiteToMove ? fromSideToMove : -fromSideToMove;
        }
        return 0;   // no score printed, e.g. stalemate
    }

    public void Dispose()
    {
        jobs.CompleteAdding();
        try
        {
            if (!process.HasExited)
            {
                process.StandardInput.WriteLine("quit");
                if (!process.WaitForExit(300)) process.Kill();
            }
        }
        catch (Exception)
        {
            // Already gone, which is what we wanted.
        }
        process.Dispose();
    }
}