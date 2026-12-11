using System.Collections.Generic;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Small procedural meshes: flat quads (glows, shadows), cylinders (wheels, pipes) and boxes whose UVs are in
    /// metres so window textures tile at the right size on buildings of any height.
    /// </summary>
    public static class MeshGen
    {
        static Mesh quadUp, cylinder;

        /// <summary>1x1 quad lying flat, facing up (decals on the road: light pools, shadows, underglow).</summary>
        public static Mesh QuadUp()
        {
            if (quadUp != null) return quadUp;
            quadUp = new Mesh { name = "QuadUp" };
            quadUp.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) };
            quadUp.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            quadUp.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            quadUp.RecalculateNormals();
            return quadUp;
        }

        /// <summary>Unit cylinder along the local X axis (diameter 1, length 1), with caps. Good for wheels.</summary>
        public static Mesh CylinderX()
        {
            if (cylinder != null) return cylinder;
            const int seg = 20;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
                v.Add(new Vector3(-0.5f, 0, 0) + d * 0.5f); n.Add(d); uv.Add(new Vector2(i / (float)seg, 0));
                v.Add(new Vector3(0.5f, 0, 0) + d * 0.5f); n.Add(d); uv.Add(new Vector2(i / (float)seg, 1));
            }
            for (int i = 0; i < seg; i++) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            foreach (float side in new[] { -0.5f, 0.5f })
            {
                int c = v.Count; v.Add(new Vector3(side, 0, 0)); n.Add(new Vector3(side * 2, 0, 0)); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    v.Add(new Vector3(side, Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f)); n.Add(new Vector3(side * 2, 0, 0));
                    uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < seg; i++)
                {
                    if (side < 0) t.AddRange(new[] { c, c + 1 + i, c + 2 + i });
                    else t.AddRange(new[] { c, c + 2 + i, c + 1 + i });
                }
            }
            cylinder = new Mesh { name = "CylinderX" };
            cylinder.SetVertices(v); cylinder.SetNormals(n); cylinder.SetUVs(0, uv); cylinder.SetTriangles(t, 0);
            cylinder.RecalculateBounds();
            return cylinder;
        }

        /// <summary>Add a box (rotated around Y) to a mesh being built. UVs are in units of 'uvMeters' so textures keep scale.</summary>
        public static void AddBox(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 center, Vector3 size, float yawDeg, float uvMeters, bool roof = true)
        {
            var rot = Quaternion.Euler(0, yawDeg, 0);
            Vector3 h = size * 0.5f;
            // 4 sides
            Vector3[] dirs = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            foreach (var d in dirs)
            {
                Vector3 side = Vector3.Cross(Vector3.up, d); // points to the right when looking at the face from outside
                float halfW = Mathf.Abs(Vector3.Dot(side, h)), depth = Mathf.Abs(Vector3.Dot(d, h));
                Vector3 c = d * depth;
                Vector3 a0 = c - side * halfW + Vector3.down * h.y, a1 = c + side * halfW + Vector3.down * h.y;
                Vector3 b0 = a0 + Vector3.up * size.y, b1 = a1 + Vector3.up * size.y;
                int k = v.Count;
                v.Add(center + rot * a0); v.Add(center + rot * a1); v.Add(center + rot * b0); v.Add(center + rot * b1);
                var nn = rot * d; n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn);
                float wu = halfW * 2f / uvMeters, hv = size.y / uvMeters;
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(wu, 0)); uv.Add(new Vector2(0, hv)); uv.Add(new Vector2(wu, hv));
                t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
                // winding check: we want the face to point along 'd'; flip if not
                Vector3 normal = Vector3.Cross(v[k + 1] - v[k], v[k + 2] - v[k]); // Unity front face = cross(v1-v0, v2-v0)
                if (Vector3.Dot(normal, nn) < 0f)
                {
                    int last = t.Count - 6;
                    (t[last + 1], t[last + 2]) = (t[last + 2], t[last + 1]);
                    (t[last + 4], t[last + 5]) = (t[last + 5], t[last + 4]);
                }
            }
            if (!roof) return;
            int r = v.Count;
            Vector3[] top = { new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, h.z), new Vector3(h.x, h.y, h.z) };
            foreach (var p in top) { v.Add(center + rot * p); n.Add(Vector3.up); uv.Add(Vector2.zero); } // roof samples a dark corner
            t.AddRange(new[] { r, r + 2, r + 1, r + 1, r + 2, r + 3 });
        }

        public static Mesh Build(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A flat decal on the ground (light pool, shadow, underglow).</summary>
        public static GameObject Decal(string name, Transform parent, Vector3 pos, float size, Material mat, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size, 1f, size);
            go.AddComponent<MeshFilter>().sharedMesh = QuadUp();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", tint); r.SetPropertyBlock(mpb);
            return go;
        }
    }
}
