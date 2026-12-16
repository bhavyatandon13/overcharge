using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overcharge
{
    public enum RaceState { Menu, Countdown, Racing, Finished }

    /// <summary>
    /// Runs one race: waits on the welcome screen, then the 3-2-1-GO countdown, the race clock, race positions
    /// and the finish. The race ends for the player when they complete all laps; the rest of the field keeps
    /// racing so the results can show where everyone ended up.
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        public static RaceManager Current { get; private set; }

        public TrackPath path;
        public int totalLaps = 3;
        public float parTime = 125f;
        public List<KartRacer> racers = new List<KartRacer>();
        public KartRacer player;

        public RaceState state = RaceState.Menu;
        public float countdown = 3.99f;
        public float raceTime;
        public int finalPosition;

        public event Action<int> OnCountdownTick;   // 3, 2, 1, 0 (=GO)
        public event Action OnRaceStart;
        public event Action<int> OnPlayerFinished;  // final position
        public event Action<KartRacer, KartRacer> OnOvertake; // (passer, passed)

        /// <summary>True once the race leader starts the final lap: rivals push harder (see AIDriver).</summary>
        public bool FinalLapPush { get; private set; }
        public event Action OnFinalLapPush;

        int lastTick = 4;
        float playerStuck; bool playerMoved;
        readonly HashSet<long> scoredOvertakes = new HashSet<long>();

        void Awake() { Current = this; }
        void OnDestroy() { if (Current == this) Current = null; }

        /// <summary>Called when the player presses PLAY (or straight away after "Race again").</summary>
        public void BeginCountdown()
        {
            if (state != RaceState.Menu) return;
            state = RaceState.Countdown;
            countdown = 3.99f; lastTick = 4;
        }

        void Update()
        {
            switch (state)
            {
                case RaceState.Countdown:
                    countdown -= Time.deltaTime;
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
                    WatchPlayerStuck();
                    if (player != null && player.finished)
                    {
                        finalPosition = player.position;
                        state = RaceState.Finished;
                        OnPlayerFinished?.Invoke(finalPosition);
                    }
                    break;

                case RaceState.Finished:
                    raceTime += Time.deltaTime;
                    TickRacers();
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
                if (r.kart.Position.y < -5f) r.Respawn(); // fell off the world
            }
            SortPositions();

            if (!FinalLapPush && racers.Count > 0 && racers[0].crossings >= totalLaps)
            {
                FinalLapPush = true;
                OnFinalLapPush?.Invoke();
            }

            // Overtakes count for the player only, once per rival per lap, so swapping places can't be farmed.
            if (player != null && state == RaceState.Racing)
            {
                foreach (var r in racers)
                {
                    if (r == player) continue;
                    if (before[player] > before[r] && player.position < r.position)
                    {
                        long key = (long)racers.IndexOf(r) * 100 + player.Lap(totalLaps);
                        if (scoredOvertakes.Add(key))
                        {
                            player.overtakes++;
                            var items = player.GetComponent<KartItems>();
                            if (items != null) items.AddCharge(0.12f);
                            OnOvertake?.Invoke(player, r);
                        }
                    }
                }
            }
        }

        /// <summary>If the player stops for 3 s or leaves the road far behind, put them back on the line.</summary>
        void WatchPlayerStuck()
        {
            if (player == null) return;
            if (player.kart.Speed > 3f) playerMoved = true;   // don't punish a player who is still reading the screen at GO
            bool stuck = playerMoved && Mathf.Abs(player.kart.Speed) < 1.2f && player.kart.StallTimer <= 0f;
            playerStuck = stuck ? playerStuck + Time.deltaTime : 0f;
            float off = Mathf.Abs(path.LateralOffset(player.kart.Position, player.index));
            if (playerStuck > 3f || off > path.halfWidth * 2.2f)
            {
                player.Respawn();
                playerStuck = 0f;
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
