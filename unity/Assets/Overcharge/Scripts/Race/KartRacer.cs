using System.Collections.Generic;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Race bookkeeping for one kart: which waypoint it is at, how many times it crossed the start line,
    /// lap times, wall hits per lap and its race position. Lap counting needs a full loop of the track between
    /// crossings so nobody can cheat by reversing over the line.
    /// </summary>
    public class KartRacer : MonoBehaviour
    {
        public KartController kart;
        public TrackPath path;
        public string racerName = "Racer";
        public bool isPlayer;
        public Color color = Color.white;

        public int index;               // current waypoint
        public int crossings;           // start-line crossings. 0 = still on the grid, 1 = lap 1 underway
        public int maxIndexThisLap;
        public float progress;          // metres travelled (used for ordering)
        public int position = 1;        // 1 = leading
        public bool finished;
        public float finishTime;
        public float bestLap = float.MaxValue;
        public int overtakes;           // scored overtakes (once per rival per lap)
        public int lastRespawnIndex;
        public readonly List<int> lapWallHits = new List<int>(); // wall hits during each completed lap

        float lapStart;
        int prevIndex, hitsAtLapStart;

        public int Lap(int totalLaps) => Mathf.Clamp(crossings, 1, totalLaps);
        public bool LapWasClean(int lap) => lapWallHits.Count >= lap && lapWallHits[lap - 1] == 0;

        public void Init(KartController k, TrackPath p, int startIndex)
        {
            kart = k; path = p;
            index = prevIndex = startIndex;
            maxIndexThisLap = startIndex;
            lastRespawnIndex = startIndex;
        }

        public void Tick(float raceTime, int totalLaps)
        {
            if (kart == null) return;
            index = path.AdvanceIndex(kart.Position, index);

            // Start-line crossing: index wraps from near the end to near the start.
            bool wrapped = prevIndex > path.Count * 0.8f && index < path.Count * 0.2f;
            if (wrapped && maxIndexThisLap > path.Count * 0.8f)
            {
                crossings++;
                if (crossings >= 2)
                {
                    float lap = raceTime - lapStart;
                    if (lap < bestLap) bestLap = lap;
                    lapWallHits.Add(kart.WallHits - hitsAtLapStart);
                }
                hitsAtLapStart = kart.WallHits;
                lapStart = raceTime;
                maxIndexThisLap = index;
                if (crossings >= totalLaps + 1 && !finished)
                {
                    finished = true;
                    finishTime = raceTime;
                }
            }
            else if (index > maxIndexThisLap && index - maxIndexThisLap < 40)
            {
                maxIndexThisLap = index;
            }
            prevIndex = index;
            if (index % 10 == 0) lastRespawnIndex = index;

            progress = crossings * path.totalLength + path.cum[index];
        }

        /// <summary>Put the kart back on the track at the last known good waypoint.</summary>
        public void Respawn()
        {
            int i = path.Wrap(lastRespawnIndex - 2);
            var rot = Quaternion.LookRotation(path.tan[i], Vector3.up);
            kart.Place(path.pos[i], rot);
            index = i; prevIndex = i;
        }
    }
}
