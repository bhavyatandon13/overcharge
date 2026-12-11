using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// The kart model, built in code from shaped parts: low chassis with side pods, nose cone, round tyres with
    /// chrome rims, driver with a glowing visor, twin exhausts, rear wing on struts, metallic paint, neon
    /// underglow and a soft contact shadow. A CarDef changes the proportions so Spark, Brick and Viper differ.
    /// (Replaced by Blender models in the art pass if time allows; nothing else depends on how it is built.)
    /// </summary>
    public static class KartVisual
    {
        static Material tyreMat, rimMat, carbonMat, suitMat;

        public static Transform[] Build(Transform parent, Material baseMat, Color paint, CarDef style = null)
        {
            float w = style != null ? style.width : 1f, l = style != null ? style.length : 1f;
            float h = style != null ? style.height : 1f, wing = style != null ? style.wing : 1f;

            // Shared materials (made once), paint per kart.
            if (tyreMat == null)
            {
                tyreMat = new Material(baseMat); tyreMat.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.035f)); tyreMat.SetFloat("_Smoothness", 0.25f); tyreMat.SetFloat("_Metallic", 0f);
                rimMat = new Material(baseMat); rimMat.SetColor("_BaseColor", new Color(0.75f, 0.77f, 0.8f)); rimMat.SetFloat("_Smoothness", 0.9f); rimMat.SetFloat("_Metallic", 1f);
                carbonMat = new Material(baseMat); carbonMat.SetColor("_BaseColor", new Color(0.04f, 0.045f, 0.05f)); carbonMat.SetFloat("_Smoothness", 0.7f); carbonMat.SetFloat("_Metallic", 0.3f);
                suitMat = new Material(baseMat); suitMat.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.14f)); suitMat.SetFloat("_Smoothness", 0.35f);
            }
            var paintMat = new Material(baseMat);
            paintMat.SetColor("_BaseColor", paint); paintMat.SetFloat("_Smoothness", 0.88f); paintMat.SetFloat("_Metallic", 0.45f);
            var glow = new Material(baseMat);
            glow.SetColor("_BaseColor", paint); glow.EnableKeyword("_EMISSION"); glow.SetColor("_EmissionColor", paint * 3.2f);
            var visor = new Material(baseMat);
            visor.SetColor("_BaseColor", Color.black); visor.EnableKeyword("_EMISSION"); visor.SetColor("_EmissionColor", new Color(0.4f, 0.9f, 1.4f));
            var tail = new Material(baseMat);
            tail.SetColor("_BaseColor", Color.red); tail.EnableKeyword("_EMISSION"); tail.SetColor("_EmissionColor", new Color(3.5f, 0.15f, 0.1f));
            var exhaustGlow = new Material(baseMat);
            exhaustGlow.SetColor("_BaseColor", Color.black); exhaustGlow.EnableKeyword("_EMISSION"); exhaustGlow.SetColor("_EmissionColor", new Color(2.4f, 0.9f, 0.2f));

            // --- Chassis ---
            Box(parent, new Vector3(0, 0.32f, 0), new Vector3(1.25f * w, 0.16f, 2.5f * l), carbonMat);                     // floor pan
            Box(parent, new Vector3(0, 0.5f * h, -0.1f * l), new Vector3(0.9f * w, 0.3f * h, 1.9f * l), paintMat);          // tub
            Box(parent, new Vector3(-0.62f * w, 0.46f * h, -0.05f * l), new Vector3(0.36f * w, 0.26f * h, 1.25f * l), paintMat, 0, 0, -6); // side pods
            Box(parent, new Vector3(0.62f * w, 0.46f * h, -0.05f * l), new Vector3(0.36f * w, 0.26f * h, 1.25f * l), paintMat, 0, 0, 6);
            Box(parent, new Vector3(-0.62f * w, 0.62f * h, -0.05f * l), new Vector3(0.38f * w, 0.04f, 1.1f * l), glow);      // neon trim on pods
            Box(parent, new Vector3(0.62f * w, 0.62f * h, -0.05f * l), new Vector3(0.38f * w, 0.04f, 1.1f * l), glow);
            Ball(parent, new Vector3(0, 0.5f * h, 1.05f * l), new Vector3(0.8f * w, 0.36f * h, 1.0f * l), paintMat);        // nose cone
            Box(parent, new Vector3(0, 0.3f, 1.42f * l), new Vector3(1.5f * w, 0.08f, 0.3f), carbonMat);                    // front wing
            Box(parent, new Vector3(-0.72f * w, 0.34f, 1.42f * l), new Vector3(0.06f, 0.18f, 0.34f), paintMat);             // endplates
            Box(parent, new Vector3(0.72f * w, 0.34f, 1.42f * l), new Vector3(0.06f, 0.18f, 0.34f), paintMat);

            // --- Driver ---
            Box(parent, new Vector3(0, 0.78f * h, -0.35f * l), new Vector3(0.62f, 0.5f, 0.5f), suitMat);                   // torso
            Ball(parent, new Vector3(0, 1.17f * h, -0.32f * l), new Vector3(0.5f, 0.5f, 0.55f), paintMat);                 // helmet
            Box(parent, new Vector3(0, 1.18f * h, -0.06f * l), new Vector3(0.38f, 0.13f, 0.06f), visor);                    // visor
            Box(parent, new Vector3(0, 0.82f * h, 0.15f * l), new Vector3(0.36f, 0.32f, 0.05f), carbonMat, -30, 0, 0);     // steering wheel
            Box(parent, new Vector3(0, 0.96f * h, -0.62f * l), new Vector3(0.7f, 0.08f, 0.08f), rimMat);                   // roll hoop top
            Box(parent, new Vector3(-0.33f, 0.78f * h, -0.62f * l), new Vector3(0.07f, 0.38f, 0.07f), rimMat);
            Box(parent, new Vector3(0.33f, 0.78f * h, -0.62f * l), new Vector3(0.07f, 0.38f, 0.07f), rimMat);

            // --- Rear: engine, exhausts, wing ---
            Box(parent, new Vector3(0, 0.55f * h, -1.0f * l), new Vector3(0.8f * w, 0.32f * h, 0.5f), carbonMat);          // engine cover
            Pipe(parent, new Vector3(-0.22f, 0.5f * h, -1.32f * l), 0.16f, 0.34f, rimMat);
            Pipe(parent, new Vector3(0.22f, 0.5f * h, -1.32f * l), 0.16f, 0.34f, rimMat);
            Box(parent, new Vector3(-0.22f, 0.5f * h, -1.5f * l), new Vector3(0.11f, 0.11f, 0.02f), exhaustGlow);
            Box(parent, new Vector3(0.22f, 0.5f * h, -1.5f * l), new Vector3(0.11f, 0.11f, 0.02f), exhaustGlow);
            float wingY = 1.0f * h + (wing - 1f) * 0.25f;
            Box(parent, new Vector3(-0.35f * w, (0.6f * h + wingY) * 0.5f, -1.22f * l), new Vector3(0.05f, wingY - 0.6f * h, 0.12f), carbonMat); // struts
            Box(parent, new Vector3(0.35f * w, (0.6f * h + wingY) * 0.5f, -1.22f * l), new Vector3(0.05f, wingY - 0.6f * h, 0.12f), carbonMat);
            Box(parent, new Vector3(0, wingY, -1.25f * l), new Vector3(1.35f * w * wing, 0.07f, 0.42f), paintMat, -8, 0, 0); // wing
            Box(parent, new Vector3(0, 0.33f, -1.33f * l), new Vector3(1.0f * w, 0.07f, 0.05f), tail);                     // tail light bar

            // --- Wheels: round tyres with chrome rims ---
            var wheels = new Transform[4];
            float wx = 0.83f * w, wz = 0.88f * l;
            float rearR = style != null && style.height > 1.1f ? 0.9f : 0.78f, frontR = rearR * 0.86f;
            Vector3[] wp = { new Vector3(-wx, frontR * 0.5f, wz), new Vector3(wx, frontR * 0.5f, wz), new Vector3(-wx - 0.04f, rearR * 0.5f, -wz), new Vector3(wx + 0.04f, rearR * 0.5f, -wz) };
            for (int i = 0; i < 4; i++)
            {
                float r = i < 2 ? frontR : rearR;
                var wheel = new GameObject("Wheel" + i).transform;
                wheel.SetParent(parent, false); wheel.localPosition = wp[i];
                Cyl(wheel, Vector3.zero, new Vector3(i < 2 ? 0.3f : 0.4f, r, r), tyreMat);
                Cyl(wheel, new Vector3(i % 2 == 0 ? -0.02f : 0.02f, 0, 0), new Vector3((i < 2 ? 0.3f : 0.4f) + 0.02f, r * 0.55f, r * 0.55f), rimMat);
                wheels[i] = wheel;
            }

            // --- Ground decals: soft contact shadow + neon underglow in the team colour ---
            if (GameAssets.shadowMat != null) MeshGen.Decal("Shadow", parent, new Vector3(0, 0.05f, 0), 3.4f * l, GameAssets.shadowMat, new Color(0, 0, 0, 0.75f));
            if (GameAssets.lightPool != null) MeshGen.Decal("Underglow", parent, new Vector3(0, 0.07f, 0), 4.2f * l, GameAssets.lightPool, new Color(paint.r, paint.g, paint.b, 0.9f));
            return wheels;
        }

        static Transform Box(Transform parent, Vector3 pos, Vector3 scale, Material mat, float rx = 0, float ry = 0, float rz = 0)
            => Part(parent, PrimitiveType.Cube, pos, scale, mat, Quaternion.Euler(rx, ry, rz));

        static Transform Ball(Transform parent, Vector3 pos, Vector3 scale, Material mat)
            => Part(parent, PrimitiveType.Sphere, pos, scale, mat, Quaternion.identity);

        static void Pipe(Transform parent, Vector3 pos, float diameter, float length, Material mat)
        {
            var t = Cyl(parent, pos, new Vector3(length, diameter, diameter), mat);
            t.localRotation = Quaternion.Euler(0, 90, 0); // cylinder runs along X; turn it to point backwards
        }

        static Transform Cyl(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = new GameObject("Cyl");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.CylinderX();
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>()); // visuals only: the physics sphere does the colliding
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }
    }
}
