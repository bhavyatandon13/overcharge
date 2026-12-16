using System;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// A kart's power-up slot, shield and Supercharge meter.
    /// Supercharge fills from drift boosts, overtakes, boost pads and hitting rivals; when full, Overdrive gives
    /// 4 seconds of top speed during which nothing can hit you.
    /// </summary>
    public class KartItems : MonoBehaviour
    {
        public KartController kart;
        public KartRacer racer;

        public ItemType held = ItemType.None;
        public float charge;            // Supercharge meter, 0..1
        public float shieldTime;
        public float overdriveTime;
        public int itemHits;            // rivals this kart has hit with Oil / EMP (scores points, feeds challenges)
        public int itemsPickedUp, itemsUsed; // for the AI Coach ("you collected 4 items but used 1")

        public bool Overdrive => overdriveTime > 0f;
        public bool Shielded => shieldTime > 0f || Overdrive;
        public bool CanPickUp => held == ItemType.None;
        public bool ChargeFull => charge >= 1f;

        public event Action<ItemType> OnPickup;
        public event Action<string> OnMessage;

        public const float OverdriveSeconds = 4f;

        void Update()
        {
            if (shieldTime > 0f) shieldTime -= Time.deltaTime;
            if (overdriveTime > 0f)
            {
                overdriveTime -= Time.deltaTime;
                if (overdriveTime <= 0f) kart.overdrive = false;
            }
        }

        public void Say(string msg, KartController who) { if (who.IsPlayer) OnMessage?.Invoke(msg); }

        public void AddCharge(float v) { if (!Overdrive) charge = Mathf.Min(1f, charge + v); }

        public void GiveItem(ItemType t)
        {
            held = t;
            itemsPickedUp++;
            OnPickup?.Invoke(t);
            if (kart.IsPlayer) Sfx.Play("pickup");
        }

        /// <summary>Use the held item. Returns false if there was nothing to use or nothing to aim at.</summary>
        public bool UseItem()
        {
            if (held == ItemType.None || kart.controlsLocked) return false;
            switch (held)
            {
                case ItemType.Boost:
                    kart.Boost(1.8f); AddCharge(0.05f);
                    if (kart.IsPlayer) { Sfx.Play("boost"); ChaseCamera.Shake(0.15f); }
                    break;
                case ItemType.Shield:
                    shieldTime = 8f;
                    if (kart.IsPlayer) Sfx.Play("shield");
                    break;
                case ItemType.Oil:
                    OilSlick.Create(kart.transform.position - kart.transform.forward * 2.6f, this);
                    if (kart.IsPlayer) Sfx.Play("oil");
                    break;
                case ItemType.Emp:
                    var target = FindTargetAhead(70f);
                    if (target == null) { Say("No target ahead!", kart); return false; }
                    RingFx.Spawn(kart.transform.position, new Color(0.3f, 0.9f, 1f), 14f);
                    RingFx.Spawn(target.kart.transform.position, new Color(0.3f, 0.9f, 1f), 9f);
                    var ti = target.GetComponent<KartItems>();
                    if (ti != null) ti.Hit(HitKind.Stall, this);
                    if (kart.IsPlayer) Sfx.Play("emp");
                    break;
            }
            held = ItemType.None;
            itemsUsed++;
            return true;
        }

        public bool TryOverdrive()
        {
            if (!ChargeFull || Overdrive || kart.controlsLocked) return false;
            charge = 0f;
            overdriveTime = OverdriveSeconds;
            kart.overdrive = true;
            kart.Boost(OverdriveSeconds);
            if (kart.IsPlayer) { Sfx.Play("overdrive"); ChaseCamera.Shake(0.4f); Say("OVERDRIVE!", kart); }
            return true;
        }

        /// <summary>Called when something tries to hit this kart. Shields and Overdrive block it.</summary>
        public void Hit(HitKind kind, KartItems attacker)
        {
            if (Shielded)
            {
                if (!Overdrive) shieldTime = 0f; // shield pops after blocking one hit
                RingFx.Spawn(kart.transform.position, new Color(0.3f, 1f, 0.5f), 6f);
                Say(Overdrive ? "Unstoppable!" : "Shield blocked it!", kart);
                if (kart.IsPlayer) Sfx.Play("shield");
                return;
            }
            kart.Stall(kind == HitKind.Spin ? 1.4f : 2.5f, kind == HitKind.Spin);
            var coins = kart.GetComponent<KartCoins>(); if (coins != null) coins.Drop(3); // hits cost coins
            if (kart.IsPlayer) { ChaseCamera.Shake(0.5f); Sfx.Play("hit"); Say(kind == HitKind.Spin ? "Spun out on oil!" : "EMP hit!", kart); }
            if (attacker != null && attacker != this)
            {
                attacker.itemHits++;
                attacker.AddCharge(0.15f);
                attacker.Say("Hit " + racer.racerName + "!", attacker.kart);
            }
        }

        /// <summary>Nearest kart in front of us within 'range' metres (used by EMP and the AI).</summary>
        public KartRacer FindTargetAhead(float range)
        {
            var race = RaceManager.Current;
            if (race == null) return null;
            KartRacer best = null; float bestD = range;
            foreach (var r in race.racers)
            {
                if (r.kart == kart) continue;
                Vector3 d = r.kart.Position - kart.Position; d.y = 0;
                float dist = d.magnitude;
                if (dist > bestD || dist < 3f) continue;
                if (Vector3.Dot(d.normalized, kart.transform.forward) < 0.8f) continue;
                best = r; bestD = dist;
            }
            return best;
        }

        public KartRacer FindChaserBehind(float range)
        {
            var race = RaceManager.Current;
            if (race == null) return null;
            KartRacer best = null; float bestD = range;
            foreach (var r in race.racers)
            {
                if (r.kart == kart) continue;
                Vector3 d = r.kart.Position - kart.Position; d.y = 0;
                float dist = d.magnitude;
                if (dist > bestD) continue;
                if (Vector3.Dot(d.normalized, kart.transform.forward) > -0.5f) continue;
                best = r; bestD = dist;
            }
            return best;
        }
    }
}
