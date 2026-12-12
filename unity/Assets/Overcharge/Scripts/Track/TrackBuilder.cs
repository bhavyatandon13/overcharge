using System.Collections.Generic;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Builds the visible and solid parts of a track from its TrackPath: textured wet road, walls with neon strips,
    /// kerbs on corners, streetlights with light pools, a dense city of lit-window towers with neon signs, and a ground
    /// plane. Repeated pieces are merged into a few big meshes so the whole city costs only a handful of draw calls.
    /// </summary>
    public static class TrackBuilder
    {
        public class Materials
        {
            public Material road, wall, neonLeft, neonRight, ground, building, buildingNeon, centreLine;
            public Material kerb, pole, lamp, lightPool, signGreen;
        }

        public static GameObject Build(TrackPath path, Materials m, PhysicsMaterial slippery)
        {
            var root = new GameObject("Track");
            int n = path.Count;
            float hw = path.halfWidth;

            // --- Road surface (just above the ground plane to avoid z-fighting). UV: u across, v = metres / 8 ---
            var roadA = new Vector3[n]; var roadB = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                roadA[i] = path.pos[i] - path.right[i] * hw + Vector3.up * 0.03f;
                roadB[i] = path.pos[i] + path.right[i] * hw + Vector3.up * 0.03f;
            }
            var roadMesh = Strip(roadA, roadB, flip: true, uvScale: 1f / 8f, path);
            roadMesh.RecalculateTangents(); // needed for the normal map
            AddMesh(root, "Road", roadMesh, m.road, false, null);

            // --- Dashed centre line ---
            var dashes = new List<Vector3>(); var dashIdx = new List<int>();
            for (int i = 0; i < n; i += 4)
            {
                int j = path.Wrap(i + 2);
                Vector3 a0 = path.pos[i] - path.right[i] * 0.2f + Vector3.up * 0.05f;
                Vector3 b0 = path.pos[i] + path.right[i] * 0.2f + Vector3.up * 0.05f;
                Vector3 a1 = path.pos[j] - path.right[j] * 0.2f + Vector3.up * 0.05f;
                Vector3 b1 = path.pos[j] + path.right[j] * 0.2f + Vector3.up * 0.05f;
                int v = dashes.Count;
                dashes.Add(a0); dashes.Add(b0); dashes.Add(a1); dashes.Add(b1);
                dashIdx.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
            }
            var dashMesh = new Mesh { name = "Dashes" };
            dashMesh.SetVertices(dashes); dashMesh.SetTriangles(dashIdx, 0); dashMesh.RecalculateNormals();
            AddMesh(root, "CentreLine", dashMesh, m.centreLine, false, null);

            // Solid white edge lines, 0.6 m in from each road edge.
            foreach (int side in new[] { -1, 1 })
            {
                var ea = new Vector3[n]; var eb = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    ea[i] = path.pos[i] + path.right[i] * side * (hw - 0.85f) + Vector3.up * 0.05f;
                    eb[i] = path.pos[i] + path.right[i] * side * (hw - 0.6f) + Vector3.up * 0.05f;
                }
                // Strip(left rail, right rail, flip:true) faces up, so pass the rail further to the left first.
                AddMesh(root, "EdgeLine", Strip(side < 0 ? eb : ea, side < 0 ? ea : eb, true, 0f, path), m.centreLine, false, null);
            }

            // --- Chequered-style start/finish line (glowing) ---
            {
                Vector3 a = path.pos[0] - path.right[0] * hw + Vector3.up * 0.06f;
                Vector3 b = path.pos[0] + path.right[0] * hw + Vector3.up * 0.06f;
                Vector3 fwd = path.tan[0] * 1.2f;
                var lineMesh = new Mesh { name = "StartLine" };
                lineMesh.SetVertices(new List<Vector3> { a, b, a + fwd, b + fwd });
                lineMesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
                lineMesh.RecalculateNormals();
                AddMesh(root, "StartLine", lineMesh, m.centreLine, false, null);
                BuildStartGantry(root, path, m);
            }

            // --- Kerbs on the corners, walls on both sides ---
            BuildKerbs(root, path, +1, m.kerb);
            BuildKerbs(root, path, -1, m.kerb);
            BuildWall(root, path, +1, m.wall, m.neonRight, slippery);
            BuildWall(root, path, -1, m.wall, m.neonLeft, slippery);

            // --- Ground plane: karts roll on this; the road mesh is only visual ---
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(root.transform);
            ground.transform.position = new Vector3(0, -0.5f, 120f);
            ground.transform.localScale = new Vector3(1400f, 1f, 1400f);
            ground.GetComponent<Renderer>().sharedMaterial = m.ground;
            ground.GetComponent<Collider>().sharedMaterial = slippery;

            BuildStreetlights(root, path, m);
            BuildCity(root, path, m);
            return root;
        }

        // ---------------------------------------------------------------- walls
        static void BuildWall(GameObject root, TrackPath path, int side, Material wallMat, Material neonMat, PhysicsMaterial phys)
        {
            int n = path.Count;
            float hw = path.halfWidth + 1.2f, t = 0.8f, h = 1.1f; // walls sit just outside the kerbs
            var innerLow = new Vector3[n]; var innerTop = new Vector3[n];
            var outerLow = new Vector3[n]; var outerTop = new Vector3[n];
            var neonLow = new Vector3[n]; var neonTop = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 r = path.right[i] * side;
                innerLow[i] = path.pos[i] + r * hw;
                innerTop[i] = innerLow[i] + Vector3.up * h;
                outerLow[i] = path.pos[i] + r * (hw + t);
                outerTop[i] = outerLow[i] + Vector3.up * h;
                neonLow[i] = innerTop[i] - r * 0.01f - Vector3.up * 0.22f;
                neonTop[i] = innerTop[i] - r * 0.01f - Vector3.up * 0.06f;
            }

            bool innerFlip = side > 0, outerFlip = side < 0;
            var combine = new CombineInstance[3];
            // UV v = metres / 2 so the concrete texture tiles at real size along the barrier.
            combine[0].mesh = Strip(innerLow, innerTop, innerFlip, 0.5f, path);
            combine[1].mesh = Strip(innerTop, outerTop, innerFlip, 0.5f, path);
            combine[2].mesh = Strip(outerLow, outerTop, outerFlip, 0.5f, path);
            for (int c = 0; c < 3; c++) combine[c].transform = Matrix4x4.identity;
            var body = new Mesh { name = "Wall" };
            body.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            body.CombineMeshes(combine, true, false);
            body.RecalculateTangents(); // for the concrete normal map
            // Collider: a taller invisible fence so karts never hop the low barrier.
            var fenceTop = new Vector3[n];
            for (int i = 0; i < n; i++) fenceTop[i] = innerLow[i] + Vector3.up * 3f;
            var fence = Strip(innerLow, fenceTop, innerFlip, 0f, path);
            var go = AddMesh(root, side > 0 ? "WallRight" : "WallLeft", body, wallMat, false, null);
            var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = fence; mc.sharedMaterial = phys;

            AddMesh(root, side > 0 ? "NeonRight" : "NeonLeft", Strip(neonLow, neonTop, innerFlip, 0f, path), neonMat, false, null);
        }

        /// <summary>Red/white kerbs along the edge wherever the road bends.</summary>
        static void BuildKerbs(GameObject root, TrackPath path, int side, Material kerbMat)
        {
            int n = path.Count;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int j = path.Wrap(i + 1);
                float bend = Vector3.Angle(path.tan[path.Wrap(i - 6)], path.tan[path.Wrap(i + 6)]);
                if (bend < 9f) continue;
                float hw = path.halfWidth;
                Vector3 r0 = path.right[i] * side, r1 = path.right[j] * side;
                Vector3 a0 = path.pos[i] + r0 * (hw - 0.2f) + Vector3.up * 0.07f, b0 = path.pos[i] + r0 * (hw + 1.2f) + Vector3.up * 0.12f;
                Vector3 a1 = path.pos[j] + r1 * (hw - 0.2f) + Vector3.up * 0.07f, b1 = path.pos[j] + r1 * (hw + 1.2f) + Vector3.up * 0.12f;
                int k = v.Count;
                v.Add(a0); v.Add(b0); v.Add(a1); v.Add(b1);
                float d0 = path.cum[i] / 2f, d1 = d0 + Vector3.Distance(path.pos[i], path.pos[j]) / 2f;
                uv.Add(new Vector2(0, d0)); uv.Add(new Vector2(1, d0)); uv.Add(new Vector2(0, d1)); uv.Add(new Vector2(1, d1));
                if (side > 0) t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                else t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
            }
            if (v.Count == 0) return;
            var mesh = new Mesh { name = "Kerbs", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals();
            AddMesh(root, side > 0 ? "KerbsRight" : "KerbsLeft", mesh, kerbMat, false, null);
        }

        /// <summary>Overhead gantry at the start line with glowing panels.</summary>
        static void BuildStartGantry(GameObject root, TrackPath path, Materials m)
        {
            var v = new List<Vector3>(); var nn = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var gv = new List<Vector3>(); var gn = new List<Vector3>(); var guv = new List<Vector2>(); var gt = new List<int>();
            float yaw = Quaternion.LookRotation(path.tan[0]).eulerAngles.y;
            float span = path.halfWidth + 2.5f;
            Vector3 p = path.pos[0] + path.tan[0] * 0.6f;
            MeshGen.AddBox(v, nn, uv, t, p - path.right[0] * span + Vector3.up * 3.5f, new Vector3(0.6f, 7f, 0.6f), yaw, 1f);
            MeshGen.AddBox(v, nn, uv, t, p + path.right[0] * span + Vector3.up * 3.5f, new Vector3(0.6f, 7f, 0.6f), yaw, 1f);
            MeshGen.AddBox(v, nn, uv, t, p + Vector3.up * 7.2f, new Vector3(span * 2f + 0.6f, 1.2f, 0.7f), yaw, 1f);
            MeshGen.AddBox(gv, gn, guv, gt, p + Vector3.up * 7.2f - path.tan[0] * 0.38f, new Vector3(span * 1.6f, 0.7f, 0.05f), yaw, 1f);
            AddMesh(root, "Gantry", MeshGen.Build("Gantry", v, nn, uv, t), m.pole, false, null);
            AddMesh(root, "GantryGlow", MeshGen.Build("GantryGlow", gv, gn, guv, gt), m.neonLeft, false, null);
        }

        // ---------------------------------------------------------- streetlights
        static void BuildStreetlights(GameObject root, TrackPath path, Materials m)
        {
            var pv = new List<Vector3>(); var pn = new List<Vector3>(); var puv = new List<Vector2>(); var pt = new List<int>();
            var lv = new List<Vector3>(); var ln = new List<Vector3>(); var luv = new List<Vector2>(); var lt = new List<int>();
            var poolRoot = new GameObject("LightPools").transform; poolRoot.SetParent(root.transform);
            float spacing = path.totalLength / path.Count;
            int every = Mathf.Max(1, Mathf.RoundToInt(32f / spacing));
            int side = 1;
            for (int i = 0; i < path.Count; i += every, side = -side)
            {
                Vector3 r = path.right[i] * side;
                Vector3 basePos = path.pos[i] + r * (path.halfWidth + 2.6f);
                float yaw = Quaternion.LookRotation(-r).eulerAngles.y; // arm points over the road
                MeshGen.AddBox(pv, pn, puv, pt, basePos + Vector3.up * 3.6f, new Vector3(0.22f, 7.2f, 0.22f), yaw, 1f);
                Vector3 armEnd = basePos - r * 2.6f + Vector3.up * 7.1f;
                MeshGen.AddBox(pv, pn, puv, pt, (basePos + Vector3.up * 7.1f + armEnd) * 0.5f, new Vector3(0.14f, 0.14f, 2.7f), yaw, 1f);
                MeshGen.AddBox(lv, ln, luv, lt, armEnd + Vector3.down * 0.12f, new Vector3(0.55f, 0.12f, 0.9f), yaw, 1f);
                MeshGen.Decal("Pool", poolRoot, new Vector3(armEnd.x, 0.08f, armEnd.z), 11f, m.lightPool, new Color(1f, 0.62f, 0.32f, 0.55f));
            }
            AddMesh(root, "Poles", MeshGen.Build("Poles", pv, pn, puv, pt), m.pole, false, null);
            AddMesh(root, "Lamps", MeshGen.Build("Lamps", lv, ln, luv, lt), m.lamp, false, null);
        }

        // ------------------------------------------------------------- scenery
        /// <summary>
        /// Two layers of towers: a street-front row hugging the circuit (so it feels like racing through a city
        /// canyon) and a random background skyline. Windows come from the facade texture; neon signs and
        /// rooftop beacons are separate glowing meshes.
        /// </summary>
        static void BuildCity(GameObject root, TrackPath path, Materials m)
        {
            var rng = new System.Random(1234);
            var bv = new List<Vector3>(); var bn = new List<Vector3>(); var buv = new List<Vector2>(); var bt = new List<int>();
            var signs = new List<Vector3>[3]; var signN = new List<Vector3>[3]; var signUv = new List<Vector2>[3]; var signT = new List<int>[3];
            for (int s = 0; s < 3; s++) { signs[s] = new List<Vector3>(); signN[s] = new List<Vector3>(); signUv[s] = new List<Vector2>(); signT[s] = new List<int>(); }
            var placed = new List<Vector4>(); // x, z, radius (to avoid overlaps)

            bool Free(Vector3 p, float radius)
            {
                foreach (var q in placed) if ((new Vector2(q.x - p.x, q.y - p.z)).magnitude < q.z + radius) return false;
                int ni = path.NearestIndex(p);
                return Vector3.Distance(p, path.pos[ni]) > path.halfWidth + 5f + radius * 0.75f;
            }

            void Tower(Vector3 p, float w, float d, float h, float yaw)
            {
                MeshGen.AddBox(bv, bn, buv, bt, p + Vector3.up * h * 0.5f, new Vector3(w, h, d), yaw, 28f);
                placed.Add(new Vector4(p.x, p.z, Mathf.Max(w, d) * 0.6f, 0));
                // rooftop block
                if (rng.NextDouble() < 0.6) MeshGen.AddBox(bv, bn, buv, bt, p + Vector3.up * (h + 1.5f), new Vector3(w * 0.4f, 3f, d * 0.4f), yaw, 28f);
                // neon sign on the street side of some towers
                if (rng.NextDouble() < 0.55)
                {
                    int s = rng.Next(3);
                    var rot = Quaternion.Euler(0, yaw, 0);
                    bool vertical = rng.NextDouble() < 0.5;
                    Vector3 size = vertical ? new Vector3(1.6f, Mathf.Min(h * 0.45f, 18f), 0.3f) : new Vector3(w * 0.7f, 2.2f, 0.3f);
                    float y = vertical ? h * 0.35f + size.y * 0.5f : h * (0.25f + (float)rng.NextDouble() * 0.5f);
                    Vector3 face = rot * new Vector3(vertical ? w * 0.3f : 0f, y, -d * 0.5f - 0.2f);
                    MeshGen.AddBox(signs[s], signN[s], signUv[s], signT[s], p + face, size, yaw, 1f);
                }
                // red aircraft beacon on tall ones
                if (h > 55f)
                    MeshGen.AddBox(signs[1], signN[1], signUv[1], signT[1], p + Vector3.up * (h + 3.6f), new Vector3(0.6f, 0.6f, 0.6f), yaw, 1f);
            }

            // Street-front row along both sides of the circuit.
            float spacing = path.totalLength / path.Count;
            int step = Mathf.Max(1, Mathf.RoundToInt(26f / spacing));
            for (int i = 0; i < path.Count; i += step)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    float w = 16f + (float)rng.NextDouble() * 10f, d = 14f + (float)rng.NextDouble() * 12f;
                    float off = path.halfWidth + 9f + d * 0.5f + (float)rng.NextDouble() * 4f;
                    Vector3 p = path.pos[i] + path.right[i] * side * off;
                    if (!Free(p, Mathf.Max(w, d) * 0.5f)) continue;
                    float h = 18f + (float)rng.NextDouble() * 45f + (rng.NextDouble() < 0.15 ? 40f : 0f);
                    // face the road: the box's -Z side looks at the track
                    float yaw = Quaternion.LookRotation(-path.right[i] * side).eulerAngles.y + 180f;
                    Tower(p, w, d, h, yaw);
                }
            }

            // Background skyline.
            for (int k = 0, tries = 0; k < 140 && tries < 5000; tries++)
            {
                var p = new Vector3((float)(rng.NextDouble() * 900 - 260), 0, (float)(rng.NextDouble() * 760 - 240));
                float w = 18 + (float)rng.NextDouble() * 26, d = 18 + (float)rng.NextDouble() * 26;
                if (!Free(p, Mathf.Max(w, d) * 0.5f)) continue;
                float h = 25 + (float)rng.NextDouble() * 90;
                Tower(p, w, d, h, rng.Next(0, 4) * 90f);
                k++;
            }

            AddMesh(root, "Buildings", MeshGen.Build("Buildings", bv, bn, buv, bt), m.building, false, null);
            Material[] signMats = { m.neonLeft, m.neonRight, m.signGreen != null ? m.signGreen : m.buildingNeon };
            for (int s = 0; s < 3; s++)
                if (signs[s].Count > 0) AddMesh(root, "Signs" + s, MeshGen.Build("Signs" + s, signs[s], signN[s], signUv[s], signT[s]), signMats[s], false, null);
        }

        // ------------------------------------------------------------- helpers
        /// <summary>A quad strip along the track between two rails. 'flip' reverses which side faces up/out.</summary>
        static Mesh Strip(Vector3[] a, Vector3[] b, bool flip, float uvScale, TrackPath path)
        {
            int n = a.Length;
            var verts = new Vector3[(n + 1) * 2];
            var uvs = new Vector2[(n + 1) * 2];
            for (int i = 0; i <= n; i++)
            {
                int k = i % n;
                float dist = i == n ? path.totalLength : path.cum[k];
                verts[i * 2] = a[k]; verts[i * 2 + 1] = b[k];
                uvs[i * 2] = new Vector2(0, dist * uvScale); uvs[i * 2 + 1] = new Vector2(1, dist * uvScale);
            }
            var tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                int v = i * 2, o = i * 6;
                if (!flip) { tris[o] = v; tris[o + 1] = v + 1; tris[o + 2] = v + 2; tris[o + 3] = v + 2; tris[o + 4] = v + 1; tris[o + 5] = v + 3; }
                else       { tris[o] = v; tris[o + 1] = v + 2; tris[o + 2] = v + 1; tris[o + 3] = v + 2; tris[o + 4] = v + 3; tris[o + 5] = v + 1; }
            }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        static GameObject AddMesh(GameObject parent, string name, Mesh mesh, Material mat, bool collider, PhysicsMaterial phys)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                if (phys != null) mc.sharedMaterial = phys;
            }
            return go;
        }
    }
}
