using UnityEngine;

namespace Overcharge
{
    public enum Personality { Aggressive, Defensive, ItemHunter }

    /// <summary>
    /// Numbers the AI Race Engineer (Claude, added in Phase 4) can change between races to keep the
    /// player's races close. Defaults here are the Level 1 "gentle" settings.
    /// </summary>
    [System.Serializable]
    public class DifficultyProfile
    {
        [Range(0.7f, 1.1f)] public float speedMultiplier = 0.88f; // 1.0 = as fast as the player's kart
        [Range(0f, 1f)] public float steeringPrecision = 0.75f;   // lower = wobblier lines
        [Range(0f, 1f)] public float itemAggression = 0.4f;       // how eagerly power-ups are used
        [Range(0.05f, 0.4f)] public float reactionDelay = 0.2f;   // seconds of steering lag
    }

    /// <summary>
    /// Rival driver. Follows the racing line with a look-ahead that grows with speed, brakes for sharp corners
    /// (using the track's curvature), keeps its own lane, avoids karts ahead, uses power-ups with personality,
    /// and speeds up or eases off slightly depending on how far it is from the player (so races stay close).
    /// Runs every frame with plain maths: no LLM involved in driving.
    /// </summary>
    public class AIDriver : MonoBehaviour
    {
        public KartController kart;
        public KartRacer racer;
        public KartItems items;
        public TrackPath path;
        public Personality personality = Personality.Defensive;
        public DifficultyProfile difficulty = new DifficultyProfile();
        public float laneOffset;        // preferred lane, -1..1 of the usable road width
        public RaceManager race;
        public bool isFinishedAutopilot; // the player's kart drives itself after the finish line

        float steerSmoothed, stuckTimer, noiseSeed, itemTimer;
        float driftHold, driftCooldown, driftDir;

        void Start() { noiseSeed = Random.value * 100f; }

        void Update()
        {
            if (kart == null || path == null) return;
            if (kart.controlsLocked && !isFinishedAutopilot) return;

            float speed = Mathf.Max(0f, kart.Speed);
            // Final lap: the whole field pushes harder.
            float push = race != null && race.FinalLapPush && !isFinishedAutopilot ? 1.03f : 1f;
            kart.speedMultiplier = difficulty.speedMultiplier * RubberBand() * push;
            float spacing = path.totalLength / path.Count;

            // Look further ahead the faster we go.
            float lookMeters = 10f + speed * 0.7f;
            int ahead = path.Wrap(racer.index + Mathf.Max(2, Mathf.RoundToInt(lookMeters / spacing)));

            // Lane: stay in our own lane, aggressive drivers hunt the kart ahead, plus a slow weave for variety.
            float lane = laneOffset;
            var target = ClosestAhead(8f, 40f);
            if (personality == Personality.Aggressive && target != null)
                lane = Mathf.Clamp(path.LateralOffset(target.kart.Position, ahead) / path.halfWidth, -0.7f, 0.7f);
            lane += (Mathf.PerlinNoise(Time.time * 0.3f, noiseSeed) - 0.5f) * 0.3f * (1f - difficulty.steeringPrecision);
            lane = Mathf.Clamp(lane, -0.65f, 0.65f);

            Vector3 aim = path.pos[ahead] + path.right[ahead] * (lane * path.halfWidth);

            // Item hunters swing towards the nearest item box when their slot is empty.
            if (personality == Personality.ItemHunter && items != null && items.held == ItemType.None)
            {
                ItemBox best = null; float bestD = 45f;
                foreach (var b in ItemBox.All)
                {
                    if (!b.Available) continue;
                    Vector3 d = b.transform.position - kart.Position; d.y = 0;
                    float dist = d.magnitude;
                    if (dist < bestD && Vector3.Dot(d.normalized, kart.transform.forward) > 0.6f) { best = b; bestD = dist; }
                }
                if (best != null) aim = Vector3.Lerp(aim, best.transform.position, 0.75f);
            }

            // Don't ram karts right in front: nudge sideways.
            var blocker = ClosestAhead(0f, 9f);
            if (blocker != null)
            {
                float side = path.LateralOffset(blocker.kart.Position, racer.index);
                float mine = path.LateralOffset(kart.Position, racer.index);
                aim += path.right[ahead] * (mine >= side ? 3f : -3f);
            }

            Vector3 to = aim - kart.Position; to.y = 0;
            float angle = Vector3.SignedAngle(kart.transform.forward, to, Vector3.up);
            float steerTarget = Mathf.Clamp(angle / 28f, -1f, 1f);
            steerSmoothed = Mathf.MoveTowards(steerSmoothed, steerTarget, Time.deltaTime / (0.05f + difficulty.reactionDelay));

            // Brake for corners: sharper turn ahead => lower target speed.
            float turn = path.TurnAhead(racer.index, Mathf.RoundToInt((20f + speed * 1.2f) / spacing));
            float cornerSpeed = Mathf.Lerp(kart.maxSpeed * kart.speedMultiplier, 11f, Mathf.InverseLerp(10f, 70f, turn));
            float throttle = speed < cornerSpeed ? 1f : 0f;
            float brake = speed > cornerSpeed + 4f ? 0.6f : 0f;

            // Drifting: everyone drifts in the big corners for mini-turbos. Once a drift starts the driver commits to it
            // (keeps drift held and keeps turning) long enough to charge a boost: blue for most, orange for aggressive.
            float steerOut = steerSmoothed;
            if (driftCooldown > 0f) driftCooldown -= Time.deltaTime;
            bool wantDrift = turn > (personality == Personality.Aggressive ? 16f : 22f) && speed > 15f && Mathf.Abs(steerSmoothed) > 0.3f;
            if (driftHold <= 0f && driftCooldown <= 0f && wantDrift)
            {
                driftHold = personality == Personality.Aggressive ? KartController.Tier2Time + 0.15f : KartController.Tier1Time + 0.25f;
                driftDir = Mathf.Sign(steerSmoothed);
            }
            bool drifting = driftHold > 0f;
            if (drifting)
            {
                driftHold -= Time.deltaTime;
                if (Mathf.Abs(steerOut) < 0.3f || Mathf.Sign(steerOut) != driftDir) steerOut = driftDir * 0.3f;
                if (driftHold <= 0f) driftCooldown = 1.5f;
            }

            kart.input = new KartInputState
            {
                throttle = throttle,
                brake = brake,
                steer = steerOut,
                drift = drifting,
            };

            UseItems(turn, speed);

            // Stuck? Put the kart back on the line.
            if (kart.Speed < 1.5f && kart.StallTimer <= 0f) stuckTimer += Time.deltaTime; else stuckTimer = 0f;
            if (stuckTimer > 2.5f) { racer.Respawn(); stuckTimer = 0f; }
            float off = Mathf.Abs(path.LateralOffset(kart.Position, racer.index));
            if (off > path.halfWidth * 2.2f) { racer.Respawn(); }
        }

