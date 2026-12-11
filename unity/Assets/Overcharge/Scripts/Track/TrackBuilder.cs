using System.Collections.Generic;
using UnityEngine;

namespace Overcharge
{
    /// <summary>
    /// Builds the visible and solid parts of a track from its TrackPath: road ribbon, walls with
    /// neon strips, dashed centre line, a big ground plane and simple city blocks (greybox scenery).
    /// Everything is generated in code so the tracks stay small and re-runnable.
    /// </summary>
    public static class TrackBuilder
    {
        public class Materials
        {
            public Material road, wall, neonLeft, neonRight, ground, building, buildingNeon, centreLine;
        }

        public static GameObject Build(TrackPath path, Materials m, PhysicsMaterial slippery)
        {
            var root = new GameObject("Track");
            int n = path.Count;
            float hw = path.halfWidth;

            // --- Road surface (just above the ground plane to avoid z-fighting) ---
            var roadA = new Vector3[n]; var roadB = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                roadA[i] = path.pos[i] - path.right[i] * hw + Vector3.up * 0.03f;
                roadB[i] = path.pos[i] + path.right[i] * hw + Vector3.up * 0.03f;
            }
            AddMesh(root, "Road", Strip(roadA, roadB, flip: true, uvScale: 1f / 8f, path), m.road, false, null);

            // --- Dashed centre line ---
            var dashes = new List<Vector3>(); var dashIdx = new List<int>();
            for (int i = 0; i < n; i += 4)
            {
                int j = path.Wrap(i + 2);
                Vector3 a0 = path.pos[i] - path.right[i] * 0.25f + Vector3.up * 0.05f;
                Vector3 b0 = path.pos[i] + path.right[i] * 0.25f + Vector3.up * 0.05f;
                Vector3 a1 = path.pos[j] - path.right[j] * 0.25f + Vector3.up * 0.05f;
                Vector3 b1 = path.pos[j] + path.right[j] * 0.25f + Vector3.up * 0.05f;
                int v = dashes.Count;
                dashes.Add(a0); dashes.Add(b0); dashes.Add(a1); dashes.Add(b1);
                dashIdx.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 }); // faces up
            }
            var dashMesh = new Mesh { name = "Dashes" };
            dashMesh.SetVertices(dashes); dashMesh.SetTriangles(dashIdx, 0); dashMesh.RecalculateNormals();
            AddMesh(root, "CentreLine", dashMesh, m.centreLine, false, null);

            // --- Start/finish line ---
            {
                Vector3 a = path.pos[0] - path.right[0] * hw + Vector3.up * 0.06f;
                Vector3 b = path.pos[0] + path.right[0] * hw + Vector3.up * 0.06f;
                Vector3 fwd = path.tan[0] * 2f;
                var lineMesh = new Mesh { name = "StartLine" };
                lineMesh.SetVertices(new List<Vector3> { a, b, a + fwd, b + fwd });
                lineMesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
                lineMesh.RecalculateNormals();
                AddMesh(root, "StartLine", lineMesh, m.neonLeft, false, null);
            }

            // --- Walls on both sides, solid + a glowing neon strip ---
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

            BuildCity(root, path, m);
            return root;
        }

        // ---------------------------------------------------------------- walls
        static void BuildWall(GameObject root, TrackPath path, int side, Material wallMat, Material neonMat, PhysicsMaterial phys)
        {
            int n = path.Count;
            float hw = path.halfWidth, t = 1.0f, h = 1.6f;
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
                neonLow[i] = innerLow[i] - r * 0.02f + Vector3.up * (h * 0.55f);
                neonTop[i] = neonLow[i] + Vector3.up * 0.25f;
            }

            bool innerFlip = side > 0, outerFlip = side < 0;
            var combine = new CombineInstance[3];
            combine[0].mesh = Strip(innerLow, innerTop, innerFlip, 0f, path);
            combine[1].mesh = Strip(innerTop, outerTop, innerFlip, 0f, path);
            combine[2].mesh = Strip(outerLow, outerTop, outerFlip, 0f, path);
            for (int c = 0; c < 3; c++) combine[c].transform = Matrix4x4.identity;
            var body = new Mesh { name = "Wall" };
            body.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            body.CombineMeshes(combine, true, false);
            AddMesh(root, side > 0 ? "WallRight" : "WallLeft", body, wallMat, true, phys);

            AddMesh(root, side > 0 ? "NeonRight" : "NeonLeft", Strip(neonLow, neonTop, innerFlip, 0f, path), neonMat, false, null);
        }

        // ------------------------------------------------------------- scenery
        static void BuildCity(GameObject root, TrackPath path, Materials m)
        {
            var rng = new System.Random(1234);
            var dark = new List<CombineInstance>();
            var neon = new List<CombineInstance>();
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(cube);

            int placed = 0, tries = 0;
            while (placed < 170 && tries < 4000)
            {
                tries++;
                float x = (float)(rng.NextDouble() * 700 - 150);
                float z = (float)(rng.NextDouble() * 520 - 120);
                var p = new Vector3(x, 0, z);
                int ni = path.NearestIndex(p);
                if (Vector3.Distance(p, path.pos[ni]) < path.halfWidth + 22f) continue;

                float w = 14 + (float)rng.NextDouble() * 22, d = 14 + (float)rng.NextDouble() * 22;
                float h = 12 + (float)rng.NextDouble() * 55;
                var ci = new CombineInstance
                {
                    mesh = cubeMesh,
                    transform = Matrix4x4.TRS(new Vector3(x, h / 2f, z), Quaternion.Euler(0, rng.Next(0, 4) * 90 + (float)rng.NextDouble() * 12, 0), new Vector3(w, h, d))
                };
                dark.Add(ci);
                if (rng.NextDouble() < 0.45) // neon sign band near the top of some buildings
                {
                    var band = ci;
                    band.transform = ci.transform * Matrix4x4.TRS(new Vector3(0, 0.32f, 0), Quaternion.identity, new Vector3(1.02f, 0.06f, 1.02f));
                    neon.Add(band);
                }
                placed++;
            }
            AddCombined(root, "Buildings", dark, m.building);
            AddCombined(root, "BuildingNeon", neon, m.buildingNeon);
        }

        static void AddCombined(GameObject root, string name, List<CombineInstance> parts, Material mat)
        {
            if (parts.Count == 0) return;
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            AddMesh(root, name, mesh, mat, false, null);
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

        static void AddMesh(GameObject parent, string name, Mesh mesh, Material mat, bool collider, PhysicsMaterial phys)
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
        }
    }
}
