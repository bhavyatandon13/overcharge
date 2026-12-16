using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overcharge
{
    // Data sent to /api/race-ai when a race ends, and the reply. Plain [Serializable] classes so Unity's JsonUtility
    // can write and read them (field names match the JSON keys the server uses).

    [Serializable] public class CornerResult { public string id; public float timeLost, playerTime, bestRivalTime; }
    [Serializable] public class DifficultySettings { public float rivalSpeed = 0.95f, aggression = 0.5f; public string itemOdds = "normal"; public float reactionDelay = 0.15f; } // first-race defaults: a close pack
    [Serializable] public class PastRace { public string track = "neon_city"; public int finishPosition; public float totalTime, bestLap; public int wallHits, driftBoosts, itemHits, overtakes; }
    [Serializable] public class PastRaceList { public List<PastRace> races = new List<PastRace>(); }

    [Serializable]
    public class RaceSummary
    {
        public string track = "neon_city", car = "SPARK";
        public int finishPosition;
        public float totalTime, bestLap;
        public float[] lapTimes;
        public CornerResult[] corners;
        public int wallHits, itemsPickedUp, itemsUsed, itemHits, driftBoosts, overtakes, livesLeft;
        public bool challengeDone;
        public DifficultySettings difficulty;
        public PastRace[] history;

        /// <summary>Build the summary from the finished race. Corner "time lost" compares the player's best pass with
        /// the fastest rival's best pass through the same corner.</summary>
        public static RaceSummary Build(RaceManager race, KartRacer player, KartItems items, Challenge challenge)
        {
            var path = race.path;
            var corners = new List<CornerResult>();
            for (int c = 0; c < path.corners.Length; c++)
            {
                float mine = player.cornerBest[c];
                if (mine == float.MaxValue) continue;
                float bestRival = float.MaxValue;
                foreach (var r in race.racers) if (!r.isPlayer && r.cornerBest[c] < bestRival) bestRival = r.cornerBest[c];
                if (bestRival == float.MaxValue) bestRival = mine;
                corners.Add(new CornerResult
                {
                    id = "C" + path.corners[c].id,
                    timeLost = Mathf.Clamp(mine - bestRival, 0f, 60f),
                    playerTime = Mathf.Min(mine, 120f), bestRivalTime = Mathf.Min(bestRival, 120f),
                });
            }
            var laps = player.lapTimes.Count > 5 ? player.lapTimes.GetRange(0, 5) : player.lapTimes;
            return new RaceSummary
            {
                car = CarCatalog.Get(GameSession.SelectedCar).name,
                finishPosition = Mathf.Clamp(player.position, 1, 6),
                totalTime = Mathf.Clamp(player.finishTime, 0f, 1200f),
                bestLap = player.bestLap < float.MaxValue ? Mathf.Clamp(player.bestLap, 0f, 600f) : 0f,
                lapTimes = laps.ToArray(),
                corners = corners.ToArray(),
                wallHits = Mathf.Min(player.kart.WallHits, 500),
                itemsPickedUp = Mathf.Min(items.itemsPickedUp, 100), itemsUsed = Mathf.Min(items.itemsUsed, 100),
                itemHits = Mathf.Min(items.itemHits, 100), driftBoosts = Mathf.Min(player.kart.DriftBoosts, 200),
                overtakes = Mathf.Min(player.overtakes, 200), livesLeft = Mathf.Clamp(GameSession.Lives, 0, 3),
                challengeDone = challenge != null && challenge.done,
                difficulty = GameSession.Difficulty,
                history = GameSession.History.ToArray(),
            };
        }

        public PastRace ToPast() => new PastRace
        {
            finishPosition = finishPosition, totalTime = totalTime, bestLap = bestLap,
            wallHits = wallHits, driftBoosts = driftBoosts, itemHits = itemHits, overtakes = overtakes,
        };
    }

    [Serializable] public class AiEngineer { public float rivalSpeed, aggression, reactionDelay; public string itemOdds, reason, source; }
    [Serializable] public class AiChallenge { public string text, type, source; public float target; public int lap; }
    [Serializable] public class AiTip { public string text, corner; public float secondsLost; }
    [Serializable] public class AiCoach { public AiTip[] tips; public string[] basedOn; public string source; }

    [Serializable]
    public class AiResponse
    {
        public string source;           // "claude", "partial", "fallback" (server) or "offline" (game could not reach the server)
        public AiEngineer engineer;
        public AiChallenge challenge;
        public AiCoach coach;
    }
}
