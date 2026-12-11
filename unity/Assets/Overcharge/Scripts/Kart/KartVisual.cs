using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Placeholder kart model made of cubes (the real Blender karts replace this in the art pass).
    /// A CarDef changes the proportions so Spark, Brick and Viper look different: Brick is wide and tall,
    /// Viper is low, narrow and long with a big rear wing.
    /// </summary>
    public static class KartVisual
    {
        public static Transform[] Build(Transform parent, Material baseMat, Color paint, CarDef style = null)
        {
            float w = style != null ? style.width : 1f, l = style != null ? style.length : 1f;
            float h = style != null ? style.height : 1f, wing = style != null ? style.wing : 1f;

            var paintMat = new Material(baseMat); paintMat.SetColor("_BaseColor", paint);
            var dark = new Material(baseMat); dark.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f));
            var glow = new Material(baseMat);
            glow.SetColor("_BaseColor", paint);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", paint * 2.2f);

            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.45f * h, 0), new Vector3(1.5f * w, 0.35f * h, 2.5f * l), paintMat);          // chassis
            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.78f * h, -0.25f * l), new Vector3(0.8f * w, 0.4f * h, 0.9f), dark);           // seat/driver
            Part(parent, PrimitiveType.Sphere, new Vector3(0, 1.1f * h, -0.25f * l), new Vector3(0.5f, 0.5f, 0.5f), paintMat);              // helmet
            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.62f * h, 1.05f * l), new Vector3(0.9f * w, 0.18f, 0.7f * l), paintMat);       // nose
            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.95f * h * wing, -1.15f * l), new Vector3(1.4f * w * wing, 0.1f, 0.35f), dark); // rear wing
            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.3f * h, -1.27f * l), new Vector3(1.0f * w, 0.1f, 0.06f), glow);               // tail light

            var wheels = new Transform[4];
            float wx = 0.85f * w, wz = 0.85f * l;
            Vector3[] wp = { new Vector3(-wx, 0.38f, wz), new Vector3(wx, 0.38f, wz), new Vector3(-wx, 0.38f, -wz), new Vector3(wx, 0.38f, -wz) };
            float wr = style != null && style.height > 1.1f ? 0.86f : 0.76f; // Brick rides on bigger wheels
            for (int i = 0; i < 4; i++)
            {
                // Blocky placeholder wheels: the Cylinder primitive needs a CapsuleCollider that WebGL strips.
                wheels[i] = Part(parent, PrimitiveType.Cube, wp[i], new Vector3(0.22f * w, wr, wr), dark);
            }
            return wheels;
        }

        static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>()); // visuals only: the physics sphere does the colliding
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }
    }
}
