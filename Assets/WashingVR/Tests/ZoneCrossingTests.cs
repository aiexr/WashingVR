using System;
using NUnit.Framework;
using WashingVR.Gameplay;

namespace WashingVR.Tests
{
    public class ZoneCrossingTests
    {
        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void CrossingTimeIsInterpolatedAtEachRefreshRate(int hz)
        {
            for (int zone = 0; zone < 8; zone++)
            {
                var gesture = new ZoneCrossing();
                float x = .3f * (float)Math.Sin(zone * Math.PI / 4);
                float y = .3f * (float)Math.Cos(zone * Math.PI / 4);
                double dt = 1d / hz;
                Assert.AreEqual(-1, gesture.Sample(x, y, -.04f, 1 - .4 * dt, .3f, 1, out _));
                Assert.AreEqual(zone, gesture.Sample(x, y, .06f, 1 + .6 * dt, .3f, 1, out var when));
                Assert.AreEqual(1, when, 1e-7);
                Assert.AreEqual(-1, gesture.Sample(x, y, -.001f, 1 + dt, .3f, 1, out _));
                Assert.AreEqual(-1, gesture.Sample(x, y, .01f, 1 + 2 * dt, .3f, 1, out _));
            }
        }

        [Test]
        public void NearPlaneSampleDoesNotLoseTheStrikeOrLeaveItArmed()
        {
            var hand = new ZoneCrossing();
            Assert.AreEqual(-1, hand.Sample(0, .3f, -.04f, .98, .3f, 1, out _));
            Assert.AreEqual(-1, hand.Sample(0, .3f, -1e-9f, 1, .3f, 1, out _));
            Assert.AreEqual(0, hand.Sample(0, .3f, .04f, 1.02, .3f, 1, out var when));
            Assert.AreEqual(1, when, 1e-7);
            Assert.AreEqual(-1, hand.Sample(0, .3f, -.01f, 1.04, .3f, 1, out _));
            Assert.AreEqual(-1, hand.Sample(0, .3f, .01f, 1.06, .3f, 1, out _));
        }

        [Test]
        public void OppositeSweepsAcrossSevenAndZeroRearmIndependently()
        {
            var hands = new ZoneCrossing[2];
            int emitted = 0;

            // At y = .275 the seam is near x = -.114. Each strike intersects
            // a quarter of the way across the sweep, before changing sectors.
            Sample(0, -.13f, -.04f, .97);
            Sample(1, -.10f, -.04f, .97);
            Sample(0, -.13f, -.01f, .99);
            Sample(1, -.10f, -.01f, .99);
            Sample(0, -.10f, .03f, 1.03, 7, 1);
            Sample(1, -.13f, .03f, 1.03, 0, 1);
            Sample(0, -.10f, .03f, 1.05);
            Sample(1, -.13f, .03f, 1.05);
            Assert.AreEqual(2, emitted);

            // Only hand 0 withdraws far enough. Hand 1's shallow recrossing
            // must neither emit a strike nor consume hand 0's armed state.
            Sample(0, -.10f, -.04f, 1.07);
            Sample(1, -.13f, -.01f, 1.09);
            Sample(1, -.13f, .01f, 1.11);
            Sample(0, -.10f, .04f, 1.13, 0, 1.10);
            Assert.AreEqual(3, emitted);

            Sample(1, -.13f, -.04f, 1.14);
            Sample(0, -.10f, -.01f, 1.15);
            Sample(0, -.10f, .01f, 1.17);
            Sample(1, -.13f, .04f, 1.18, 7, 1.16);
            Assert.AreEqual(4, emitted);

            void Sample(int hand, float x, float z, double time, int expectedZone = -1, double expectedTime = 0)
            {
                int zone = hands[hand].Sample(x, .275f, z, time, .3f, 1, out var when);
                Assert.AreEqual(expectedZone, zone, "Hand {0} at {1}s.", hand, time);
                if (zone < 0) return;
                ++emitted;
                Assert.AreEqual(expectedTime, when, 1e-7);
            }
        }

        [Test]
        public void RejectsLostTrackingAndOffRingCrossings()
        {
            var gesture = new ZoneCrossing();
            gesture.Sample(.3f, 0, -.1f, 0, .3f, 1, out _);
            Assert.AreEqual(-1, gesture.Sample(.3f, 0, .1f, .2, .3f, 1, out _));
            gesture.Sample(0, 0, -.1f, .21, .3f, 1, out _);
            Assert.AreEqual(-1, gesture.Sample(0, 0, .1f, .22, .3f, 1, out _));
        }
    }
}
