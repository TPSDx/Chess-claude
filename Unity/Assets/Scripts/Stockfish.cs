using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

// Stockfish is the base chess search. Candidate moves are then re-ranked
// with a lightweight CHESS ROGUE card-threat evaluator.
public class Stockfish
{
    public string Error { get; private set; } = "Stockfish has not been started";
    public bool Available { get; private set; }

    sealed class Candidate
    {
        public Move Move;
        public int Score;
        public int Depth;
    }

    sealed class EngineResult
    {
        public Move? Move;
        public string Error;
    }

    public IEnumerator Think(Pos position, IList<int> playerCards, Action<Move> done)
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        string enginePath = Path.Combine(Application.streamingAssetsPath, "Stockfish", "stockfish.exe");
        string fen = position.Fen();
        Pos snapshot = position.Clone();
        var cards = new List<int>(playerCards);
        Task<EngineResult> task = Task.Run(() => Search(enginePath, fen, snapshot, cards));
        while (!task.IsCompleted) yield return null;

        if (task.Status == TaskStatus.RanToCompletion && task.Result != null)
        {
            Error = task.Result.Error ?? "";
            Available = task.Result.Move.HasValue;
            if (task.Result.Move.HasValue) done?.Invoke(task.Result.Move.Value);
        }
        else
        {
            Available = false;
            Error = task.Exception != null ? task.Exception.GetBaseException().Message : "Stockfish task failed";
        }
#else
        Available = false;
        Error = "Stockfish desktop engine is not available on this platform";
        yield break;
#endif
    }

    static EngineResult Search(string enginePath, string fen, Pos position, List<int> cards)
    {
        if (!File.Exists(enginePath))
            return new EngineResult { Error = "Stockfish binary is missing from StreamingAssets" };

        try
        {
            string directory = Path.GetDirectoryName(enginePath);
            var candidates = new Dictionary<int, Candidate>();
            Move? fallback = null;

            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo
                {
                    FileName = enginePath,
                    WorkingDirectory = directory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                process.Start();

                StreamWriter input = process.StandardInput;
                StreamReader output = process.StandardOutput;
                input.AutoFlush = true;

                input.WriteLine("uci");
                ReadUntil(output, "uciok", 8000);

                input.WriteLine("setoption name Threads value 2");
                input.WriteLine("setoption name Hash value 64");
                input.WriteLine("setoption name Skill Level value 8");
                input.WriteLine("setoption name MultiPV value 5");
                input.WriteLine("isready");
                ReadUntil(output, "readyok", 8000);

                input.WriteLine("position fen " + fen);
                input.WriteLine("go movetime 850");

                float end = Time.realtimeSinceStartup + 7f;
                bool receivedBestMove = false;
                while (Time.realtimeSinceStartup < end)
                {
                    string line = ReadLine(output, 2500);
                    if (line == null) break;

                    if (line.StartsWith("info ", StringComparison.Ordinal))
                        ParseInfo(line, position, candidates);

                    if (line.StartsWith("bestmove ", StringComparison.Ordinal))
                    {
                        string[] tokens = line.Split(' ');
                        if (tokens.Length > 1) fallback = ParseUciMove(tokens[1], position);
                        receivedBestMove = true;
                        break;
                    }
                }

                input.WriteLine("quit");
                process.WaitForExit(1500);

                Move? chosen = ChooseCandidate(candidates, position, cards);
                if (chosen.HasValue) return new EngineResult { Move = chosen, Error = "" };
                if (fallback.HasValue) return new EngineResult { Move = fallback, Error = "" };
                if (!receivedBestMove) throw new TimeoutException("Stockfish did not return bestmove");
                return new EngineResult { Error = "Stockfish returned no legal move" };
            }
        }
        catch (Exception ex)
        {
            return new EngineResult { Error = "Stockfish error: " + ex.Message };
        }
    }

    static string ReadLine(StreamReader reader, int timeoutMs)
    {
        Task<string> read = reader.ReadLineAsync();
        if (!read.Wait(timeoutMs)) throw new TimeoutException("Timed out waiting for Stockfish");
        return read.Result;
    }

    static void ReadUntil(StreamReader reader, string expected, int timeoutMs)
    {
        float deadline = Time.realtimeSinceStartup + timeoutMs / 1000f;
        while (Time.realtimeSinceStartup < deadline)
        {
            string line = ReadLine(reader, timeoutMs);
            if (line == null) break;
            if (line.Trim() == expected) return;
        }
        throw new TimeoutException("Stockfish handshake timeout: " + expected);
    }

    static void ParseInfo(string line, Pos position, Dictionary<int, Candidate> candidates)
    {
        string[] t = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        int depth = 0, multipv = 1, score = 0, scoreAt = -1, pvAt = -1;
        for (int i = 0; i < t.Length; i++)
        {
            if (t[i] == "depth" && i + 1 < t.Length) int.TryParse(t[i + 1], out depth);
            else if (t[i] == "multipv" && i + 1 < t.Length) int.TryParse(t[i + 1], out multipv);
            else if (t[i] == "score") scoreAt = i;
            else if (t[i] == "pv") { pvAt = i; break; }
        }
        if (scoreAt < 0 || pvAt < 0 || scoreAt + 2 >= t.Length || pvAt + 1 >= t.Length) return;
        int raw;
        if (t[scoreAt + 1] == "cp" && int.TryParse(t[scoreAt + 2], out raw)) score = raw;
        else if (t[scoreAt + 1] == "mate" && int.TryParse(t[scoreAt + 2], out raw))
            score = raw > 0 ? 30000 - raw : -30000 - raw;
        else return;

        Move? move = ParseUciMove(t[pvAt + 1], position);
        if (!move.HasValue) return;
        Candidate old;
        if (!candidates.TryGetValue(multipv, out old) || depth >= old.Depth)
            candidates[multipv] = new Candidate { Move = move.Value, Score = score, Depth = depth };
    }

    static Move? ParseUciMove(string uci, Pos position)
    {
        if (string.IsNullOrEmpty(uci) || uci.Length < 4) return null;
        int from = (uci[1] - '1') * 8 + (uci[0] - 'a');
        int to = (uci[3] - '1') * 8 + (uci[2] - 'a');
        if (from < 0 || from >= 64 || to < 0 || to >= 64) return null;
        int promo = 0;
        if (uci.Length >= 5)
        {
            char p = char.ToLowerInvariant(uci[4]);
            promo = p == 'q' ? 5 : p == 'r' ? 4 : p == 'b' ? 3 : p == 'n' ? 2 : 0;
        }
        List<Move> legal = position.Legal();
        for (int i = 0; i < legal.Count; i++)
            if (legal[i].From == from && legal[i].To == to && legal[i].Promo == promo) return legal[i];
        return null;
    }

    static Move? ChooseCandidate(Dictionary<int, Candidate> candidates, Pos position, List<int> cards)
    {
        Candidate best = null;
        int bestScore = int.MinValue;
        foreach (Candidate candidate in candidates.Values)
        {
            int score = candidate.Score - CardRisk(position.Make(candidate.Move), cards);
            if (score > bestScore) { bestScore = score; best = candidate; }
        }
        return best == null ? (Move?)null : best.Move;
    }

    // Negative score from Stockfish's side-to-move perspective when a card can
    // create a tactical response that ordinary chess search does not represent.
    static int CardRisk(Pos afterBlackMove, List<int> cards)
    {
        int risk = 0;

        if (cards.Contains(1)) // Hammer: only non-king pieces up to rook are valid targets.
        {
            int bestTarget = 0;
            int[] values = { 0, 100, 320, 330, 500, 900, 0 };
            for (int sq = 0; sq < 64; sq++)
            {
                int k = Math.Abs(afterBlackMove.B[sq]);
                if (afterBlackMove.B[sq] < 0 && k >= 1 && k <= 4 && afterBlackMove.Attacked(sq, true))
                    bestTarget = Math.Max(bestTarget, values[k]);
            }
            risk += bestTarget / 4;
        }

        if (cards.Contains(7)) // Rebirth can turn any surviving white pawn into a queen.
        {
            int pawns = 0;
            for (int sq = 0; sq < 64; sq++) if (afterBlackMove.B[sq] == 1) pawns++;
            risk += pawns * 55;
        }

        if (cards.Contains(4)) risk += 35; // Revive adds another pawn to the position.
        if (cards.Contains(2)) risk += 55; // Freeze can remove the AI's next tempo.
        if (cards.Contains(5)) risk += 25; // Shield can protect a key white piece.
        if (cards.Contains(6)) risk += 30; // Fury improves the player's next capture reward.

        if (cards.Contains(0)) // Double Move: estimate the strongest two-ply capture sequence.
        {
            int bestFollowUp = 0;
            int[] values = { 0, 100, 320, 330, 500, 900, 0 };
            List<Move> firstMoves = afterBlackMove.Legal();
            for (int i = 0; i < firstMoves.Count; i++)
            {
                Pos once = afterBlackMove.Make(firstMoves[i]);
                once.White = true;
                List<Move> secondMoves = once.Legal();
                for (int j = 0; j < secondMoves.Count; j++)
                {
                    int target = Math.Abs(once.B[secondMoves[j].To]);
                    if (target > 0 && target < values.Length)
                        bestFollowUp = Math.Max(bestFollowUp, values[target]);
                }
            }
            risk += bestFollowUp / 3;
        }

        if (cards.Contains(3) && CanTeleportCheck(afterBlackMove))
            risk += 230;

        return risk;
    }

    static bool CanTeleportCheck(Pos position)
    {
        int king = Array.IndexOf(position.B, -6);
        if (king < 0) return false;
        for (int from = 0; from < 64; from++)
        {
            if (position.B[from] <= 0) continue;
            if (Math.Abs(position.B[from]) == 6) continue; // Teleport never relocates the king.
            for (int to = 0; to < 64; to++)
            {
                if (position.B[to] != 0) continue;
                Pos moved = position.Clone();
                moved.B[to] = moved.B[from];
                moved.B[from] = 0;
                if (moved.InCheck(false)) return true;
            }
        }
        return false;
    }
}
