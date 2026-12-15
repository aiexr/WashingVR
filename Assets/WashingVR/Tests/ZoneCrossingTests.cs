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
