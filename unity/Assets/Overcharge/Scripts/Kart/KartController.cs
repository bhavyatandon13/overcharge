using System;
using UnityEngine;

namespace Overcharge
{
    /// <summary>What a driver (human or AI) asks the kart to do this frame.</summary>
    public struct KartInputState
    {
        public float throttle;  // 0..1
        public float brake;     // 0..1
        public float steer;     // -1 (left) .. 1 (right)
        public bool drift;
    }

    /// <summary>
    /// Arcade kart physics. A hidden sphere Rigidbody does the rolling/colliding; this object (the visible
    /// kart) follows it. We push the sphere with forces and turn the kart by rotating the heading, which is
    /// far more forgiving and phone-friendly than a full wheel-by-wheel simulation.
    /// </summary>
    public class KartController : MonoBehaviour
    {
        [Header("Stats (Spark = balanced)")]
        public float maxSpeed = 32f;       // m/s (about 115 km/h)
        public float acceleration = 11f;
        public float turnRate = 105f;      // degrees per second at full steer
        public float brakeForce = 40f;
        public float gripNormal = 7f;      // how hard sideways sliding is cancelled
        public float gripDrift = 1.6f;     // lower grip while drifting => slides
        public float speedMultiplier = 1f; // AI difficulty / rubber-banding

        [HideInInspector] public KartInputState input;
        public Rigidbody body;
        public Transform modelRoot;        // visual model, spun during a spin-out
        public bool controlsLocked = true;
        public bool IsPlayer;
        public bool overdrive;             // set by KartItems during Overdrive
        public float coinBonus = 1f;       // top-speed bonus from carried coins (KartCoins)

        public const float Radius = 0.6f;
        public const float Tier1Time = 0.8f, Tier2Time = 1.7f; // drift seconds for mini-turbo tiers

        public bool Grounded { get; private set; }
        public bool Drifting { get; private set; }
        public float DriftTime { get; private set; }
        public int DriftTier => DriftTime >= Tier2Time ? 2 : DriftTime >= Tier1Time ? 1 : 0;
        public float BoostTimer { get; private set; }
        public float StallTimer { get; private set; }
        public int DriftBoosts { get; private set; }
        public int WallHits { get; private set; }
        public float Speed { get; private set; }       // forward speed, m/s
        public Vector3 Position => body.position;

        public event Action<int> OnDriftBoost;   // tier 1 or 2
        public event Action<float> OnImpact;     // wall hit speed

        bool spinning; float spinAngle;

        /// <summary>Create the hidden physics sphere for a kart.</summary>
        public static Rigidbody CreateBody(string name, Vector3 where, PhysicsMaterial mat)
        {
            var go = new GameObject(name + "_Body");
            go.layer = 2; // Ignore Raycast: so ground-check rays and AI rays never hit karts
            go.transform.position = where;
            var sc = go.AddComponent<SphereCollider>();
            sc.radius = Radius;
            sc.sharedMaterial = mat;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 5f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            return rb;
        }

        public void Boost(float seconds) { BoostTimer = Mathf.Max(BoostTimer, seconds); }

        /// <summary>Super Boost (every 10 coins): top speed like Overdrive, without the invincibility.</summary>
        public void SuperBoost(float seconds) { SuperTimer = Mathf.Max(SuperTimer, seconds); Boost(seconds); }
        public float SuperTimer { get; private set; }

        /// <summary>Knock the kart out of control (oil = spin, EMP = stall).</summary>
        public void Stall(float seconds, bool spin)
        {
            StallTimer = Mathf.Max(StallTimer, seconds);
            spinning = spin;
            DriftTime = 0f;
        }

