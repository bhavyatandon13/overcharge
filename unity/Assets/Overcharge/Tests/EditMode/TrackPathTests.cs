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
        public void Corners_AreFound_NumberedInRaceOrder_AndMatchTheKnowledgeBase()
        {
            var p = MakePath();
            Assert.AreEqual(6, p.corners.Length, "the RAG notes in web/api/kb/neon_city.json describe 6 corners");
            for (int c = 0; c < p.corners.Length; c++)
            {
                Assert.AreEqual(c + 1, p.corners[c].id);
                if (c > 0) Assert.Greater(p.cum[p.corners[c].start], p.cum[p.corners[c - 1].start]);
                Assert.AreEqual(c, p.cornerOf[p.corners[c].apex]);
            }
            Assert.AreEqual(1, p.corners[3].direction, "Corner 4 is the only right-hander");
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
