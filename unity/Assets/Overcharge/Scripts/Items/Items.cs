using UnityEngine;

namespace Overcharge
{
    public enum ItemType { None, Boost, Oil, Emp, Shield }
    public enum HitKind { Spin, Stall }

    /// <summary>Materials used by effects and pickups. Assigned once by GameBootstrap (they come from the scene).</summary>
    public static class GameAssets
    {
        public static Material kartBase, glow, shield, oil, boostPad, itemBox, particle;
        public static Material lightPool, shadowMat, smoke, skid, coin;
    }

    public static class ItemRoll
    {
        /// <summary>Karts further back get stronger items, leaders get defensive ones (the classic comeback mechanic).</summary>
        public static ItemType Roll(int position, int total)
        {
            // weights: Boost, Oil, Emp, Shield
            float[] w = position <= 2 ? new[] { 1f, 3f, 0f, 3f }
                      : position <= Mathf.CeilToInt(total * 0.67f) ? new[] { 3f, 2f, 2f, 2f }
                      : new[] { 4f, 1f, 4f, 1f };
            float sum = w[0] + w[1] + w[2] + w[3], r = Random.value * sum;
            for (int i = 0; i < 4; i++) { r -= w[i]; if (r <= 0f) return (ItemType)(i + 1); }
            return ItemType.Boost;
        }

        public static string Label(ItemType t) => t == ItemType.Boost ? "BOOST" : t == ItemType.Oil ? "OIL" : t == ItemType.Emp ? "EMP" : t == ItemType.Shield ? "SHIELD" : "";

        public static Color ColorOf(ItemType t) => t == ItemType.Boost ? new Color(1f, 0.75f, 0.1f)
            : t == ItemType.Oil ? new Color(0.7f, 0.5f, 1f)
            : t == ItemType.Emp ? new Color(0.3f, 0.9f, 1f)
            : t == ItemType.Shield ? new Color(0.3f, 1f, 0.5f) : Color.white;
    }

    /// <summary>Floating glowing box. Drive through it to get a random power-up; it comes back after a few seconds.</summary>
    public class ItemBox : MonoBehaviour
    {
        public float respawnTime = 3.5f;
        public static readonly System.Collections.Generic.List<ItemBox> All = new System.Collections.Generic.List<ItemBox>();
        public bool Available => rend != null && rend.enabled;
        Renderer rend; Collider col; float hiddenUntil; float phase;
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static void Create(Vector3 pos, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ItemBox";
            go.transform.SetParent(parent);
            go.transform.position = pos + Vector3.up * 1.1f;
            go.transform.localScale = Vector3.one * 1.1f;
            go.GetComponent<Renderer>().sharedMaterial = GameAssets.itemBox;
            var bc = go.GetComponent<BoxCollider>(); bc.isTrigger = true; bc.size = Vector3.one * 1.8f;
            go.AddComponent<ItemBox>();
        }

        void Awake() { rend = GetComponent<Renderer>(); col = GetComponent<Collider>(); phase = Random.value * 6f; }

        void Update()
        {
            if (!rend.enabled && Time.time >= hiddenUntil) { rend.enabled = true; col.enabled = true; }
            transform.rotation = Quaternion.Euler(35f, Time.time * 120f + phase, 35f);
            var p = transform.position; p.y = 1.1f + Mathf.Sin(Time.time * 2.5f + phase) * 0.18f; transform.position = p;
        }

        void OnTriggerEnter(Collider other)
        {
            var relay = other.GetComponent<KartBodyRelay>();
            if (relay == null) return;
            var items = relay.kart.GetComponent<KartItems>();
            if (items == null || !items.CanPickUp) return;
            var racer = relay.kart.GetComponent<KartRacer>();
            int pos = racer != null ? racer.position : 3;
            int total = RaceManager.Current != null ? RaceManager.Current.racers.Count : 6;
            // Rivals' item odds come from the AI Race Engineer: "low" = half the boxes give them nothing,
            // "high" = they get back-of-the-pack (stronger) items wherever they are.
            if (!relay.kart.IsPlayer)
            {
                string odds = GameSession.Difficulty.itemOdds;
                if (odds == "low" && Random.value < 0.5f) { rend.enabled = false; col.enabled = false; hiddenUntil = Time.time + respawnTime; return; }
                if (odds == "high") pos = total;
            }
            items.GiveItem(ItemRoll.Roll(pos, total));
            rend.enabled = false; col.enabled = false; hiddenUntil = Time.time + respawnTime;
        }
    }

    /// <summary>Glowing arrow pad on the road: a free speed boost and a bit of Supercharge.</summary>
    public class BoostPad : MonoBehaviour
    {
        public static void Create(Vector3 pos, Quaternion rot, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "BoostPad";
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(pos + Vector3.up * 0.07f, rot);
            go.transform.localScale = new Vector3(3.4f, 0.1f, 6.5f);
            go.GetComponent<Renderer>().sharedMaterial = GameAssets.boostPad;
            var bc = go.GetComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1f, 30f, 1f); // tall so fast karts can't skip it
            go.AddComponent<BoostPad>();
        }

        void OnTriggerEnter(Collider other)
        {
            var relay = other.GetComponent<KartBodyRelay>();
            if (relay == null) return;
            relay.kart.Boost(1.3f);
            var items = relay.kart.GetComponent<KartItems>();
            if (items != null) { items.AddCharge(0.08f); items.Say("BOOST PAD!", relay.kart); }
            if (relay.kart.IsPlayer) Sfx.Play("boost");
        }
    }

    /// <summary>A slick of oil left behind by a kart. The next kart to touch it spins out.</summary>
    public class OilSlick : MonoBehaviour
    {
        public KartItems owner;
        float armedAt, dieAt;

        public static void Create(Vector3 pos, KartItems owner)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "OilSlick";
            go.transform.position = pos + Vector3.up * 0.06f;
            go.transform.localScale = new Vector3(3.4f, 0.06f, 3.4f);
            go.GetComponent<Renderer>().sharedMaterial = GameAssets.oil;
            var bc = go.GetComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1f, 30f, 1f);
            var s = go.AddComponent<OilSlick>();
            s.owner = owner; s.armedAt = Time.time + 0.7f; s.dieAt = Time.time + 30f;
        }

        void Update() { if (Time.time > dieAt) Destroy(gameObject); }

        void OnTriggerStay(Collider other)
        {
            if (Time.time < armedAt) return;
            var relay = other.GetComponent<KartBodyRelay>();
            if (relay == null) return;
            var victim = relay.kart.GetComponent<KartItems>();
            if (victim == null || victim.kart.StallTimer > 0f) return;
            victim.Hit(HitKind.Spin, owner);
            if (!victim.Shielded) Destroy(gameObject);
        }
    }

    /// <summary>Expanding glowing ring: used for EMP pulses and impacts.</summary>
    public class RingFx : MonoBehaviour
    {
        float t, life = 0.5f, maxScale = 12f;

        public static void Spawn(Vector3 pos, Color color, float maxScale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.position = pos + Vector3.up * 0.6f;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = GameAssets.glow;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", color); mpb.SetColor("_EmissionColor", color * 3f);
            r.SetPropertyBlock(mpb);
            var fx = go.AddComponent<RingFx>(); fx.maxScale = maxScale;
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = t / life;
            float s = Mathf.Lerp(0.5f, maxScale, 1f - (1f - k) * (1f - k));
            transform.localScale = new Vector3(s, s * 0.12f, s); // flat ring-ish disc
            if (t >= life) Destroy(gameObject);
        }
    }
}
