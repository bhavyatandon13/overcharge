using UnityEngine;

namespace Overcharge
{
    /// <summary>Places the fun stuff on a track: rows of item boxes and speed-boost pads.</summary>
    public static class TrackProps
    {
        // Positions as fractions of the lap, with sideways offsets in metres.
        static readonly float[] BoxRows = { 0.10f, 0.33f, 0.58f, 0.82f };
        static readonly float[] PadAt = { 0.05f, 0.21f, 0.45f, 0.70f, 0.92f };
        static readonly float[] PadLateral = { 0f, -3.5f, 3.5f, 0f, -3f };

        public static void Place(TrackPath path)
        {
            var root = new GameObject("TrackProps").transform;
            float hw = path.halfWidth;

            foreach (float f in BoxRows)
            {
                int i = path.Wrap(Mathf.RoundToInt(f * path.Count));
                foreach (float lat in new[] { -hw * 0.5f, 0f, hw * 0.5f })
                    ItemBox.Create(path.pos[i] + path.right[i] * lat, root);
            }

            for (int k = 0; k < PadAt.Length; k++)
            {
                int i = path.Wrap(Mathf.RoundToInt(PadAt[k] * path.Count));
                var rot = Quaternion.LookRotation(path.tan[i], Vector3.up);
                BoostPad.Create(path.pos[i] + path.right[i] * PadLateral[k], rot, root);
            }
        }
    }
}
