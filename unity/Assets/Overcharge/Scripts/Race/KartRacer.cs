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
        public readonly List<float> lapTimes = new List<float>();
        public float[] cornerBest;      // fastest clean pass through each corner, seconds (MaxValue = none yet)

        float lapStart;
        int prevIndex, hitsAtLapStart;
        int curCorner = -1; float cornerEnter; bool cornerEnteredCleanly;

        public int Lap(int totalLaps) => Mathf.Clamp(crossings, 1, totalLaps);
        public bool LapWasClean(int lap) => lapWallHits.Count >= lap && lapWallHits[lap - 1] == 0;

        public void Init(KartController k, TrackPath p, int startIndex)
        {
            kart = k; path = p;
            index = prevIndex = startIndex;
            maxIndexThisLap = startIndex;
            lastRespawnIndex = startIndex;
            cornerBest = new float[p.corners.Length];
            for (int i = 0; i < cornerBest.Length; i++) cornerBest[i] = float.MaxValue;
        }

        /// <summary>
        /// Times each pass through a corner. A pass only counts if the kart entered near the corner's start and left
        /// near its end (so respawns and shortcuts don't create fake fast times). Used for "time lost per corner".
        /// </summary>
        void TrackCorners(float raceTime)
        {
            if (path.cornerOf == null || path.corners.Length == 0) return;
            int c = path.cornerOf[index];
            if (c == curCorner) return;
            if (curCorner >= 0 && cornerEnteredCleanly && crossings >= 1 && !finished)
            {
                var k = path.corners[curCorner];
                bool leftNearEnd = path.Wrap(index - k.end) <= 4;
                float t = raceTime - cornerEnter;
                if (leftNearEnd && t > 0.3f && t < cornerBest[curCorner]) cornerBest[curCorner] = t;
            }
            curCorner = c;
            cornerEnter = raceTime;
            cornerEnteredCleanly = c >= 0 && path.Wrap(index - path.corners[c].start) <= 4;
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
                    lapTimes.Add(lap);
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
            TrackCorners(raceTime);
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
