using System;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Coins a kart is carrying this race. Each coin adds a little top speed (up to 10 coins), so collecting is worth
    /// it; getting hit by Oil or an EMP, or slamming a wall, makes you drop some. Rivals collect coins too.
    /// </summary>
    public class KartCoins : MonoBehaviour
    {
        public const int Max = 20;
        public const float SpeedPerCoin = 0.005f;   // +0.5% top speed per coin, +10% at 20
        public const int SuperEvery = 10;           // every 10 coins collected fires a Super Boost

        public KartController kart;
        public int count;           // carried now (0..10)
        public int collected;       // total picked up this race (for score and garage coins)
        public event Action<int> OnChanged; // +n picked up, -n dropped
        public event Action OnSuperBoost;
        public int superProgress;   // coins toward the next Super Boost (0..9)

        public static float SpeedBonus(int coins) => 1f + SpeedPerCoin * Mathf.Clamp(coins, 0, Max);
        public static int AfterHit(int coins, int lose) => Mathf.Max(0, coins - lose);

        public void Init(KartController k)
        {
            kart = k;
            kart.OnImpact += v => { if (v > 14f) Drop(1); }; // only a hard crash costs a coin
        }

        public void Add()
        {
            collected++;
            if (count < Max) count++;
            kart.coinBonus = SpeedBonus(count);
            OnChanged?.Invoke(1);
            if (++superProgress >= SuperEvery)
            {
                superProgress = 0;
                kart.SuperBoost(3f);          // every 10 coins: 3 s of top speed
                OnSuperBoost?.Invoke();
            }
        }

        public void Drop(int n)
        {
            if (count == 0) return;
            int before = count;
            count = AfterHit(count, n);
            kart.coinBonus = SpeedBonus(count);
            OnChanged?.Invoke(count - before);
        }
    }

    /// <summary>A spinning gold coin. Drive through it to collect; it comes back a few seconds later for the next lap.</summary>
    public class Coin : MonoBehaviour
    {
        const float Respawn = 6f;
        Renderer rend; Collider col; float hiddenUntil, phase;

        public static void Create(Vector3 groundPos, Transform parent)
        {
            var go = new GameObject("Coin");
            go.transform.SetParent(parent);
            go.transform.position = groundPos + Vector3.up * 0.9f;
            go.transform.localScale = new Vector3(0.12f, 0.75f, 0.75f); // the cylinder runs along X: a thin disc
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.CylinderX();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = GameAssets.coin;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(12f, 3f, 2.6f); // generous: karts are fast
            go.AddComponent<Coin>();
        }

        void Awake() { rend = GetComponent<Renderer>(); col = GetComponent<Collider>(); phase = UnityEngine.Random.value * 6f; }

        void Update()
        {
            if (!rend.enabled && Time.time >= hiddenUntil) { rend.enabled = true; col.enabled = true; }
            transform.rotation = Quaternion.Euler(0f, Time.time * 200f + phase * 30f, 0f);
        }

        void OnTriggerEnter(Collider other)
        {
            var relay = other.GetComponent<KartBodyRelay>();
            if (relay == null) return;
            var coins = relay.kart.GetComponent<KartCoins>();
            if (coins == null) return;
            coins.Add();
            if (relay.kart.IsPlayer) Sfx.Play("coin", 0.6f);
            rend.enabled = false; col.enabled = false; hiddenUntil = Time.time + Respawn;
        }
    }

    /// <summary>
    /// Lays out the coins: lines along the racing line on the straights, plus riskier lines hugging the inside kerb
    /// at each corner apex (the fast line, but easy to clip the wall).
    /// </summary>
    public static class CoinPlacer
    {
        public static int Place(TrackPath path)
        {
            var root = new GameObject("Coins").transform;
            int placed = 0;
            float spacing = path.totalLength / path.Count;
            int step = Mathf.Max(1, Mathf.RoundToInt(5f / spacing)); // a coin every ~5 m within a line

            // Inside-of-corner lines (risk / reward).
            foreach (var c in path.corners)
            {
                float inside = c.direction * (path.halfWidth - 2.4f);
                for (int k = -3; k <= 3; k++)
                {
                    int i = path.Wrap(c.apex + k * step);
                    Coin.Create(path.pos[i] + path.right[i] * inside, root); placed++;
                }
            }

            // Straight-line coin trails, gently weaving so you have to steer for them.
            for (int i = 0; i < path.Count; i += step * 8)
            {
                if (path.cornerOf != null && path.cornerOf[i] >= 0) continue;
                float lane = ((i / (step * 8)) % 3 - 1) * path.halfWidth * 0.45f;
                for (int k = 0; k < 6; k++)
                {
                    int j = path.Wrap(i + k * step);
                    if (path.cornerOf != null && path.cornerOf[j] >= 0) break;
                    Coin.Create(path.pos[j] + path.right[j] * lane, root); placed++;
                }
            }
            return placed;
        }
    }

    /// <summary>
    /// Slipstream: tuck in behind another kart and you build up a tow; hold it and you get a speed burst to slingshot
    /// past. Works for everyone, so rivals can do it to you too.
    /// </summary>
    public class Slipstream : MonoBehaviour
    {
        public KartController kart;
        public float charge;        // 0..1 while drafting
        public bool Drafting { get; private set; }
        public event Action OnSlingshot;

        const float BuildTime = 1.1f;
        float cooldown;

        void Update()
        {
            if (kart == null || kart.controlsLocked) return;
            if (cooldown > 0f) { cooldown -= Time.deltaTime; Drafting = false; charge = 0f; return; }
            Drafting = kart.Speed > 14f && FindKartAhead() != null;
            charge = Drafting ? charge + Time.deltaTime / BuildTime : Mathf.Max(0f, charge - Time.deltaTime);
            if (charge >= 1f)
            {
                kart.Boost(1.2f);
                charge = 0f; cooldown = 2.5f;
                OnSlingshot?.Invoke();
            }
        }

        KartRacer FindKartAhead()
        {
            var race = RaceManager.Current;
            if (race == null) return null;
            foreach (var r in race.racers)
            {
                if (r.kart == kart) continue;
                Vector3 d = r.kart.Position - kart.Position; d.y = 0;
                float dist = d.magnitude;
                if (dist < 3f || dist > 16f) continue;
                if (Vector3.Angle(kart.transform.forward, d) < 11f) return r; // right behind it, lined up
            }
            return null;
        }
    }
}
