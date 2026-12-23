using System;
using System.Numerics;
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

        [TestCase(TapMode.Hit)]
        [TestCase(TapMode.Trigger)]
        [TestCase(TapMode.TriggerOrHit)]
        public void BothRingsHitAllEightLanesWithoutDoubleCounting(TapMode mode)
        {
            for (int lane = 0; lane < 8; lane++)
            {
                float angle = (lane + .5f) * (float)Math.PI / 4;
                float x = (float)Math.Sin(angle), y = (float)Math.Cos(angle);
                var game = new TapSession(new[] { new TapNote(lane, 1), new TapNote(lane, 1.04) }, .045, .11);
                input.Reset(game, mode);
                const float dot = CabinetSize.DotRadius, cap = CabinetSize.ButtonRadius;
                input.Motion(0, x * cap, y * cap, -.06f, 10.98, .98, dot, 1);
                input.Trigger(0, true, x * cap, y * cap, 0, 11, 1, dot, 1);
                input.Motion(0, x * cap, y * cap, 0, 11.01, 1.01, dot, 1);
                Assert.AreEqual(1 << lane, input.ButtonsDown);
                input.Advance(1.03);
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
                input.Motion(0, x * dot, y * dot, 0, 11.04, 1.04, dot, 1);
                Assert.AreEqual(0, input.ButtonsDown);
                input.Advance(1.06);
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
                input.Trigger(0, false, x * dot, y * dot, -.04f, 11.07, 1.07, dot, 1);
                input.Motion(0, x * dot, y * dot, -.04f, 11.07, 1.07, dot, 1);
                input.Trigger(0, true, x * dot, y * dot, 0, 11.08, 1.08, dot, 1);
                input.Motion(0, x * dot, y * dot, 0, 11.08, 1.08, dot, 1);
                input.Advance(1.10);
                Assert.AreEqual(2, game.PerfectCount);
            }
        }

        readonly Vector4[] pads = new Vector4[StrikeInput.JointCount];

        [SetUp]
        public void ClearPads()
        {
            Array.Clear(pads, 0, pads.Length);
            input.TapDistance = 0;
        }

        static Vector4 Pad(TapNote note, float depth, float progress = 0) =>
            new Vector4(note.Point(progress) * CabinetSize.DotRadius, depth, .014f);

        void Frame(double time)
        {
            input.HandMotion(0, pads, 10 + time, time, CabinetSize.DotRadius, 1);
            input.Advance(time);
        }

        [Test]
        public void AnyJointCanPressABezelButtonWithoutAnIndexTip()
        {
            for (int i = 0; i < pads.Length; ++i)
            {
                var note = new TapNote(i % 8, 1);
                var session = new TapSession(new[] { note }, .045, .11);
                input.Reset(session, TapMode.Trigger);
                pads[i] = new Vector4(note.Point(0) * CabinetSize.ButtonRadius, -.06f, .014f);
                Frame(.98);
                pads[i].Z = -.023f;
                Frame(1);
                Assert.AreEqual(1.85f, input.Velocity(0).Final.Z, .001);
                Frame(1.02);
                Assert.AreEqual(1 << note.Zone, input.ButtonsDown);
                Assert.AreEqual(1, session.PerfectCount);
                pads[i] = default;
                Frame(1.04);
                Assert.AreEqual(0, input.ButtonsDown);
            }
        }

        [Test]
        public void FlatHandPressesAdjacentLanesOnlyOnceUntilLift()
        {
            var a = new TapNote(0, 1);
            var b = new TapNote(1, 1);
            var session = new TapSession(new[] { a, b, new TapNote(0, 1.08) }, .045, .11);
            input.Reset(session);
            Vector4 Inner(TapNote note, float z) => new Vector4(note.Point(0) * .12f, z, .014f);
            pads[0] = pads[10] = pads[15] = Inner(a, -.06f);
            pads[25] = Inner(b, -.06f);
            Frame(.98);
            pads[0] = pads[10] = Inner(a, 0);
            pads[25] = Inner(b, 0);
            Frame(1);
            pads[15] = Inner(a, 0);
            Frame(1.02);
            Frame(1.05);
            Assert.AreEqual(2, session.PerfectCount);
            Assert.AreEqual(Judgment.Pending, session.GetJudgment(2));
            pads[0] = pads[10] = pads[15] = Inner(a, -.05f);
            Frame(1.06);
            pads[15] = Inner(a, 0);
            Frame(1.08);
            Frame(1.1);
            Assert.AreEqual(3, session.PerfectCount);
        }

        [TestCase(NoteKind.Hold, 0)]
        [TestCase(NoteKind.TouchHold, 24)]
        public void HoldTransfersToPalmDespiteOtherFingersOnGlass(NoteKind kind, int lane)
        {
            var note = new TapNote(lane, 1, kind, .6);
            var session = new TapSession(new[] { note }, .045, .11);
            input.Reset(session);
            pads[15] = Pad(note, -.05f);
            Frame(.98);
            for (int i = 0; i <= 32; ++i)
            {
                pads[15] = i < 7 ? Pad(note, 0) : default;
                pads[0] = i >= 6 ? Pad(note, .28f) : default;
                pads[10] = Pad(new TapNote(4, 1), i < 4 ? -.09f : .04f);
                Frame(1 + i * .02);
            }
            Assert.AreEqual(1, session.PerfectCount);
        }

        [Test]
        public void SlideFollowsAnotherFingerWhenPalmPassesBehindGlass()
        {
            var note = new TapNote(1, 1, NoteKind.Slide, .6, 5, .4);
            var session = new TapSession(new[] { note }, .045, .11);
            input.Reset(session);
            pads[5] = Pad(note, -.05f);
            Frame(.98);
            for (int i = 0; i <= 51; ++i)
            {
                float t = Math.Clamp((i - 20) / 30f, 0, 1);
                pads[5] = Pad(note, 0);
                pads[0] = Pad(note, i < 10 ? -.05f : .29f, t);
                if (i >= 34) { pads[25] = pads[0]; pads[0] = default; }
                Frame(1 + i * .02);
            }
            Assert.AreEqual(1, session.PerfectCount);
        }

        [TestCase(true, Judgment.Perfect)]
        [TestCase(false, Judgment.Miss)]
        public void FingerHoldAllowsFollowThroughAndBriefOcclusion(bool returnHand, Judgment expected)
        {
            var game = new TapSession(new[] { new TapNote(0, 1, NoteKind.Hold, .5) }, .045, .11);
            input.Reset(game, TapMode.Trigger);
            for (int frame = -1; frame <= 26; ++frame)
            {
                double t = 1 + frame * .02;
                if (frame >= 7 && (frame < 11 || !returnHand)) input.LostTracking(0);
                else
                {
                    input.SetFingertip(0, true);
                    input.Motion(0, .05f, .12f, frame < 0 ? -.05f : frame == 0 ? -.01f : .13f, 10 + t, t, .23f, 1);
                }
                input.Advance(t);
            }
            Assert.AreEqual(expected, game.GetJudgment(0));
        }

        [TestCase(true, -.024f)]
        [TestCase(false, -.010f)]
        public void BezelStrikeStopsAtTheRaisedFace(bool finger, float depth)
        {
            var note = new TapNote(0, 1);
            var point = note.Point(0) * CabinetSize.ButtonRadius;
            var game = new TapSession(new[] { note }, .045, .11);
            input.Reset(game);
            input.SetFingertip(0, finger);
            input.Motion(0, point.X, point.Y, -.06f, 10.98, .98, CabinetSize.DotRadius, 1);
            input.Motion(0, point.X, point.Y, depth, 11, 1, CabinetSize.DotRadius, 1);
            input.Advance(1.03);
            Assert.AreEqual(1, input.ButtonsDown);
            Assert.AreEqual(1, game.PerfectCount);
        }

        [Test]
        public void BezelHoldsAndGapsRespectTheButtonShape()
        {
            var note = new TapNote(1, 1, NoteKind.Hold, .2);
            var point = note.Point(0) * (CabinetSize.ButtonRadius / CabinetSize.DotRadius);
            var game = new TapSession(new[] { note }, .045, .11);
            input.Reset(game);
            input.Pointer(point.Length(), 0, true, .97);
            input.Pointer(0, 0, false, .98);
            input.Advance(1);
            Assert.IsFalse(game.Started(0));
            input.Pointer(point.X, point.Y, true, 1);
            for (int i = 1; i <= 4; i++) input.Advance(1 + i * .05);
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(2, input.ButtonsDown);
            input.Pointer(0, 0, false, 1.21);
            Assert.AreEqual(0, input.ButtonsDown);
        }

        [TestCase(TapMode.Hit, false)]
        [TestCase(TapMode.Trigger, false)]
        [TestCase(TapMode.TriggerOrHit, false)]
        [TestCase(TapMode.Trigger, true)]
        public void ReestablishContactAfterPauseWithoutHittingAnotherHead(TapMode mode, bool finger)
        {
            var game = new TapSession(new[] { new TapNote(0, 1, NoteKind.Hold, .2), new TapNote(0, 1.1) }, .045, .11);
            input.Reset(game, mode);
            input.SetFingertip(0, finger);
            Move(22.5f, -.05f, .96);
            Click(true, 1);
            Move(22.5f, 0, 1);
            input.Advance(1.05);
            Assert.IsTrue(game.Started(0));
            input.Pause();
            Click(true, 1.1);
            Move(22.5f, -.05f, 1.08);
            Move(22.5f, 0, 1.1);
            input.Advance(40);
            input.Resume(false);
            float z = !finger && mode == TapMode.Trigger ? -.43f : 0;
            input.RestoreHand(0, finger, !finger, .115f, .277f, z, 50, .3f, 1, 1.05);
            input.Motion(0, .115f, .277f, z, 50.01, 1.06, .3f, 1);
            input.Advance(1.1);
            input.Advance(1.15);
            input.Advance(1.2);
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
        }

        [Test]
        public void ResumeClickCannotHitATouchNote()
        {
            var game = new TapSession(new[] { new TapNote(24, 1, NoteKind.Touch) }, .045, .11);
            input.Reset(game);
            input.Pause();
            input.Pointer(0, 0, true, 1);
            input.Resume(true);
            input.Pointer(0, 0, true, 1);
            input.Advance(1.02);
            Assert.AreEqual(0, game.Score);
            input.Pointer(0, 0, false, 1.02);
            input.Pointer(0, 0, true, 1.03);
            input.Advance(1.05);
            Assert.AreEqual(1000000, game.Score);
        }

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

        [TestCase(TapMode.Hit)]
        [TestCase(TapMode.Trigger)]
        [TestCase(TapMode.TriggerOrHit)]
        public void ContinuousSwipeHitsTwoTouchesBetweenSamples(TapMode mode)
        {
            // Pass through the center and B1 without sampling inside either circle.
            var game = new TapSession(new[] { new TapNote(24, 1, NoteKind.Touch),
                new TapNote(16, 1.02, NoteKind.Touch) }, .045, .11);
            input.Reset(game, mode);
            var ray = new TapNote(0, 1).Point(0) * CabinetSize.DotRadius;
            void Sample(float distance, float depth, double t)
            {
                var p = ray * distance;
                input.Motion(0, p.X, p.Y, depth, t, t, CabinetSize.DotRadius, 1);
            }
            Sample(-.23f, -.06f, .96);
            input.Trigger(0, true, -.23f * ray.X, -.23f * ray.Y, -.06f, .98, .98, CabinetSize.DotRadius, 1);
            Sample(-.23f, 0, .99);
            Sample(.68f, 0, 1.03);
            input.Advance(1.06);
            Assert.AreEqual(2, game.PerfectCount);
            Assert.AreEqual(2, game.Row(NoteKind.Touch).Critical);
        }

        [Test]
        public void PalmCanSwipeThroughCenterAndBackWithoutLifting()
        {
            var game = new TapSession(new[] { new TapNote(24, 1, NoteKind.Touch),
                new TapNote(24, 1.04, NoteKind.Touch), new TapNote(24, 1.1, NoteKind.Touch) }, .045, .11);
            input.Reset(game);
            pads[0] = pads[10] = new Vector4(-.055f, 0, -.06f, .014f);
            Frame(.96);
            pads[0].Z = pads[10].Z = 0;
            Frame(.98);
            pads[0].X = pads[10].X = .055f;
            Frame(1.02);
            pads[0].X = pads[10].X = -.055f;
            Frame(1.06);
            Frame(1.1);
            Assert.AreEqual(2, game.PerfectCount);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(2));
        }

        [Test]
        public void SlidingFromInnerGlassToDotHitsWithinSameLane()
        {
            var tap = new TapNote(3, 1);
            var game = new TapSession(new[] { tap, new TapNote(3, 1.06) }, .045, .11);
            input.Reset(game);
            pads[0] = new Vector4(tap.Point(0) * .12f, -.06f, .014f);
            Frame(.78);
            pads[0].Z = 0;
            Frame(.8);
            for (int i = 1; i <= 5; ++i)
            {
                pads[0] = new Vector4(tap.Point(0) * (.12f + i * .012f), 0, .014f);
                Frame(.8 + .04 * i);
            }
            Frame(1.04);
            Frame(1.08);
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
        }

        [Test]
        public void HeldPointerCanSlideToNewLaneAndAcrossTouch()
        {
            var first = new TapNote(0, 1);
            var next = new TapNote(1, 1.05);
            var game = new TapSession(new[] { first, next, new TapNote(24, 1.12, NoteKind.Touch) }, .045, .11);
            input.Reset(game);
            void Drag(Vector2 p, double t) => input.Pointer(p.X, p.Y, true, t);
            Drag(first.Point(0), 1);
            Drag(next.Point(0), 1.05);
            Drag(next.Point(0) * .25f, 1.1);
            Drag(next.Point(0) * -.25f, 1.14);
            input.Advance(1.18);
            Assert.AreEqual(3, game.PerfectCount);
        }

        [Test]
        public void NoTouchAcrossReleaseTrackingGapOrStationaryContact()
        {
            var game = new TapSession(new[] { new TapNote(24, 1, NoteKind.Touch),
                new TapNote(24, 1.2, NoteKind.Touch) }, .045, .11);
            input.Reset(game);
            input.Pointer(-.3f, 0, true, .9);
            input.Pointer(.3f, 0, true, 1);
            input.Pointer(.3f, 0, false, 1.01);
            input.Pointer(-.3f, 0, true, 1.02);
            input.Pointer(0, 0, true, 1.03);
            for (int i = 1; i <= 25; ++i)
            {
                input.Pointer(0, 0, true, 1.03 + i * .01);
                input.Advance(1.03 + i * .01);
            }
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
        }

        [Test]
        public void EveryTouchTargetHasItsOwnGlassZone()
        {
            for (int zone = 8; zone < 48; ++zone)
            {
                var center = new TapNote(zone, 1, NoteKind.Touch).Point(0);
                Assert.AreEqual(zone / 8 == 3 ? 24 : zone, CabinetSize.TouchZone(center));
            }
            Assert.AreEqual(-1, CabinetSize.TouchZone(new Vector2(0, CabinetSize.ButtonRadius / CabinetSize.DotRadius)));
        }

        [TestCase(TapMode.Hit, false, 1)]
        [TestCase(TapMode.TriggerOrHit, false, -1)]
        [TestCase(TapMode.Hit, true, -1)]
        [TestCase(TapMode.Trigger, false, 1)]
        public void SwipeOverRaisedButtonsThroughRecessedGaps(TapMode mode, bool finger, int direction)
        {
            var notes = new TapNote[9];
            for (int i = 0; i < notes.Length; ++i)
                notes[i] = new TapNote((8 + direction * i) % 8, 1 + i * .10);
            var game = new TapSession(notes, .045, .11);
            input.Reset(game, mode);
            input.SetFingertip(0, finger);
            const float radius = CabinetSize.DotRadius;
            void FrameAt(float angle, float depth, double seconds)
            {
                double a = angle * Math.PI / 180;
                float x = CabinetSize.ButtonRadius * (float)Math.Sin(a);
                float y = CabinetSize.ButtonRadius * (float)Math.Cos(a);
                if (mode == TapMode.Trigger)
                    input.Trigger(0, true, x, y, -.4f, seconds, seconds, radius, 1);
                input.Motion(0, x, y, depth, seconds, seconds, radius, 1);
                input.Advance(seconds);
            }
            if (mode != TapMode.Trigger) FrameAt(22.5f, -.08f, .98);
            FrameAt(22.5f, -.010f, 1);
            for (int i = 1; i <= 80; ++i)
            {
                // Let the tip drift 7 mm off the cap as it passes the seam.
                FrameAt(22.5f + direction * 4.5f * i, (finger ? -.014f : 0) - .017f, 1 + .01 * i);
                if (i % 10 == 5) Assert.AreEqual(0, input.ButtonsDown);
            }
            input.Advance(1.84);
            Assert.AreEqual(9, game.PerfectCount);
        }

        [Test]
        public void FastSwipeCanCrossAButtonEntirelyBetweenSamples()
        {
            var game = new TapSession(new[] { new TapNote(0, 1), new TapNote(0, 1.04) }, .045, .11);
            input.Reset(game);
            float r = CabinetSize.ButtonRadius / CabinetSize.DotRadius;
            input.Pointer(0, r, true, .98);
            input.Pointer(.7071f * r, .7071f * r, true, 1.02);
            input.Advance(1.05);
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(0, input.ButtonsDown);
        }

        [TestCase(false, 0f, 0)]
        [TestCase(false, .05f, 1)]
        [TestCase(true, .05f, 0)]
        public void TapDistanceOnlyOffsetsControllers(bool finger, float distance, int expected)
        {
            var game = new TapSession(new[] { new TapNote(0, 1) }, .045, .11);
            input.Reset(game, TapMode.TriggerOrHit);
            input.TapDistance = distance;
            input.SetFingertip(0, finger);
            Move(22.5f, -.10f, .98);
            Move(22.5f, -.049f, 1);
            input.Advance(1.04);
            Assert.AreEqual(expected, game.PerfectCount);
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
        [TestCase(TapMode.TriggerOrHit, false, true, 1)]
        [TestCase(TapMode.TriggerOrHit, true, false, 1)]
        [TestCase(TapMode.TriggerOrHit, true, true, 1)]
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
        [TestCase(TapMode.TriggerOrHit, 1)]
        [TestCase(TapMode.TriggerOrHit, -1)]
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
        public void ClickDuringPhysicalContactOnlyScoresOnce()
        {
            var game = new TapSession(new[] { new TapNote(0, 1), new TapNote(0, 1.02) }, .045, .11);
            input.Reset(game, TapMode.TriggerOrHit);
            Move(22.5f, -.04f, .98);
            Move(22.5f, .01f, 1);
            Click(true, 1.01);
            Click(false, 1.02);
            Click(true, 1.03);
            input.Advance(1.1);
            Assert.AreEqual(1, game.PerfectCount);
        }

        [TestCase(TapMode.Trigger)]
        [TestCase(TapMode.TriggerOrHit)]
        [TestCase(TapMode.Hit)]
        public void FingertipUsesContactAndKeepsControllerSetting(TapMode mode)
        {
            var game = new TapSession(new[] { new TapNote(0, 1), new TapNote(0, 1.4) }, .045, .11);
            input.Reset(game, mode);
            int pulses = 0;
            game.Feedback += (note, t, result, controller, paired) => { if (controller >= 0) pulses++; };
            input.SetFingertip(0, true);
            Move(22.5f, -.04f, .98);
            Move(22.5f, 0, 1);
            input.SetFingertip(0, false);
            input.Advance(1.04);
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(0, pulses);
            Assert.AreEqual(mode, input.Mode);
            Move(22.5f, -.04f, 1.38);
            Click(true, 1.395);
            Move(22.5f, 0, 1.4);
            input.Advance(1.44);
            Assert.AreEqual(2, game.PerfectCount);
            Assert.AreEqual(1, pulses);
        }

        [Test]
        public void BareFingerHitsAndHoldsInsideEveryGlassLane()
        {
            const float radius = CabinetSize.DotRadius;
            for (int lane = 0; lane < 8; ++lane)
            {
                float angle = CabinetSize.LaneDegrees(lane) * (float)Math.PI / 180;
                float x = .12f * (float)Math.Sin(angle), y = .12f * (float)Math.Cos(angle);
                var game = new TapSession(new[] { new TapNote(lane, 1, NoteKind.Hold, .2) }, .045, .11);
                input.Reset(game, TapMode.Trigger);
                input.SetFingertip(0, true);
                for (int i = -1; i <= 22; ++i)
                {
                    double t = 1 + i * .01;
                    input.Motion(0, x, y, i < 0 ? -.04f : -.006f, 10 + t, t, radius, 1);
                    input.Advance(t);
                }
                Assert.AreEqual(1, game.PerfectCount);
                Assert.AreEqual(0, input.ButtonsDown);
            }
        }

        [Test]
        public void BareFingerContactInCenterDoesNotStrikeALane()
        {
            var game = new TapSession(new[] { new TapNote(0, 1) }, .045, .11);
            input.Reset(game);
            input.SetFingertip(0, true);
            input.Motion(0, .01f, .03f, -.05f, 10.98, .98, CabinetSize.DotRadius, 1);
            input.Motion(0, .01f, .03f, 0, 11, 1, CabinetSize.DotRadius, 1);
            input.Advance(1.04);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(0));
        }

        [Test]
        public void ReacquiredFingerMustWithdrawBeforeAnotherHit()
        {
            var game = new TapSession(new[] { new TapNote(0, 1) }, .045, .11);
            input.Reset(game);
            input.SetFingertip(0, true);
            Move(22.5f, -.04f, .98);
            input.LostTracking(0);
            input.SetFingertip(0, true);
            Move(22.5f, .01f, 1);
            input.Advance(1.02);
            Assert.IsFalse(game.Complete);
            Move(22.5f, -.04f, 1.024);
            Move(22.5f, 0, 1.04);
            input.Advance(1.06);
            Assert.AreEqual(1, game.PerfectCount);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TwoHandedTouchAndSlideOnlyPulsePhysicalControllers(bool fingers)
        {
            var slide = new TapNote(0, 1, NoteKind.Slide, .4, 2, .5, SlideShape.Clockwise);
            var touch = new TapNote(24, 1, NoteKind.TouchHold, .2);
            var game = new TapSession(new[] { slide, touch }, .045, .11);
            input.Reset(game, fingers ? TapMode.Trigger : TapMode.Hit);
            var pulses = new int[2];
            game.Feedback += (note, progress, result, controller, paired) =>
            {
                if (controller < 0) return;
                Assert.AreEqual(note.Kind == NoteKind.Slide ? 0 : 1, controller);
                var pulse = HitPulse.For(note.Kind, result);
                Assert.AreEqual(progress == 0 ? .25f : .42f, pulse.amplitude);
                Assert.Greater(pulse.duration, 0);
                pulses[controller]++;
            };
            input.SetFingertip(0, fingers);
            input.SetFingertip(1, fingers);
            for (int i = -2; i <= 92; i++)
            {
                double time = 1 + i * .01;
                float z = i < 0 ? -.04f : 0;
                var point = slide.Point(Math.Clamp((i - 50) / 40f, 0, 1));
                input.Motion(0, point.X * .3f, point.Y * .3f, z, 10 + time, time, .3f, 1);
                input.Motion(1, 0, 0, z, 10 + time, time, .3f, 1);
                input.Advance(time);
            }
            Assert.AreEqual(2, game.PerfectCount);
            Assert.AreEqual(fingers ? 0 : 2, pulses[0]);
            Assert.AreEqual(fingers ? 0 : 2, pulses[1]);
        }

        [Test]
        public void KeyboardAndPointerHaveNoHapticDestination()
        {
            var game = new TapSession(new[] { new TapNote(0, 1), new TapNote(24, 1, NoteKind.Touch) }, .045, .11);
            input.Reset(game);
            int impacts = 0;
            game.Feedback += (note, progress, result, controller, paired) =>
            {
                Assert.AreEqual(-1, controller);
                impacts++;
            };
            input.PreviewTap(0, 1);
            input.Pointer(0, 0, true, 1);
            Assert.AreEqual(1UL << 24, input.GlassZones);
            input.Pointer(0, 0, false, 1.01);
            Assert.AreEqual(0UL, input.GlassZones);
            input.Advance(1.03);
            Assert.AreEqual(2, impacts);
            Assert.AreEqual(2, game.PerfectCount);
        }

        [Test]
        public void BreakIsStrongerAndMissIsSilent()
        {
            var normal = HitPulse.For(NoteKind.Tap, Judgment.Perfect);
            var heavy = HitPulse.For(NoteKind.Break, Judgment.Perfect);
            Assert.Greater(heavy.amplitude, normal.amplitude);
            Assert.Greater(heavy.duration, normal.duration);
            Assert.AreEqual(0, HitPulse.For(NoteKind.Break, Judgment.Miss).amplitude);
        }

        [TestCase(TapMode.Hit)]
        [TestCase(TapMode.Trigger)]
        [TestCase(TapMode.TriggerOrHit)]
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
