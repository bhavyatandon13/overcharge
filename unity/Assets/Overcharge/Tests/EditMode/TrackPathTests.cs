using NUnit.Framework;
using UnityEngine;

namespace Overcharge.Tests
{
    public class TrackPathTests
    {
        TrackPath MakePath()
        {
            var go = new GameObject("TestTrack");
            return TrackPath.Create(go, NeonCityData.Knots(), NeonCityData.HalfWidth);
        }

        [Test]
        public void NeonCity_HasSensibleLength_AndEvenWaypoints()
        {
            var p = MakePath();
            Assert.Greater(p.totalLength, 700f, "lap should be long enough to be fun");
            Assert.Less(p.totalLength, 1800f);
            float spacing = p.totalLength / p.Count;
            Assert.That(spacing, Is.InRange(2f, 4.5f));
            Object.DestroyImmediate(p.gameObject);
        }

        [Test]
        public void Waypoints_AreOrderedAlongTrack()
        {
            var p = MakePath();
            for (int i = 1; i < p.Count; i++) Assert.Greater(p.cum[i], p.cum[i - 1]);
            Object.DestroyImmediate(p.gameObject);
        }

        [Test]
        public void AdvanceIndex_FollowsAKartForward()
        {
            var p = MakePath();
            int idx = 10;
            for (int step = 0; step < 50; step++)
            {
                Vector3 where = p.pos[p.Wrap(10 + step)];
                idx = p.AdvanceIndex(where, idx);
            }
            Assert.AreEqual(p.Wrap(59), idx);
            Object.DestroyImmediate(p.gameObject);
        }

        [Test]
        public void GridPose_IsBehindTheStartLine()
        {
            var p = MakePath();
            p.GridPose(10f, 0f, out Vector3 pos, out Quaternion rot);
            int idx = p.NearestIndex(pos);
            Assert.Greater(idx, p.Count * 0.9f, "grid slots sit just before waypoint 0");
            Object.DestroyImmediate(p.gameObject);
        }

        [Test]
        public void TurnAhead_IsLargerInACornerThanOnAStraight()
        {
            var p = MakePath();
            float maxTurn = 0f, minTurn = 999f;
            for (int i = 0; i < p.Count; i += 5)
            {
                float t = p.TurnAhead(i, 20);
                maxTurn = Mathf.Max(maxTurn, t); minTurn = Mathf.Min(minTurn, t);
            }
            Assert.Greater(maxTurn, minTurn + 10f);
            Object.DestroyImmediate(p.gameObject);
        }
    }
}
