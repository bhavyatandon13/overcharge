using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;

namespace Overcharge
{
    /// <summary>
    /// The racing line of a track. A closed Unity Spline (the "centre line") is sampled into evenly
    /// spaced waypoints. Everything that needs to know "where am I on the track?" uses this:
    /// lap counting, race position, AI steering, respawning and wrong-way checks.
    /// </summary>
    public class TrackPath : MonoBehaviour
    {
        public SplineContainer container;
        public float halfWidth = 8f;

        public Vector3[] pos;     // waypoint positions
        public Vector3[] tan;     // forward direction at each waypoint
        public Vector3[] right;   // right-hand direction at each waypoint
        public float[] cum;       // distance from the start line to each waypoint
        public float totalLength;

        public int Count => pos.Length;

        /// <summary>A corner of the circuit, found from the spline's curvature. IDs (C1, C2...) run from the start line.</summary>
        [System.Serializable]
        public struct Corner { public int id; public int start, end, apex; public float turnDegrees; public int direction; } // direction +1 right, -1 left
        public Corner[] corners = new Corner[0];
        public int[] cornerOf;   // waypoint -> corner index in 'corners', or -1 on a straight

        /// <summary>Create a closed spline from knot positions and sample it into waypoints.</summary>
        public static TrackPath Create(GameObject host, Vector3[] knots, float halfWidth, float spacing = 3f)
        {
            var path = host.AddComponent<TrackPath>();
            path.halfWidth = halfWidth;

            var sc = host.AddComponent<SplineContainer>();
            var spline = sc.Spline;
            spline.Clear();
            foreach (var k in knots)
                spline.Add(new BezierKnot((float3)k), TangentMode.AutoSmooth);
            spline.Closed = true;
            path.container = sc;

            path.Sample(spacing);
            return path;
        }

        void Sample(float spacing)
        {
            float length = container.CalculateLength();
            int n = Mathf.Max(60, Mathf.RoundToInt(length / spacing));
            pos = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                container.Evaluate((float)i / n, out float3 p, out float3 t, out float3 u);
                pos[i] = new Vector3(p.x, 0f, p.z); // tracks are flat in Phase 2
            }

            tan = new Vector3[n];
            right = new Vector3[n];
            cum = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 next = pos[(i + 1) % n];
                Vector3 prev = pos[(i - 1 + n) % n];
                Vector3 t = (next - prev).normalized;
                tan[i] = t;
                right[i] = Vector3.Cross(Vector3.up, t).normalized;
                if (i > 0) cum[i] = cum[i - 1] + Vector3.Distance(pos[i - 1], pos[i]);
            }
            totalLength = cum[n - 1] + Vector3.Distance(pos[n - 1], pos[0]);
            FindCorners();
        }

        /// <summary>
        /// Marks every waypoint where the road bends, joins nearby bends into one corner, and numbers corners in
        /// race order. The same rule (9 degrees over 12 waypoints) places the kerbs, so corners match what you see.
        /// </summary>
        void FindCorners()
        {
            // The circuit curves gently almost everywhere, so a corner is a *peak* of curvature: the waypoint that bends
            // more than everything within ~30 m, spreading out until the bend drops below half its peak.
            int n = Count;
            var ang = new float[n];
            for (int i = 0; i < n; i++) ang[i] = Vector3.Angle(tan[Wrap(i - 6)], tan[Wrap(i + 6)]);
            var list = new System.Collections.Generic.List<Corner>();
            var taken = new bool[n];
            var order = new System.Collections.Generic.List<int>();
            for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((x, y) => ang[y].CompareTo(ang[x]));           // strongest bends first
            foreach (int p in order)
            {
                if (ang[p] < 12f) break;                             // gentle curves are not corners
                if (taken[p]) continue;
                float edge = Mathf.Max(6f, ang[p] * 0.5f);
                int a = p, b = p;
                for (int k = 1; k < n / 4 && ang[Wrap(p - k)] > edge && !taken[Wrap(p - k)]; k++) a = Wrap(p - k);
                for (int k = 1; k < n / 4 && ang[Wrap(p + k)] > edge && !taken[Wrap(p + k)]; k++) b = Wrap(p + k);
                int len = Wrap(b - a) + 1;
                if (len < 6) continue;
                for (int i = a; ; i = Wrap(i + 1)) { taken[i] = true; if (i == b) break; }
                // keep a small buffer so neighbouring corners stay separate
                for (int k = 1; k <= 4; k++) { taken[Wrap(a - k)] = true; taken[Wrap(b + k)] = true; }
                float signed = Vector3.SignedAngle(tan[Wrap(a - 6)], tan[Wrap(b + 6)], Vector3.up);
                list.Add(new Corner { start = a, end = b, apex = p, turnDegrees = Mathf.Abs(signed), direction = signed >= 0 ? 1 : -1 });
            }
            list.Sort((x, y) => cum[x.start].CompareTo(cum[y.start]));
            corners = list.ToArray();
            cornerOf = new int[n];
            for (int i = 0; i < n; i++) cornerOf[i] = -1;
            for (int c = 0; c < corners.Length; c++)
            {
                corners[c].id = c + 1;
                for (int i = corners[c].start; ; i = Wrap(i + 1)) { cornerOf[i] = c; if (i == corners[c].end) break; }
            }
        }

        public int Wrap(int i) => ((i % Count) + Count) % Count;

        /// <summary>Find the waypoint nearest to p, searching a small window around the last known index.</summary>
        public int AdvanceIndex(Vector3 p, int last)
        {
            int best = last;
            float bestD = float.MaxValue;
            for (int k = -6; k <= 24; k++)
            {
                int i = Wrap(last + k);
                float d = (pos[i].x - p.x) * (pos[i].x - p.x) + (pos[i].z - p.z) * (pos[i].z - p.z);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>Slow full search, used for spawning and respawning.</summary>
        public int NearestIndex(Vector3 p)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                float d = (pos[i].x - p.x) * (pos[i].x - p.x) + (pos[i].z - p.z) * (pos[i].z - p.z);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>Sideways distance from the centre line (positive = to the right).</summary>
        public float LateralOffset(Vector3 p, int i) => Vector3.Dot(p - pos[i], right[i]);

        /// <summary>How sharply the road turns over the next 'steps' waypoints, in degrees.</summary>
        public float TurnAhead(int i, int steps)
        {
            float maxAngle = 0f;
            for (int s = 4; s <= steps; s += 4)
                maxAngle = Mathf.Max(maxAngle, Vector3.Angle(tan[i], tan[Wrap(i + s)]));
            return maxAngle;
        }

        /// <summary>Spawn pose 'metersBehindLine' before the start line, 'lateral' metres from the centre.</summary>
        public void GridPose(float metersBehindLine, float lateral, out Vector3 p, out Quaternion rot)
        {
            float spacing = totalLength / Count;
            int i = Wrap(-Mathf.RoundToInt(metersBehindLine / spacing));
            p = pos[i] + right[i] * lateral;
            rot = Quaternion.LookRotation(tan[i], Vector3.up);
        }
    }
}
