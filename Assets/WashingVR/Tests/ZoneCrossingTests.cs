using System;
using NUnit.Framework;
using WashingVR.Core;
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
                float x = .3f * (float)Math.Sin((zone + .5) * Math.PI / 4);
                float y = .3f * (float)Math.Cos((zone + .5) * Math.PI / 4);
                double dt = 1d / hz;
                Assert.AreEqual(-1, gesture.Sample(x, y, -.04f, 1 - .4 * dt, .3f, 1, out _));
                Assert.AreEqual(zone, gesture.Sample(x, y, .06f, 1 + .6 * dt, .3f, 1, out var when));
                Assert.AreEqual(1, when, 1e-7);
                Assert.AreEqual(-1, gesture.Sample(x, y, -.001f, 1 + dt, .3f, 1, out _));
                Assert.AreEqual(-1, gesture.Sample(x, y, .01f, 1 + 2 * dt, .3f, 1, out _));
            }
        }

        [TestCase(0, 22.5f)]
        [TestCase(1, 67.5f)]
        [TestCase(2, 112.5f)]
        [TestCase(3, 157.5f)]
        [TestCase(4, 202.5f)]
        [TestCase(5, 247.5f)]
        [TestCase(6, 292.5f)]
        [TestCase(7, 337.5f)]
        public void ButtonCentersAndClockwiseBoundaries(int zone, float angle)
        {
            Assert.AreEqual(angle, ZoneCrossing.CenterDegrees(zone));
            foreach (double delta in new[] { -22.49, 0, 22.49, 22.51 })
            {
                double a = (angle + delta) * Math.PI / 180;
                float x = .3f * (float)Math.Sin(a), y = .3f * (float)Math.Cos(a);
                var hand = new ZoneCrossing();
                hand.Sample(x, y, -.04f, 0, .3f, 1, out _);
                Assert.AreEqual(delta > 22.5 ? (zone + 1) % 8 : zone,
                    hand.Sample(x, y, .04f, .02, .3f, 1, out _));
            }
        }

        [Test]
        public void NearPlaneSampleDoesNotLoseTheStrikeOrLeaveItArmed()
        {
            var hand = new ZoneCrossing();
            Assert.AreEqual(-1, hand.Sample(.115f, .277f, -.04f, .98, .3f, 1, out _));
            Assert.AreEqual(-1, hand.Sample(.115f, .277f, -1e-9f, 1, .3f, 1, out _));
            Assert.AreEqual(0, hand.Sample(.115f, .277f, .04f, 1.02, .3f, 1, out var when));
            Assert.AreEqual(1, when, 1e-7);
            Assert.AreEqual(-1, hand.Sample(.115f, .277f, -.01f, 1.04, .3f, 1, out _));
            Assert.AreEqual(-1, hand.Sample(.115f, .277f, .01f, 1.06, .3f, 1, out _));
        }

        [Test]
        public void OppositeSweepsAcrossSevenAndZeroRearmIndependently()
        {
            var hands = new ZoneCrossing[2];
            int emitted = 0;

            // At y = .275 the seam is at x = 0. Each strike intersects
            // a quarter of the way across the sweep, before changing sectors.
            Sample(0, -.015f, -.04f, .97);
            Sample(1, .015f, -.04f, .97);
            Sample(0, -.015f, -.01f, .99);
            Sample(1, .015f, -.01f, .99);
            Sample(0, .015f, .03f, 1.03, 7, 1);
            Sample(1, -.015f, .03f, 1.03, 0, 1);
            Sample(0, .015f, .03f, 1.05);
            Sample(1, -.015f, .03f, 1.05);
            Assert.AreEqual(2, emitted);

            // Only hand 0 withdraws far enough. Hand 1's shallow recrossing
            // must neither emit a strike nor consume hand 0's armed state.
            Sample(0, .015f, -.04f, 1.07);
            Sample(1, -.015f, -.01f, 1.09);
            Sample(1, -.015f, .01f, 1.11);
            Sample(0, .015f, .04f, 1.13, 0, 1.10);
            Assert.AreEqual(3, emitted);

            Sample(1, -.015f, -.04f, 1.14);
            Sample(0, .015f, -.01f, 1.15);
            Sample(0, .015f, .01f, 1.17);
            Sample(1, -.015f, .04f, 1.18, 7, 1.16);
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
        public void HeldContactThroughPlacementAndCountInRequiresEachHandToWithdraw()
        {
            var input = new StrikeInput();
            var game = new TapSession(new[] { new TapNote(0, 2), new TapNote(4, 2) }, .045, .110);
            int feedback = 0;
            game.Feedback += (hit, progress, judgment, hand, paired) =>
            {
                int zone = hit.Zone;
                Assert.AreEqual(hand == 0 ? 0 : 4, zone);
                Assert.AreEqual(hand == 0 ? Judgment.Perfect : Judgment.Good, judgment);
                ++feedback;
            };

            Move(0, -.04f, -1.02);
            Move(0, .04f, -1);
            input.Reset(game);
            Move(0, .04f, -.99);
            Move(1, -.04f, 1.84);
            Move(0, -.04f, 1.85);
            Move(1, .04f, 1.87);
            // Hover just behind the plane before the window opens at 1.890.
            // Carrying the earlier withdrawal forward would score this drift at 1.900.
            Move(0, -.01f, 1.88);
            Move(0, .01f, 1.92);
            Move(1, .04f, 1.93);
            input.Advance(1.94);
            Assert.AreEqual(0, feedback);
            Assert.AreEqual(0, game.Score);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));

            Move(0, -.04f, 1.98);
            Move(1, -.01f, 1.98);
            Move(1, .01f, 2.02);
            Move(0, .04f, 2.02);
            input.Advance(2.04);
            Assert.AreEqual(1, feedback);
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
            Assert.AreEqual(500000, game.Score);

            Move(1, -.04f, 2.06);
            Move(1, .04f, 2.10);
            input.Advance(2.12);
            Assert.AreEqual(2, feedback);
            Assert.AreEqual(Judgment.Good, game.GetJudgment(1));
            Assert.AreEqual(2, game.Combo);
            Assert.AreEqual(800000, game.Score);
            Assert.IsTrue(game.Complete);

            void Move(int hand, float z, double time) =>
                input.Motion(hand, hand == 0 ? .115f : -.115f, hand == 0 ? .277f : -.277f, z, 10 + time, time, .3f, 1);
        }

        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        [TestCase(15)] // Sparse: only the withdrawn and forward endpoints.
        public void ContinuousSweepsScoreGoodJustInsideOpeningWindow(int hz)
        {
            var input = new StrikeInput();
            var game = new TapSession(new[] { new TapNote(0, 2), new TapNote(4, 2) }, .045, .110);
            input.Reset(game);
            int feedback = 0;
            game.Feedback += (hit, progress, judgment, hand, paired) =>
            {
                int zone = hit.Zone;
                Assert.AreEqual(hand * 4, zone);
                Assert.AreEqual(Judgment.Good, judgment);
                ++feedback;
            };

            // Both hands cross at 1.891 s, one millisecond into the Good window.
            // A slower steady sweep must work too, regardless of intermediate poses.
            for (int frame = 0; ; ++frame)
            {
                double offset = frame / (double)hz - .060;
                double time = 1.891 + offset;
                input.Motion(0, .115f, .277f, (float)offset, 10 + time, time, .3f, 1);
                input.Motion(1, -.115f, -.277f, (float)(offset * .5), 10 + time, time, .3f, 1);
                if (offset >= 0) break;
            }
            input.Advance(1.93);
            Assert.AreEqual(2, feedback);
            Assert.AreEqual(Judgment.Good, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(1));
            Assert.AreEqual(2, game.Combo);
            Assert.AreEqual(600000, game.Score);
        }

        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        [TestCase(15)]
        public void GraduallyDeceleratingOpeningStrikeScoresGood(int hz)
        {
            var input = new StrikeInput();
            var game = new TapSession(new[] { new TapNote(0, 2) }, .045, .110);
            input.Reset(game);

            // Constant deceleration to 0.35 m/s at contact. Speed more than halves
            // over the approach, but never between consecutive sampled segments.
            for (int frame = 0; ; ++frame)
            {
                double offset = frame / (double)hz - .060;
                double time = 1.891 + offset;
                float z = (float)(.35 * offset - 6 * offset * offset);
                input.Motion(0, .115f, .277f, z, 10 + time, time, .3f, 1);
                if (offset >= 0) break;
            }
            input.Advance(1.93);
            Assert.AreEqual(Judgment.Good, game.GetJudgment(0));
            Assert.AreEqual(1, game.Combo);
            Assert.AreEqual(600000, game.Score);
        }

        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        [TestCase(15)]
        public void BrakingAcrossOpeningEdgeIsIndependentOfSamplePhase(int hz)
        {
            // At 72 Hz, shifting the first sample from -60 to -59 ms makes the
            // final segment less than half as fast despite constant braking.
            for (int leadMs = 66; leadMs >= 53; --leadMs)
            {
                var input = new StrikeInput();
                var game = new TapSession(new[] { new TapNote(0, 2) }, .045, .110);
                input.Reset(game);
                for (int frame = 0; ; ++frame)
                {
                    double offset = frame / (double)hz - leadMs * .001;
                    double time = 1.891 + offset;
                    float z = (float)(.24 * offset - 7 * offset * offset);
                    input.Motion(0, .115f, .277f, z, 10 + time, time, .3f, 1);
                    if (offset >= 0) break;
                }
                input.Advance(1.93);
                Assert.AreEqual(Judgment.Good, game.GetJudgment(0), "First sample {0} ms before contact.", leadMs);
                Assert.AreEqual(600000, game.Score);
            }
        }

        [TestCase(-.029f)] // Slow entry followed by acceleration
        [TestCase(-.055f)] // Already braking before the sudden stall
        [TestCase(-.074f)] // Predicted stop between the midpoint and the sample endpoint
        [TestCase(-.075f)]
        public void NearPlaneDriftAfterApproachRequiresFreshWithdrawal(float startZ)
        {
            var input = new StrikeInput();
            var game = new TapSession(new[] { new TapNote(0, 2) }, .045, .110);
            input.Reset(game);
            int feedback = 0;
            game.Feedback += (hit, progress, judgment, hand, paired) => ++feedback;

            // Move quickly to within 1 mm, then drift across at 0.1 m/s
            // just inside the first Good window.
            Move(startZ, 1.84);
            Move(-.027f, 1.86);
            Move(-.001f, 1.881);
            Move(.001f, 1.901);
            Move(-.001f, 1.92);
            Move(.001f, 1.94);
            input.Advance(1.96);
            Assert.AreEqual(0, feedback);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(0));
            Assert.AreEqual(0, game.Score);

            Move(-.04f, 1.98);
            Move(.04f, 2.02);
            input.Advance(2.04);
            Assert.AreEqual(1, feedback);
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(1000000, game.Score);

            void Move(float z, double time) => input.Motion(0, .115f, .277f, z, 10 + time, time, .3f, 1);
        }

        [TestCase(-.01f)] // Stopped
        [TestCase(-.02f)] // Reversed without withdrawing far enough
        public void InterruptedCountInApproachRequiresFreshWithdrawal(float heldZ)
        {
            var input = new StrikeInput();
            var game = new TapSession(new[] { new TapNote(0, 2) }, .045, .110);
            input.Reset(game);
            Move(-.04f, 1.85);
            Move(-.01f, 1.87);
            Move(heldZ, 1.88);
            Move(.04f, 1.94);
            input.Advance(1.96);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(0));
            Assert.AreEqual(0, game.Score);

            Move(-.04f, 1.98);
            Move(.04f, 2.02);
            input.Advance(2.04);
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(1000000, game.Score);

            void Move(float z, double time) => input.Motion(0, .115f, .277f, z, 10 + time, time, .3f, 1);
        }

        [TestCase(2, .110, -.110001, Judgment.Pending, 0)]
        [TestCase(2, .110, -.110, Judgment.Good, 600000)]
        [TestCase(2, .110, 0, Judgment.Perfect, 1000000)]
        [TestCase(0, .075, -.075, Judgment.Good, 600000)]
        public void FirstChordUsesInterpolatedSongTime(double first, double good, double offset,
            Judgment expected, int score)
        {
            var input = new StrikeInput();
            var game = new TapSession(new[] { new TapNote(0, first), new TapNote(4, first) }, .045, good);
            input.Reset(game);
            double time = first + offset;
            // Both endpoints arrive after placement; the sweep can straddle the opening edge.
            input.Motion(0, .115f, .277f, -.04f, 20, time - .02, .3f, 1);
            input.Motion(1, -.115f, -.277f, -.04f, 20, time - .02, .3f, 1);
            input.Motion(1, -.115f, -.277f, .04f, 20.04, time + .02, .3f, 1);
            input.Motion(0, .115f, .277f, .04f, 20.04, time + .02, .3f, 1);
            input.Advance(time + .04);
            Assert.AreEqual(expected, game.GetJudgment(0));
            Assert.AreEqual(expected, game.GetJudgment(1));
            Assert.AreEqual(score, game.Score);
            Assert.AreEqual(expected == Judgment.Pending ? 0 : 2, game.Combo);
        }

        [Test]
        public void ImmediateRetryClearsQueuedStrikeAndOtherHandsWithdrawal()
        {
            var notes = new[] { new TapNote(0, 0), new TapNote(4, 0) };
            var input = new StrikeInput();
            input.Reset(new TapSession(notes, .045, .110));
            input.Motion(0, .115f, .277f, -.04f, 30, -.01, .3f, 1);
            input.Motion(0, .115f, .277f, .04f, 30.02, .01, .3f, 1);
            input.Motion(1, -.115f, -.277f, -.04f, 30.02, .01, .3f, 1);

            // Retry before dispatch, without a tracking gap that would disarm the other hand.
            var retry = new TapSession(notes, .045, .110);
            input.Reset(retry);
            input.Motion(0, .115f, .277f, .04f, 30.04, .01, .3f, 1);
            input.Motion(1, -.115f, -.277f, .04f, 30.04, .01, .3f, 1);
            input.Advance(.03);
            Assert.AreEqual(0, retry.Score);
            Assert.AreEqual(Judgment.Pending, retry.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, retry.GetJudgment(1));

            input.Motion(0, .115f, .277f, -.04f, 30.06, .03, .3f, 1);
            input.Motion(1, -.115f, -.277f, -.04f, 30.06, .03, .3f, 1);
            input.Motion(0, .115f, .277f, .04f, 30.08, .05, .3f, 1);
            input.Motion(1, -.115f, -.277f, .04f, 30.08, .05, .3f, 1);
            input.Advance(.06);
            Assert.AreEqual(2, retry.PerfectCount);
            Assert.AreEqual(2, retry.Combo);
            Assert.AreEqual(1000000, retry.Score);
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
