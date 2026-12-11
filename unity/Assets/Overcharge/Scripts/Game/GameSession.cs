using System.Collections.Generic;
using UnityEngine;

namespace Overcharge
{
    /// <summary>One line of the results screen: a label and its points.</summary>
    public struct ScoreLine { public string label; public int points; public ScoreLine(string l, int p) { label = l; points = p; } }

    /// <summary>The scoring rules, as a pure function so they can be unit tested.</summary>
    public static class ScoreCalculator
    {
        public static int PositionPoints(int position) => position == 1 ? 1000 : position == 2 ? 700 : position == 3 ? 500 : 0;

        public static List<ScoreLine> Compute(int position, int overtakes, int itemHits, int driftBoosts, bool challengeDone, float raceTime, float parTime)
        {
            var lines = new List<ScoreLine>();
            int pp = PositionPoints(position);
            lines.Add(new ScoreLine("Finished " + Ordinal(position), pp));
            if (overtakes > 0) lines.Add(new ScoreLine("Overtakes x" + overtakes, overtakes * 50));
            if (itemHits > 0) lines.Add(new ScoreLine("Power-up hits x" + itemHits, itemHits * 100));
            if (driftBoosts > 0) lines.Add(new ScoreLine("Drift boosts x" + driftBoosts, driftBoosts * 25));
            if (challengeDone) lines.Add(new ScoreLine("AI challenge", 300));
            int timeBonus = Mathf.Max(0, Mathf.RoundToInt((parTime - raceTime) * 10f));
            if (timeBonus > 0) lines.Add(new ScoreLine("Time bonus", timeBonus));
            return lines;
        }

        public static int Total(List<ScoreLine> lines) { int t = 0; foreach (var l in lines) t += l.points; return t; }
        public static bool IsWin(int position) => position <= 3;
        public static string Ordinal(int n) => n == 1 ? "1st" : n == 2 ? "2nd" : n == 3 ? "3rd" : n + "th";
    }

    /// <summary>
    /// The run: lives, score, coins, best score. Lives the whole browser session and is saved with PlayerPrefs
    /// (which persists in the browser) so best score and coins survive a refresh.
    /// </summary>
    public static class GameSession
    {
        public const int StartLives = 3;
        public static int Lives = StartLives;
        public static int Score;           // points banked this run
        public static bool SkipWelcome;    // true after "Race again" so we go straight to the countdown

        public static int BestScore { get => PlayerPrefs.GetInt("oc_best", 0); private set => PlayerPrefs.SetInt("oc_best", value); }
        public static int Coins { get => PlayerPrefs.GetInt("oc_coins", 0); private set => PlayerPrefs.SetInt("oc_coins", value); }
        public static float BestLap { get => PlayerPrefs.GetFloat("oc_bestlap_1", 0f); private set => PlayerPrefs.SetFloat("oc_bestlap_1", value); }

        public enum Outcome { Win, LostLife, GameOver }

        public class RaceResult
        {
            public int position; public float time;
            public List<ScoreLine> lines; public int total;
            public Outcome outcome; public int coinsEarned; public bool newBest;
        }

        /// <summary>Apply a finished race to the run: bank points or lose a life, give coins, save the best.</summary>
        public static RaceResult Finish(int position, float raceTime, float bestLap, int overtakes, int itemHits, int driftBoosts, bool challengeDone, float parTime)
        {
            var r = new RaceResult { position = position, time = raceTime };
            r.lines = ScoreCalculator.Compute(position, overtakes, itemHits, driftBoosts, challengeDone, raceTime, parTime);
            r.total = ScoreCalculator.Total(r.lines);

            if (ScoreCalculator.IsWin(position))
            {
                Score += r.total;
                r.outcome = Outcome.Win;
                r.coinsEarned = Mathf.Max(10, r.total / 20);
                Coins += r.coinsEarned;
                if (bestLap > 0f && bestLap < 9999f && (BestLap <= 0f || bestLap < BestLap)) BestLap = bestLap;
            }
            else
            {
                Lives--;
                r.outcome = Lives <= 0 ? Outcome.GameOver : Outcome.LostLife;
                r.coinsEarned = 5; Coins += 5;
            }

            if (Score > BestScore) { BestScore = Score; r.newBest = true; }
            PlayerPrefs.Save();
            return r;
        }

        public static void NewRun() { Lives = StartLives; Score = 0; }
    }
}
