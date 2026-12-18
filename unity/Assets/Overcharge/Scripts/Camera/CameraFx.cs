using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Overcharge
{
    /// <summary>
    /// Sense-of-speed effects on the camera: streaking speed lines at high speed and during boosts, plus a touch of
    /// chromatic aberration and extra bloom while boosting or in Overdrive.
    /// </summary>
    public class CameraFx : MonoBehaviour
    {
        KartController kart; KartItems items;
        ParticleSystem lines;
        ChromaticAberration chroma; Bloom bloom; float baseBloom;

        public static void Attach(Camera cam, KartController kart, KartItems items)
        {
            var fx = cam.gameObject.AddComponent<CameraFx>();
            fx.kart = kart; fx.items = items;

            var go = new GameObject("SpeedLines");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0, 0, 22f);
            go.transform.localRotation = Quaternion.LookRotation(Vector3.back); // particles fly towards the camera
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = 0.45f; main.startSpeed = 55f; main.startSize = 0.07f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 200;
            main.startColor = new Color(0.8f, 0.95f, 1f, 0.7f);
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 7.5f; sh.radiusThickness = 0.25f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GameAssets.particle;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 6f; r.velocityScale = 0.06f;
            fx.lines = ps;

            var vol = FindFirstObjectByType<Volume>();
            if (vol != null)
            {
                var profile = vol.profile; // runtime copy, so the asset on disk is never changed
                profile.TryGet(out fx.chroma);
                if (profile.TryGet(out fx.bloom)) fx.baseBloom = fx.bloom.intensity.value;
            }
        }

        void LateUpdate()
        {
            if (kart == null) return;
            float speed01 = Mathf.Clamp01(kart.Speed / 32f);
            bool boosting = kart.BoostTimer > 0f;
            bool od = (items != null && items.Overdrive) || kart.SuperTimer > 0f;

            int count = od ? 8 : boosting ? 5 : speed01 > 0.8f ? 2 : 0;
            if (count > 0) lines.Emit(count);

            float targetChroma = od ? 0.6f : boosting ? 0.35f : 0f;
            if (chroma != null) { chroma.active = true; chroma.intensity.Override(Mathf.Lerp(chroma.intensity.value, targetChroma, 1f - Mathf.Exp(-8f * Time.deltaTime))); }
            if (bloom != null) bloom.intensity.Override(Mathf.Lerp(bloom.intensity.value, baseBloom * (od ? 1.6f : boosting ? 1.25f : 1f), 1f - Mathf.Exp(-6f * Time.deltaTime)));
        }
    }
}
