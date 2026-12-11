using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Placeholder kart model made of primitives (cubes and cylinders). The real Blender karts replace this in
    /// the art pass; anything that moves the kart works the same either way.
    /// </summary>
    public static class KartVisual
    {
        public static Transform[] Build(Transform parent, Material baseMat, Color paint)
        {
            var paintMat = new Material(baseMat); paintMat.SetColor("_BaseColor", paint);
            var dark = new Material(baseMat); dark.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f));
            var glow = new Material(baseMat);
            glow.SetColor("_BaseColor", paint);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", paint * 2.2f);

            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(1.5f, 0.35f, 2.5f), paintMat);        // chassis
            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.78f, -0.25f), new Vector3(0.8f, 0.4f, 0.9f), dark);        // driver
            Part(parent, PrimitiveType.Sphere, new Vector3(0, 1.1f, -0.25f), new Vector3(0.5f, 0.5f, 0.5f), paintMat);   // helmet
            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.62f, 1.05f), new Vector3(0.9f, 0.18f, 0.7f), paintMat);    // nose
            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.95f, -1.15f), new Vector3(1.4f, 0.1f, 0.35f), dark);       // rear wing
            Part(parent, PrimitiveType.Cube, new Vector3(0, 0.3f, -1.27f), new Vector3(1.0f, 0.1f, 0.06f), glow);        // tail light

            var wheels = new Transform[4];
            Vector3[] wp = { new Vector3(-0.85f, 0.38f, 0.85f), new Vector3(0.85f, 0.38f, 0.85f), new Vector3(-0.85f, 0.38f, -0.85f), new Vector3(0.85f, 0.38f, -0.85f) };
            for (int i = 0; i < 4; i++)
            {
                // Blocky placeholder wheels: the Cylinder primitive needs a CapsuleCollider that WebGL strips.
                wheels[i] = Part(parent, PrimitiveType.Cube, wp[i], new Vector3(0.22f, 0.76f, 0.76f), dark);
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