        void FixedUpdate()
        {
            if (body == null) return;
            float dt = Time.fixedDeltaTime;

            Grounded = Physics.Raycast(body.position, Vector3.down, out RaycastHit hit, Radius + 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3 up = Grounded ? hit.normal : Vector3.up;
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, up).normalized;
            Vector3 vel = body.linearVelocity;
            float vF = Vector3.Dot(vel, fwd);
            Speed = vF;

            bool boosting = BoostTimer > 0f;
            bool super = overdrive || SuperTimer > 0f;
            if (SuperTimer > 0f) SuperTimer -= dt;
            float cap = maxSpeed * speedMultiplier * coinBonus * (super ? 1.6f : boosting ? 1.45f : 1f);
            var inp = (controlsLocked || StallTimer > 0f) ? default : input;
            if (StallTimer > 0f) StallTimer -= dt;
            else spinning = false;

            if (Grounded)
            {
                float accel = acceleration * (super ? 3f : boosting ? 2.4f : 1f);
                if (inp.throttle > 0f && vF < cap)
                    body.AddForce(fwd * accel * inp.throttle, ForceMode.Acceleration);
                if (inp.brake > 0f)
                {
                    if (vF > 0.8f) body.AddForce(-fwd * brakeForce * inp.brake, ForceMode.Acceleration);
                    else if (vF > -8f) body.AddForce(-fwd * acceleration * 0.5f * inp.brake, ForceMode.Acceleration);
                }

                // Cancel sideways sliding (less when drifting, so the kart slides through corners).
                Vector3 lat = vel - fwd * vF - up * Vector3.Dot(vel, up);
                body.AddForce(-lat * (Drifting ? gripDrift : gripNormal), ForceMode.Acceleration);

                if (inp.throttle < 0.05f) body.AddForce(-fwd * vF * (StallTimer > 0f ? 1.6f : 0.4f), ForceMode.Acceleration); // coasting drag
                if (vF > cap) body.AddForce(-fwd * (vF - cap) * 3f, ForceMode.Acceleration);                                  // soft speed cap
            }
            else
            {
                body.AddForce(Vector3.down * 25f, ForceMode.Acceleration);
            }

            // Steering: scales with speed so you can't spin on the spot; reverses when going backwards.
            Drifting = inp.drift && Mathf.Abs(inp.steer) > 0.25f && vF > 10f && Grounded;
            float speedFactor = Mathf.Clamp01(Mathf.Abs(vF) / 7f);
            float dir = vF >= -0.2f ? 1f : -1f;
            float turn = inp.steer * turnRate * speedFactor * dir * (Drifting ? 1.45f : 1f);
            transform.Rotate(0f, turn * dt, 0f, Space.World);

            // Hold a drift, release it, get a mini-turbo (longer drift = stronger).
            if (Drifting) DriftTime += dt;
            else
            {
                int tier = DriftTier;
                if (tier > 0)
                {
                    Boost(tier == 2 ? 1.7f : 0.9f);
                    DriftBoosts++;
                    OnDriftBoost?.Invoke(tier);
                }
                DriftTime = 0f;
            }
            if (BoostTimer > 0f) BoostTimer -= dt;
        }

        void LateUpdate()
        {
            if (body == null) return;
            // body.transform is interpolated every frame; the kart sits on the ground below it.
            transform.position = body.transform.position - Vector3.up * Radius;

            // Spin-out visual: the model whirls while the kart is out of control.
            if (modelRoot != null)
            {
                if (spinning && StallTimer > 0f) spinAngle += 760f * Time.deltaTime;
                else spinAngle = Mathf.MoveTowardsAngle(spinAngle, 0f, 900f * Time.deltaTime);
                modelRoot.localRotation = Quaternion.Euler(0f, spinAngle, 0f);
            }
        }

        /// <summary>Teleport the kart (respawn / grid placement) and stop it.</summary>
        public void Place(Vector3 groundPos, Quaternion rot)
        {
            transform.rotation = rot;
            transform.position = groundPos;
            body.position = groundPos + Vector3.up * Radius;
            body.transform.position = body.position;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            DriftTime = 0f; BoostTimer = 0f; StallTimer = 0f; spinning = false;
        }

        /// <summary>Called by a small relay on the body so the kart can count wall hits.</summary>
        public void RegisterHit(float impactSpeed) { WallHits++; OnImpact?.Invoke(impactSpeed); }
    }

    /// <summary>
    /// Lives on the hidden sphere. Tells the kart when it bumped something and makes walls cost speed:
    /// a hit scrubs speed and grinding along a wall keeps slowing you, so wall-hugging is never a shortcut.
    /// </summary>
    public class KartBodyRelay : MonoBehaviour
    {
        public KartController kart;
        Rigidbody rb;
        void Awake() { rb = GetComponent<Rigidbody>(); }

        // True only for walls and other near-vertical surfaces. The ground (and ramps) must never count as a hit.
        static bool IsWall(Collision c)
        {
            for (int i = 0; i < c.contactCount; i++)
                if (Mathf.Abs(c.GetContact(i).normal.y) < 0.5f) return true;
            return false;
        }

        void OnCollisionEnter(Collision c)
        {
            if (kart == null || c.collider.GetComponent<KartBodyRelay>() != null || !IsWall(c)) return;
            float v = c.relativeVelocity.magnitude;
            if (v > 4f)
            {
                rb.linearVelocity *= 0.72f;
                kart.RegisterHit(v);
            }
        }

        void OnCollisionStay(Collision c)
        {
            if (kart == null || c.collider.GetComponent<KartBodyRelay>() != null || !IsWall(c)) return;
            rb.linearVelocity *= 0.985f; // scraping along a wall
        }
    }
}
