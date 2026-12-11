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
        public float maxSpeed = 30f;       // m/s
        public float acceleration = 24f;
        public float turnRate = 105f;      // degrees per second at full steer
        public float brakeForce = 40f;
        public float gripNormal = 7f;      // how hard sideways sliding is cancelled
        public float gripDrift = 1.6f;     // lower grip while drifting => slides
        public float speedMultiplier = 1f; // used by AI difficulty

        [HideInInspector] public KartInputState input;
        public Rigidbody body;
        public bool controlsLocked = true;

        public const float Radius = 0.6f;
        const float MiniTurboAfter = 0.9f;  // seconds of drifting needed for a mini-turbo

        public bool Grounded { get; private set; }
        public bool Drifting { get; private set; }
        public float DriftTime { get; private set; }
        public float BoostTimer { get; private set; }
        public int DriftBoosts { get; private set; }   // counts finished drift boosts (for scoring later)
        public int WallHits { get; private set; }
        public float Speed { get; private set; }       // forward speed, m/s

        public Vector3 Position => body.position;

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
            float cap = maxSpeed * speedMultiplier * (boosting ? 1.45f : 1f);
            var inp = controlsLocked ? default : input;

            if (Grounded)
            {
                if (inp.throttle > 0f && vF < cap)
                    body.AddForce(fwd * acceleration * inp.throttle * (boosting ? 2.2f : 1f), ForceMode.Acceleration);
                if (inp.brake > 0f)
                {
                    if (vF > 0.8f) body.AddForce(-fwd * brakeForce * inp.brake, ForceMode.Acceleration);
                    else if (vF > -8f) body.AddForce(-fwd * acceleration * 0.5f * inp.brake, ForceMode.Acceleration);
                }

                // Cancel sideways sliding (less when drifting, so the kart slides through corners).
                Vector3 lat = vel - fwd * vF - up * Vector3.Dot(vel, up);
                body.AddForce(-lat * (Drifting ? gripDrift : gripNormal), ForceMode.Acceleration);

                if (inp.throttle < 0.05f) body.AddForce(-fwd * vF * 0.4f, ForceMode.Acceleration); // coasting drag
                if (vF > cap) body.AddForce(-fwd * (vF - cap) * 3f, ForceMode.Acceleration);        // soft speed cap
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

            // Hold a drift, release it, get a mini-turbo.
            if (Drifting) DriftTime += dt;
            else
            {
                if (DriftTime >= MiniTurboAfter) { Boost(1.1f); DriftBoosts++; }
                DriftTime = 0f;
            }
            if (BoostTimer > 0f) BoostTimer -= dt;
        }

        void LateUpdate()
        {
            if (body == null) return;
            // body.transform is interpolated every frame; the kart sits on the ground below it.
            transform.position = body.transform.position - Vector3.up * Radius;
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
            DriftTime = 0f; BoostTimer = 0f;
        }

        /// <summary>Called by a small relay on the body so the kart can count wall hits.</summary>
        public void RegisterHit() { WallHits++; }
    }

    /// <summary>Lives on the hidden sphere and tells the kart when it bumped into something.</summary>
    public class KartBodyRelay : MonoBehaviour
    {
        public KartController kart;
        void OnCollisionEnter(Collision c)
        {
            if (kart != null && c.collider.GetComponent<KartBodyRelay>() == null && c.relativeVelocity.magnitude > 4f)
                kart.RegisterHit();
        }
    }
}
