using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Visual feedback on a kart: drift sparks that change colour as the mini-turbo charges (blue then orange),
    /// boost flames, and a bubble while shielded or in Overdrive.
    /// </summary>
    public class KartFx : MonoBehaviour
    {
        KartController kart; KartItems items;
        ParticleSystem sparkL, sparkR, flame;
        Renderer bubble; MaterialPropertyBlock mpb;

        public static void Attach(KartController kart, KartItems items)
        {
            var fx = kart.gameObject.AddComponent<KartFx>();
            fx.kart = kart; fx.items = items;
            fx.sparkL = MakeSystem(kart.transform, "SparksL", new Vector3(-0.85f, 0.2f, -1.0f), new Vector3(-0.5f, 0.6f, -1f), 0.35f, 3.5f, 0.16f);
            fx.sparkR = MakeSystem(kart.transform, "SparksR", new Vector3(0.85f, 0.2f, -1.0f), new Vector3(0.5f, 0.6f, -1f), 0.35f, 3.5f, 0.16f);
            fx.flame = MakeSystem(kart.transform, "Flame", new Vector3(0f, 0.45f, -1.35f), new Vector3(0f, 0.1f, -1f), 0.3f, 6f, 0.3f);

            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(b.GetComponent<Collider>());
            b.name = "Bubble";
            b.transform.SetParent(kart.transform, false);
            b.transform.localPosition = new Vector3(0, 0.75f, 0);
            b.transform.localScale = new Vector3(3.2f, 2.4f, 3.8f);
            fx.bubble = b.GetComponent<Renderer>();
            fx.bubble.sharedMaterial = GameAssets.shield;
            fx.bubble.enabled = false;
            fx.mpb = new MaterialPropertyBlock();
        }

        static ParticleSystem MakeSystem(Transform parent, string name, Vector3 pos, Vector3 dir, float life, float speed, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.LookRotation(dir);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = life; main.startSpeed = speed; main.startSize = size;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.6f;
            main.maxParticles = 80;
            var em = ps.emission; em.enabled = false; // we emit by script
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 0.06f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GameAssets.particle;
            return ps;
        }

        void Update()
        {
            if (kart == null) return;

            // Drift sparks: none, blue, then orange as the mini-turbo charges.
            if (kart.Drifting && kart.Grounded)
            {
                int tier = kart.DriftTier;
                Color c = tier == 2 ? new Color(1f, 0.55f, 0.1f) : tier == 1 ? new Color(0.3f, 0.7f, 1f) : new Color(0.9f, 0.9f, 0.9f);
                foreach (var ps in new[] { sparkL, sparkR })
                {
                    var main = ps.main; main.startColor = c;
                    ps.Emit(tier == 0 ? 1 : tier == 1 ? 3 : 5);
                }
            }

            // Boost / Overdrive flame out of the back.
            if (kart.BoostTimer > 0f)
            {
                var main = flame.main;
                main.startColor = items != null && items.Overdrive ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.5f, 0.1f);
                flame.Emit(4);
            }

            // Bubble: green for a shield, gold for Overdrive.
            bool show = items != null && items.Shielded;
            bubble.enabled = show;
            if (show)
            {
                Color c = items.Overdrive ? new Color(1f, 0.8f, 0.2f, 0.28f) : new Color(0.3f, 1f, 0.6f, 0.28f);
                mpb.SetColor("_BaseColor", c);
                bubble.SetPropertyBlock(mpb);
            }
        }
    }
}
