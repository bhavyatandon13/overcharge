using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Overcharge.Tests
{
    public class RaceSmokeTests
    {
        /// <summary>
        /// Loads Neon City, lets the player's kart sit still, and checks every AI rival completes a full lap
        /// without getting stuck. Time is fixed at 0.02 s per frame so the test is fast and repeatable.
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator EveryRival_CompletesALap_WithoutGettingStuck()
        {
            Time.captureDeltaTime = 0.02f;
            SceneManager.LoadScene("NeonCity");
            yield return null; yield return null;

            var race = Object.FindFirstObjectByType<RaceManager>();
            Assert.IsNotNull(race, "RaceManager should exist in the scene");
            Assert.AreEqual(6, race.racers.Count, "1 player + 5 rivals");
            Assert.AreEqual(RaceState.Menu, race.state, "race waits on the welcome screen");
            race.BeginCountdown();

            float limit = 240f; // simulated seconds
            while (race.raceTime < limit && !AllRivalsDone(race)) yield return null;
            Time.captureDeltaTime = 0f;

            foreach (var r in race.racers)
            {
                if (r.isPlayer) continue;
                var it = r.GetComponent<KartItems>();
                Debug.Log($"[SmokeTest] {r.racerName}: crossings={r.crossings} bestLap={r.bestLap:0.0}s wallHits={r.kart.WallHits} lapWallHits=[{string.Join(",", r.lapWallHits)}] itemHitsMade={it.itemHits} driftBoosts={r.kart.DriftBoosts} coins={r.GetComponent<KartCoins>().collected}");
                Assert.GreaterOrEqual(r.crossings, 2, r.racerName + " should have completed at least one lap");
            }
        }

        static bool AllRivalsDone(RaceManager race)
        {
            foreach (var r in race.racers) if (!r.isPlayer && r.crossings < 2) return false;
            return true;
        }
    }
}
