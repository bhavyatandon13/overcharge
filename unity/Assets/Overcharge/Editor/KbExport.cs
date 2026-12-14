#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Overcharge.EditorTools
{
    /// <summary>
    /// Prints the geometry of every corner (from the same TrackPath the game uses) so the RAG knowledge base notes in
    /// web/api/kb are written against the real track. Run:
    ///   Unity -batchmode -quit -projectPath unity -executeMethod Overcharge.EditorTools.KbExport.Corners -logFile -
    /// </summary>
    public static class KbExport
    {
        public static void Corners()
        {
            var go = new GameObject("KbTrack");
            var path = TrackPath.Create(go, NeonCityData.Knots(), NeonCityData.HalfWidth);
            var sb = new StringBuilder();
            sb.AppendLine($"[KB] lap length {path.totalLength:0} m, {path.corners.Length} corners");
            float prevEnd = 0f;
            foreach (var c in path.corners)
            {
                float s = path.cum[c.start], e = path.cum[c.end], a = path.cum[c.apex];
                float len = e >= s ? e - s : e + path.totalLength - s;
                sb.AppendLine($"[KB] C{c.id}: {(c.direction > 0 ? "right" : "left")} {c.turnDegrees:0} deg, starts {s:0} m, apex {a:0} m, ends {e:0} m, length {len:0} m, straight before {Mathf.Max(0, s - prevEnd):0} m");
                prevEnd = e;
            }
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(go);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
#endif
