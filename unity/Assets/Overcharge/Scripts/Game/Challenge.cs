using UnityEngine;

namespace Overcharge
{
    public enum ChallengeType { NoWallHitsLap, FinishPositionAtLeast, OvertakesAtLeast, DriftBoostsAtLeast, ItemHitsAtLeast, LapTimeUnder }

    /// <summary>
    /// A short, fair goal for one race, checked by the game itself (+300 points when done). In Phase 4 Claude writes
    /// these from the player's weak spots; the types here are exactly the ones the AI is allowed to choose from.
    /// </summary>
    public class Challenge
    {
        public ChallengeType type;
        public float target;
        public int lap;         // for NoWallHitsLap (1..3)
        public string text;
        public bool done;

        public static Challenge Pick(System.Random rng)
        {
            switch (rng.Next(6))
            {
                case 0: return new Challenge { type = ChallengeType.OvertakesAtLeast, target = 3, text = "Overtake 3 rivals" };
                case 1: return new Challenge { type = ChallengeType.DriftBoostsAtLeast, target = 2, text = "Land 2 drift boosts" };
                case 2: return new Challenge { type = ChallengeType.ItemHitsAtLeast, target = 1, text = "Hit a rival with a power-up" };
                case 3: return new Challenge { type = ChallengeType.FinishPositionAtLeast, target = 3, text = "Finish on the podium (top 3)" };
                case 4: return new Challenge { type = ChallengeType.NoWallHitsLap, lap = 2, text = "Drive lap 2 without touching a wall" };
                default: return new Challenge { type = ChallengeType.LapTimeUnder, target = 52f, text = "Set a lap under 0:52" };
            }
        }

        /// <summary>Check progress. Once done it stays done.</summary>
        public bool Check(KartRacer player, KartItems items, int finishPosition)
        {
            if (done) return true;
            switch (type)
            {
                case ChallengeType.OvertakesAtLeast: done = player.overtakes >= target; break;
                case ChallengeType.DriftBoostsAtLeast: done = player.kart.DriftBoosts >= target; break;
                case ChallengeType.ItemHitsAtLeast: done = items != null && items.itemHits >= target; break;
                case ChallengeType.FinishPositionAtLeast: done = finishPosition > 0 && finishPosition <= target; break;
                case ChallengeType.LapTimeUnder: done = player.bestLap < target; break;
                case ChallengeType.NoWallHitsLap: done = player.LapWasClean(lap); break;
            }
            return done;
        }
    }
}
