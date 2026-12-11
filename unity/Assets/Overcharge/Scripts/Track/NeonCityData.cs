using UnityEngine;

namespace Overcharge
{
    /// <summary>Layout of Level 1, Neon City: a wide night-city circuit with gentle turns.</summary>
    public static class NeonCityData
    {
        public const float HalfWidth = 9f;   // wide roads: easy first level
        public const int Laps = 3;
        public const float ParTimeSeconds = 125f;

        // Knot positions (x, z) in metres for the closed centre-line spline. Scaled up for a longer lap.
        static readonly Vector2[] Knots2D =
        {
            new Vector2(0, 0),     new Vector2(70, -6),   new Vector2(140, 0),
            new Vector2(200, 45),  new Vector2(212, 115), new Vector2(175, 175),
            new Vector2(105, 198), new Vector2(45, 175),  new Vector2(0, 188),
            new Vector2(-58, 165), new Vector2(-95, 105), new Vector2(-82, 45),
            new Vector2(-45, 12),
        };

        public static Vector3[] Knots()
        {
            var k = new Vector3[Knots2D.Length];
            for (int i = 0; i < k.Length; i++) k[i] = new Vector3(Knots2D[i].x * 1.3f, 0f, Knots2D[i].y * 1.3f);
            return k;
        }
    }
}
