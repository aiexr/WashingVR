using System;
using NUnit.Framework;
using WashingVR.Core;
using WashingVR.Gameplay;

namespace WashingVR.Tests
{
    public sealed class TapModeTests
    {
        readonly StrikeInput input = new StrikeInput();

        void Move(float degrees, float depth, double time)
        {
            double a = degrees * Math.PI / 180;
            input.Motion(0, .3f * (float)Math.Sin(a), .3f * (float)Math.Cos(a), depth, 10 + time, time, .3f, 1);
        }

        void Click(bool down, double time, int hand = 0) =>
            input.Trigger(hand, down, .115f, .277f, -.43f, 10 + time, time, .3f, 1);

        [TestCase(TapMode.Trigger)]
        [TestCase(TapMode.Hit)]
        public void UnevenIntervalsGiveSignedEndpointVelocities(TapMode mode)
        {
            input.Reset(new TapSession(new[] { new TapNote(0, 1) }, .045, .11), mode);
            if (mode == TapMode.Trigger) Click(true, 1);
            float start = mode == TapMode.Trigger ? -.43f : -.04f;
            // v(t) = (1, -2, 1 + 40t)
            foreach (float t in new[] { 0f, .01f, .03f })
                input.Motion(0, .115f + t, .277f - 2 * t, start + t + 20 * t * t, 11 + t, 1 + t, .3f, 1);
            var v = input.Velocity(0);
            Assert.IsTrue(v.HasVelocity);
            Assert.AreEqual(1, v.Initial.Z, .001);
            Assert.AreEqual(2.2, v.Final.Z, .001);
            Assert.AreEqual(-2, v.Final.Y, .001);
            Assert.AreEqual(Math.Sqrt(6), v.Initial.Length(), .001);
            Assert.IsFalse(input.Velocity(1).HasVelocity);
            input.LostTracking(0);
            Assert.IsFalse(input.Velocity(0).HasVelocity);
        }

        [Test]
        public void LiftPreservesVelocityAndNextStrokeStartsFresh()
        {
            input.Reset(new TapSession(new[] { new TapNote(0, 1) }, .045, .11));
            Move(22.5f, -.09f, .94);
            Move(22.5f, -.06f, .96);
            Move(22.5f, -.03f, .98);
            Move(22.5f, 0, 1);
            Move(22.5f, -.04f, 1.02);
            Assert.AreEqual(1.5, input.Velocity(0).Final.Z, .001);
            Move(22.5f, 0, 1.03);
            Assert.AreEqual(4, input.Velocity(0).Initial.Z, .001);
        }

        [Test]
        public void SlideCanStartInsideTheRing()
        {
            var game = new TapSession(new[] { new TapNote(0, 1) }, .045, .11);
            input.Reset(game);
            input.Motion(0, 0, 0, -.04f, 10.96, .96, .3f, 1);
            input.Motion(0, 0, 0, .01f, 10.98, .98, .3f, 1);
            Move(22.5f, .01f, 1);
            input.Advance(1.1);
            Assert.AreEqual(1, game.PerfectCount);
        }

        [Test]
        public void HeldTriggerDoesNotRepeatAfterSampleGap()
        {
            var game = new TapSession(new[] { new TapNote(0, 1), new TapNote(0, 1.2) }, .045, .11);
            input.Reset(game, TapMode.Trigger);
            Click(true, 1);
            Move(22.5f, -.43f, 1.19);
            Move(22.5f, -.43f, 1.2);
            input.Advance(1.3);
            Assert.AreEqual(1, game.PerfectCount);
        }

        [TestCase(TapMode.Hit, false, true, 1)]
        [TestCase(TapMode.Hit, true, false, 0)]
        [TestCase(TapMode.Trigger, false, true, 0)]
        [TestCase(TapMode.Trigger, true, false, 1)]
        [TestCase(TapMode.TriggerAndHit, false, true, 0)]
        [TestCase(TapMode.TriggerAndHit, true, false, 0)]
        [TestCase(TapMode.TriggerAndHit, true, true, 1)]
        public void ControlsAreIndependent(TapMode mode, bool click, bool hit, int expected)
        {
            var game = new TapSession(new[] { new TapNote(0, 1), new TapNote(0, 1.02) }, .045, .11);
            input.Reset(game, mode);
            Move(22.5f, -.40f, .9);
            if (hit) Move(22.5f, -.04f, .98);
            if (click) Click(true, .99);
            Move(22.5f, hit ? .01f : -.40f, 1);
            input.Advance(1.1);
            Assert.AreEqual(expected, game.PerfectCount);
        }

        [TestCase(TapMode.Hit, 1)]
        [TestCase(TapMode.Trigger, -1)]
        [TestCase(TapMode.TriggerAndHit, 1)]
        [TestCase(TapMode.TriggerAndHit, -1)]
        public void OneContinuousRotationIncludesTheSeam(TapMode mode, int direction)
        {
            var notes = new TapNote[9];
            for (int i = 0; i < notes.Length; i++)
                notes[i] = new TapNote((8 + direction * i) % 8, 1 + .05 * i);
            var game = new TapSession(notes, .045, .11);
            input.Reset(game, mode);
            Move(22.5f, -.04f, .98);
            Click(true, .99);
            for (int i = 0; i < notes.Length; i++)
                Move(22.5f + direction * 45 * i, mode == TapMode.Trigger ? -.43f : .01f, 1 + .05 * i);
            input.Advance(1.5);
            Assert.AreEqual(9, game.PerfectCount);
        }

        [Test]
        public void ClickAfterContactRequiresTheSameHandAndOnlyScoresOnce()
        {
            var game = new TapSession(new[] { new TapNote(0, 1), new TapNote(0, 1.02) }, .045, .11);
            input.Reset(game, TapMode.TriggerAndHit);
            Move(22.5f, -.04f, .98);
            Move(22.5f, .01f, 1);
            Click(true, 1, 1);
            Click(true, 1.01);
            Click(false, 1.02);
            Click(true, 1.03);
            input.Advance(1.1);
            Assert.AreEqual(1, game.PerfectCount);
        }

        [TestCase(TapMode.Hit)]
        [TestCase(TapMode.Trigger)]
        [TestCase(TapMode.TriggerAndHit)]
        public void NoRepeatedHitFromRestJitterOrTrackingLoss(TapMode mode)
        {
            var game = new TapSession(new[] { new TapNote(0, 1), new TapNote(0, 1.02), new TapNote(1, 1.03) }, .045, .11);
            input.Reset(game, mode);
            Move(22.5f, -.04f, .98);
            Click(true, .99);
            Move(22.5f, .01f, 1);
            Move(22.5f, .01f, 1.01);
            Move(46, .01f, 1.02);
            input.LostTracking(0);
            Move(67.5f, .01f, 1.03);
            input.Advance(1.1);
            Assert.AreEqual(1, game.PerfectCount);
        }
    }
}