        /// <summary>Slightly slow down when far ahead of the player and speed up when far behind: keeps the race close.</summary>
        float RubberBand()
        {
            if (race == null || race.player == null || isFinishedAutopilot) return 1f;
            float gap = racer.progress - race.player.progress; // metres ahead (+) or behind (-) the player
            // Stronger catch-up than before so the pack stays in sight and keeps attacking.
            return Mathf.Clamp(1f - gap * 0.0018f, 0.90f, 1.12f);
        }

        void UseItems(float turn, float speed)
        {
            if (items == null) return;
            if (items.ChargeFull && turn < 20f) items.TryOverdrive();
            if (items.held == ItemType.None) { itemTimer = 0f; return; }

            itemTimer += Time.deltaTime;
            float wait = Mathf.Lerp(2.4f, 0.6f, difficulty.itemAggression) + (personality == Personality.ItemHunter ? -0.3f : 0f);
            if (itemTimer < wait) return;

            bool use = false;
            switch (items.held)
            {
                case ItemType.Boost: use = turn < 15f && speed > 10f; break;
                case ItemType.Shield: use = items.FindChaserBehind(24f) != null; break;
                case ItemType.Oil: use = items.FindChaserBehind(18f) != null; break;
                case ItemType.Emp: use = items.FindTargetAhead(personality == Personality.Aggressive ? 55f : 38f) != null; break;
            }
            if (itemTimer > 12f && items.held != ItemType.Emp) use = true; // don't sit on an item forever
            if (use && items.UseItem()) itemTimer = 0f;
        }

        /// <summary>Nearest other kart that is in front of us, between minDist and maxDist metres away.</summary>
        KartRacer ClosestAhead(float minDist, float maxDist)
        {
            if (race == null) return null;
            KartRacer best = null; float bestD = maxDist;
            foreach (var r in race.racers)
            {
                if (r == racer) continue;
                Vector3 d = r.kart.Position - kart.Position; d.y = 0;
                float dist = d.magnitude;
                if (dist < minDist || dist > bestD) continue;
                if (Vector3.Dot(d.normalized, kart.transform.forward) < 0.85f) continue; // in front of us
                best = r; bestD = dist;
            }
            return best;
        }
    }
}
