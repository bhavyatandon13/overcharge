using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overcharge
{
    public enum RaceState { Countdown, Racing, Finished }

    /// <summary>
    /// Runs one race: the 3-2-1-GO countdown, the race clock, race positions and the finish.
    /// The race ends for the player when they complete all laps; the rest of the field keeps racing
    /// for a few seconds so the results screen can show where everyone ended up.
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        public TrackPath path;
        public int totalLaps = 3;
        public float parTime = 100f;
        public List<KartRacer> racers = new List<KartRacer>();
        public KartRacer player;

        public RaceState state = RaceState.Countdown;
        public float countdown = 3.99f;
        public float raceTime;
        public int finalPosition;

        public event Action<int> OnCountdownTick;   // 3, 2, 1, 0 (=GO)
        public event Action OnRaceStart;
        public event Action<int> OnPlayerFinished;  // final position
        public event Action<KartRacer, KartRacer> OnOvertake; // (passer, passed)

        int lastTick = 4;
        float finishGrace;

        void Update()
        {
            switch (state)
            {
                case RaceState.Countdown:
                    countdown -= Time.deltaTime;
                    int tick = Mathf.Max(0, Mathf.CeilToInt(countdown) - 0);
                    int shown = Mathf.Clamp(Mathf.FloorToInt(countdown) + 1, 0, 3);
                    if (countdown <= 0f)
                    {
                        state = RaceState.Racing;
                        foreach (var r in racers) r.kart.controlsLocked = false;
                        OnCountdownTick?.Invoke(0);
                        OnRaceStart?.Invoke();
                    }
                    else if (shown != lastTick) { lastTick = shown; OnCountdownTick?.Invoke(shown); }
                    break;

                case RaceState.Racing:
                    raceTime += Time.deltaTime;
                    TickRacers();
                    if (player != null && player.finished)
                    {
                        finalPosition = player.position;
                        state = RaceState.Finished;
                        finishGrace = 0f;
                        OnPlayerFinished?.Invoke(finalPosition);
                    }
                    break;

                case RaceState.Finished:
                    raceTime += Time.deltaTime;
                    TickRacers();
                    finishGrace += Time.deltaTime;
                    break;
            }
        }

        void TickRacers()
        {
            var before = new Dictionary<KartRacer, int>();
            foreach (var r in racers) before[r] = r.position;

            foreach (var r in racers)
            {
                r.Tick(raceTime, totalLaps);
                // Fell off the world or hopelessly stuck: put it back.
                if (r.kart.Position.y < -5f) r.Respawn();
            }
            SortPositions();

            // Overtake events (only counted for the player, for scoring later).
            if (player != null && state == RaceState.Racing)
            {
                foreach (var r in racers)
                {
                    if (r == player) continue;
                    if (before[player] > before[r] && player.position < r.position)
                    { player.overtakes++; OnOvertake?.Invoke(player, r); }
                }
            }
        }

        /// <summary>Finished karts rank by finish time; everyone else by distance travelled.</summary>
        public void SortPositions()
        {
            racers.Sort((a, b) =>
            {
                if (a.finished && b.finished) return a.finishTime.CompareTo(b.finishTime);
                if (a.finished) return -1;
                if (b.finished) return 1;
                return b.progress.CompareTo(a.progress);
            });
            for (int i = 0; i < racers.Count; i++) racers[i].position = i + 1;
        }
    }
}
