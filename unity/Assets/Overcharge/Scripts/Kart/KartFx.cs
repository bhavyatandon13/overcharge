using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Visual feedback on a kart: spinning/steering wheels, drift sparks that change colour as the mini-turbo charges
    /// (blue then orange), tyre smoke and skid marks while drifting, sparks when hitting a wall, boost flames, and a
    /// bubble while shielded or in Overdrive.
    /// </summary>
    public class KartFx : MonoBehaviour
    {
        KartController kart; KartItems items;
        ParticleSystem sparkL, sparkR, flame, smoke, impact;
        TrailRenderer skidL, skidR;
        Renderer bubble; MaterialPropertyBlock mpb;
        Transform[] wheels = new Transform[4];
        float wheelSpin, steerVisual;

        public static void Attach(KartController kart, KartItems items)
        {
            var fx = kart.gameObject.AddComponent<KartFx>();
            fx.kart = kart; fx.items = items;
            var t = kart.transform;
            fx.sparkL = MakeSystem(t, "SparksL", new Vector3(-0.85f, 0.15f, -0.95f), new Vector3(-0.5f, 0.6f, -1f), 0.35f, 4f, 0.18f, GameAssets.particle, 0.8f);
            fx.sparkR = MakeSystem(t, "SparksR", new Vector3(0.85f, 0.15f, -0.95f), new Vector3(0.5f, 0.6f, -1f), 0.35f, 4f, 0.18f, GameAssets.particle, 0.8f);
            fx.flame = MakeSystem(t, "Flame", new Vector3(0f, 0.5f, -1.5f), new Vector3(0f, 0.05f, -1f), 0.12f, 9f, 0.28f, GameAssets.particle, 0f);
            var fm = fx.flame.main; fm.simulationSpace = ParticleSystemSimulationSpace.Local; // a jet attached to the kart, not a trail of blobs
            var fs = fx.flame.sizeOverLifetime; fs.enabled = true; fs.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 0.2f));
            fx.smoke = MakeSystem(t, "Smoke", new Vector3(0f, 0.25f, -1.0f), new Vector3(0f, 0.8f, -1f), 1.1f, 1.6f, 1.4f, GameAssets.smoke, -0.05f);
            var sm = fx.smoke.main; sm.startSize = new ParticleSystem.MinMaxCurve(1.0f, 2.0f);
            var sz = fx.smoke.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.2f));
            var col = fx.smoke.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0.45f, 0), new GradientAlphaKey(0f, 1) });
            col.color = g;
            fx.impact = MakeSystem(t, "Impact", new Vector3(0f, 0.4f, 0.8f), Vector3.up, 0.45f, 9f, 0.14f, GameAssets.particle, 1.4f);
            var ish = fx.impact.shape; ish.angle = 70f;

            fx.skidL = MakeSkid(t, new Vector3(-0.87f, 0.04f, -0.88f));
            fx.skidR = MakeSkid(t, new Vector3(0.87f, 0.04f, -0.88f));

            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(b.GetComponent<Collider>());
            b.name = "Bubble";
            b.transform.SetParent(t, false);
            b.transform.localPosition = new Vector3(0, 0.75f, 0);
            b.transform.localScale = new Vector3(3.2f, 2.4f, 3.8f);
            fx.bubble = b.GetComponent<Renderer>();
            fx.bubble.sharedMaterial = GameAssets.shield;
            fx.bubble.enabled = false;
            fx.mpb = new MaterialPropertyBlock();

            kart.OnImpact += v => { if (fx.impact != null) { var m = fx.impact.main; m.startColor = new Color(1f, 0.65f, 0.25f); fx.impact.Emit(Mathf.Clamp((int)v * 2, 8, 40)); } };
        }

        static ParticleSystem MakeSystem(Transform parent, string name, Vector3 pos, Vector3 dir, float life, float speed, float size, Material mat, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.LookRotation(dir);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = life; main.startSpeed = speed; main.startSize = size;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = 120;
            var em = ps.emission; em.enabled = false; // we emit by script
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 0.06f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            return ps;
        }

        static TrailRenderer MakeSkid(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Skid");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up); // ribbon lies flat on the road
            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = GameAssets.skid;
            tr.time = 2.5f; tr.minVertexDistance = 0.4f; tr.widthMultiplier = 0.32f;
            tr.alignment = LineAlignment.TransformZ;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.emitting = false;
            return tr;
        }

        void Update()
        {
            if (kart == null) return;
            float dt = Time.deltaTime;

            // Wheels: spin with speed, front ones turn with the steering.
            if (wheels[0] == null && kart.modelRoot != null)
                for (int i = 0; i < 4; i++) { var w = kart.modelRoot.Find("Wheel" + i); if (w != null) wheels[i] = w; }
            wheelSpin += kart.Speed / 0.4f * Mathf.Rad2Deg * dt;
            steerVisual = Mathf.Lerp(steerVisual, kart.input.steer * 24f, 1f - Mathf.Exp(-12f * dt));
            for (int i = 0; i < 4; i++)
                if (wheels[i] != null) wheels[i].localRotation = Quaternion.Euler(0, i < 2 ? steerVisual : 0f, 0) * Quaternion.Euler(wheelSpin, 0, 0);

            bool drifting = kart.Drifting && kart.Grounded;
            // Drift sparks: none, blue, then orange as the mini-turbo charges.
            if (drifting)
            {
                int tier = kart.DriftTier;
                Color c = tier == 2 ? new Color(1f, 0.55f, 0.1f) : tier == 1 ? new Color(0.3f, 0.7f, 1f) : new Color(0.9f, 0.9f, 0.9f);
                foreach (var ps in new[] { sparkL, sparkR })
                {
                    var main = ps.main; main.startColor = c;
                    ps.Emit(tier == 0 ? 1 : tier == 1 ? 3 : 5);
                }
                if (Time.frameCount % 2 == 0) { var sm = smoke.main; sm.startColor = new Color(0.75f, 0.72f, 0.85f); smoke.Emit(1); }
            }
            skidL.emitting = drifting; skidR.emitting = drifting;

            // Boost / Overdrive flame out of the back.
            if (kart.BoostTimer > 0f)
            {
                var main = flame.main;
                main.startColor = items != null && items.Overdrive ? new Color(1f, 0.85f, 0.25f) : kart.SuperTimer > 0f ? new Color(0.3f, 0.85f, 1f) : new Color(1f, 0.45f, 0.12f);
                flame.Emit(5);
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
