using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using WashingVR.ChartImport;
using WashingVR.Core;
using WashingVR.Gameplay;

namespace WashingVR.Tests
{
    public sealed class TrackTests
    {
        [Test]
        public void DotAndButtonCentersShareEachLaneAtFixedPhysicalDistances()
        {
            Assert.AreEqual(.26, CabinetSize.MenuRadius * CabinetSize.GlassUnits, .00001);
            Assert.AreEqual(.35, CabinetSize.FrameScale * CabinetSize.RimUnits, .00001);
            for (int lane = 0; lane < 8; lane++)
            {
                var dot = new TapNote(lane, 1).Point(0) * CabinetSize.DotRadius;
                double a = ZoneCrossing.CenterDegrees(lane) * Math.PI / 180;
                var button = new Vector2((float)Math.Sin(a), (float)Math.Cos(a)) * CabinetSize.ButtonRadius;
                Assert.AreEqual(.235, dot.Length(), .00001);
                Assert.AreEqual(.305, button.Length(), .00001);
                Assert.AreEqual(.070, Vector2.Distance(dot, button), .00001);
                Assert.AreEqual(lane, CabinetSize.ButtonZone(button / CabinetSize.DotRadius));
                Assert.AreEqual(-1, CabinetSize.ButtonZone(dot / CabinetSize.DotRadius));
            }
        }

        [Test]
        public void RingHeadsStartAtTheInnerMarkersAndReachTheDotTogether()
        {
            for (int zone = 0; zone < 8; zone++)
            {
                foreach (var note in new[] { new TapNote(zone, 1), new TapNote(zone, 1, NoteKind.Break),
                    new TapNote(zone, 1, NoteKind.Hold, .5), new TapNote(zone, 1, NoteKind.Slide, .5, (zone + 3) % 8, .5) })
                {
                    var dot = note.Point(0);
                    Assert.AreEqual(dot * .25f, note.ApproachPoint(0));
                    Assert.AreEqual(dot * .625f, note.ApproachPoint(.5f));
                    Assert.AreEqual(dot, note.ApproachPoint(1));
                }
            }
        }

        [Test]
        public void ScreenHeadsStayAtTheirChartPositions()
        {
            var route = new SlideRoute(new[] { new Vector2(.4f, .2f), Vector2.UnitY }, 1);
            foreach (var note in new[] { new TapNote(12, 1, NoteKind.Touch), new TapNote(21, 1, NoteKind.TouchHold, .5),
                new TapNote(17, 1, NoteKind.Slide, .5, 1, .5, route: route) })
            {
                Assert.AreEqual(note.Point(0), note.ApproachPoint(0));
                Assert.AreEqual(note.Point(0), note.ApproachPoint(.5f));
                Assert.AreEqual(note.Point(0), note.ApproachPoint(1));
            }
        }

        [Test]
        public void PauseKeepsPracticeTimingScoreAndQueuedHitsButIgnoresMenuInput()
        {
            var run = new PulsePlayback(new[] { new TapNote(0, 4), new TapNote(1, 5), new TapNote(2, 5) }, 8, false);
            run.Begin(.045, .11, 0, start: 3, speed: .5f);
            var input = run.Input;
            input.PreviewTap(0, 2);
            run.Advance(2.1);
            input.PreviewTap(1, 4);
            input.Pause();
            input.PreviewTap(2, 4);
            Assert.IsNull(run.Advance(60));
            Assert.IsFalse(run.Playing);
            Assert.IsTrue(run.Active);
            Assert.AreEqual(1, input.Session.Combo);
            input.Resume(false);
            run.Advance(4.02);
            Assert.AreEqual(2, input.Session.Combo);
            Assert.AreEqual(Judgment.Pending, input.Session.GetJudgment(2));
            Assert.AreEqual(5, run.SongPosition(4));
            input.PreviewTap(2, 4.03);
            Assert.AreEqual(1000000, run.Advance(10).Score);
        }

        [Test]
        public void PausedRunCanRetryOrExitWithoutAResult()
        {
            var run = new PulsePlayback(new[] { new TapNote(0, 2) }, 4, true);
            run.Begin(.045, .11, 0);
            run.Advance(.3);
            run.Input.Pause();
            Assert.IsNull(run.Advance(60));
            Assert.AreEqual(4, run.BeatsLeft);
            run.Begin(.045, .11, 0);
            Assert.IsTrue(run.Playing);
            Assert.AreEqual(0, run.BeatsLeft);
            run.Input.Pause();
            run.Stop();
            Assert.IsFalse(run.Input.Paused);
            Assert.IsFalse(run.Active);
            Assert.IsNull(run.Advance(60));
        }

        [Test]
        public void CarouselRetargetsWithoutJumpingAcrossLibraryEnds()
        {
            var records = new RecordCarousel(3);
            records.Browse(-1, 0);
            Assert.AreEqual(2, records.Selected);
            Assert.AreEqual(-1, records.Offset(0));
            float previous = records.Offset(.06f);
            records.Browse(-1, .06f);
            Assert.AreEqual(previous - 1, records.Offset(.06f), .00001f);
            previous = records.Offset(.1f);
            records.Browse(1, .1f);
            Assert.AreEqual(previous + 1, records.Offset(.1f), .00001f);
            Assert.AreEqual(2, records.Selected);
            Assert.AreEqual(0, records.Index(1));
            Assert.AreEqual(0, records.Offset(.37f));
            records.Browse(1, .4f);
            records.Settle();
            Assert.AreEqual(0, records.Offset(.4f));
            Assert.AreEqual(0, records.Selected);
        }

        [Test]
        public void JacketsStayBetweenArrowsAndCenterIsLargest()
        {
            Assert.AreEqual(316, RecordCarousel.Pose(0).size);
            Assert.AreEqual(216, RecordCarousel.Pose(1).size);
            Assert.AreEqual(0, RecordCarousel.Pose(2).size);
            for (int i = -200; i <= 200; i++)
            {
                var pose = RecordCarousel.Pose(i / 100f);
                Assert.LessOrEqual(Math.Abs(pose.x) + pose.size / 2, 458);
                Assert.LessOrEqual(pose.size, 316);
            }
        }

        [Test]
        public void FeedbackSeparatesSimultaneousContactsAndScoresOnlyOnCompletion()
        {
            var a = new TapNote(24, 1, NoteKind.TouchHold, .1);
            var b = new TapNote(0, 1, NoteKind.Slide, .1, 5, .5);
            var session = new TapSession(new[] { a, b }, .045, .11);
            var events = new System.Collections.Generic.List<(Vector2, NoteKind, Judgment)>();
            session.Feedback += (note, t, result, hand, paired) =>
            {
                Assert.IsTrue(paired);
                events.Add((note.Point(t), note.Kind, result));
            };
            session.Hit(a.Zone, 1, 0);
            session.Hit(b.Zone, 1, 1);
            Assert.AreEqual(0, session.Score);
            session.Follow(0, a.Point(0), true, 1.05);
            session.Follow(0, a.Point(0), true, 1.1);
            session.Follow(1, b.Point(.5f), true, 1.55);
            session.Follow(1, b.Point(1), true, 1.6);
            session.Advance(2);
            Assert.AreEqual(1000000, session.Score);
            Assert.AreEqual(4, events.Count);
            Assert.AreEqual((a.Point(0), a.Kind, Judgment.Pending), events[0]);
            Assert.AreEqual((b.Point(0), b.Kind, Judgment.Pending), events[1]);
            Assert.AreEqual((a.Point(1), a.Kind, Judgment.Perfect), events[2]);
            Assert.AreEqual((b.Point(1), b.Kind, Judgment.Perfect), events[3]);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MissFeedbackUsesDroppedPositionOrUnplayedHead(bool follow)
        {
            var note = new TapNote(2, 1, NoteKind.Slide, .4, 6, .5);
            var other = new TapNote(1, 2, NoteKind.Break);
            var session = new TapSession(new[] { note, other }, .045, .11);
            var misses = new System.Collections.Generic.List<Vector2>();
            session.Feedback += (n, t, result, hand, paired) =>
            {
                Assert.IsFalse(paired);
                if (result == Judgment.Miss) misses.Add(n.Point(t));
            };
            session.Hit(2, 1, 0);
            if (follow)
            {
                session.Follow(0, note.Point(.16f), true, 1.55);
                session.Follow(0, note.Point(1f / 3), true, 1.6);
            }
            float progress = session.SlideProgress(0);
            Assert.AreEqual(follow, progress > 0);
            session.Advance(1.6);
            session.Advance(3);
            Assert.AreEqual(2, misses.Count);
            Assert.AreEqual(note.Point(progress), misses[0]);
            Assert.AreEqual(other.Point(0), misses[1]);
        }

        [Test]
        public void FastSwipeCanLeadTheStarAndResumeAfterALift()
        {
            var note = new TapNote(1, 1, NoteKind.Slide, .65, 5, .4);
            var session = new TapSession(new[] { note }, .045, .11);
            session.Hit(1, 1, 0);
            session.Follow(0, note.Point(.25f), true, 1.10);
            Assert.AreEqual(0, session.SlideProgress(0), "Too early in the wait");
            for (int i = 0; i <= 12; ++i)
                session.Follow(0, note.Point(i / 12f) + new Vector2(.04f, .05f), i != 6, 1.35 + .025 * i);
            Assert.AreEqual(1, session.SlideProgress(0));
            Assert.AreEqual(Judgment.Pending, session.GetJudgment(0));
            session.Advance(2.05);
            Assert.AreEqual(Judgment.Perfect, session.GetJudgment(0));
        }

        [Test]
        public void SlideCanRecoverOneMissingRegionButStillNeedsTheEnd()
        {
            var note = new TapNote(1, 1, NoteKind.Slide, .6, 5, .4);
            var session = new TapSession(new[] { note }, .045, .11);
            session.Hit(1, 1, 0);
            for (int i = 1; i <= 5; ++i)
                session.Follow(0, note.Point(i / 6f), i != 3, 1.4 + i * .1);
            Assert.AreEqual(5f / 6, session.SlideProgress(0));
            session.Advance(2);
            Assert.IsFalse(session.Complete);
            session.Follow(0, note.Point(1), true, 2.08);
            Assert.AreEqual(1, session.PerfectCount);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void EitherEndAloneCannotClearASlide(float t)
        {
            var note = new TapNote(1, 1, NoteKind.Slide, .65, 5, .4);
            var session = new TapSession(new[] { note }, .045, .11);
            session.Hit(1, 1, 0);
            for (int i = 0; i <= 40; ++i)
                session.Follow(0, note.Point(t), true, 1.4 + i * .025);
            Assert.AreEqual(Judgment.Miss, session.GetJudgment(0));
        }

        [TestCase("Drift", 100)]
        [TestCase("Pulse", 120)]
        [TestCase("Redline", 150)]
        public void IncludedTrack(string name, int bpm)
        {
            string path = "Assets/WashingVR/Resources/WashingVR/" + name;
            using var wav = File.OpenRead(path + ".wav");
            var song = new LocalSong(File.ReadAllText(path + "Chart.txt"), wav);
            Assert.AreEqual(240.0 / bpm, song.Notes[0].Seconds, .0001);
            Assert.AreEqual(2400.0 / bpm, song.Samples.Length / (double)song.Rate, .0001);
            var run = new PulsePlayback(song.Notes, 2400.0 / bpm, true, bpm);
            run.Begin(.045, .11, 0);
            run.Advance(60.0 / bpm);
            Assert.AreEqual(3, run.BeatsLeft);
            if (name == "Drift")
                foreach (NoteKind kind in Enum.GetValues(typeof(NoteKind)))
                    Assert.IsTrue(song.Notes.Any(n => n.Kind == kind), kind.ToString());
        }

        [TestCase(.5f)]
        [TestCase(.85f)]
        [TestCase(1f)]
        [TestCase(1.5f)]
        public void PracticeSeeksWithRealTimeHitWindowsAndRestoresFullChart(float speed)
        {
            var chart = new[] {
                new TapNote(2, 1, NoteKind.Hold, 2), new TapNote(4, 1.999999999), new TapNote(7, 2),
                new TapNote(0, 4)
            };
            var run = new PulsePlayback(chart, 6, false);
            run.Begin(.045, .11, .015, start: 2, speed: speed);
            Assert.AreEqual(3, run.Notes.Length);
            Assert.AreEqual(0, run.Notes[0].Seconds);
            Assert.AreEqual(2.0 / speed, run.Notes[2].Seconds, .00001);
            Assert.AreEqual(4, run.SongPosition(run.Notes[2].Seconds), .00001);
            run.Input.PreviewTap(4, run.Calibrated(.015));
            run.Input.PreviewTap(7, run.Calibrated(.065));
            run.Input.PreviewTap(0, run.Notes[2].Seconds);
            Assert.IsNull(run.Advance(4.0 / speed - .001));
            var result = run.Advance(4.0 / speed);
            Assert.AreEqual(2, result.PerfectCount);
            Assert.AreEqual(1, result.GoodCount);
            Assert.AreEqual(0, result.MissCount);
            Assert.AreEqual(3, result.NoteCount);
            run.Begin(.045, .11, 0);
            Assert.AreSame(chart, run.Notes);
            Assert.AreEqual(4, run.Input.Session.NoteCount);
            Assert.IsNull(run.Advance(5.99));
            Assert.AreEqual(4, run.Advance(6).MissCount);
        }

        [Test]
        public void PracticeKeepsSliderRepeatsAndRescalesHoldAndDelay()
        {
            var route = new SlideRoute(new[] { Vector2.UnitX, Vector2.Zero, Vector2.UnitY }, 2);
            var slide = new TapNote(0, 2, NoteKind.Slide, 2, delay: .5, route: route);
            var run = new PulsePlayback(new[] { slide, new TapNote(3, 6, NoteKind.Hold, 1) }, 8, true);
            run.Begin(.045, .11, 0, start: 1, speed: .5f);
            run.Advance(-.1);
            Assert.AreEqual(0, run.BeatsLeft);
            run.Advance(0);
            Assert.AreEqual(2, run.BeatsLeft);
            Assert.AreEqual(2, run.Notes[0].Seconds);
            Assert.AreEqual(1, run.Notes[0].Delay);
            Assert.AreEqual(4, run.Notes[0].Duration);
            Assert.AreEqual(2, run.Notes[0].Spans);
            Assert.AreEqual(slide.Point(.75f), run.Notes[0].Point(.75f));
            Assert.AreEqual(2, run.Notes[1].Duration);
            run.Begin(.045, .11, 0, start: run.LastStart);
            Assert.AreEqual(1, run.Notes.Length);
            Assert.AreEqual(0, run.Notes[0].Seconds);
        }

        [TestCase(-1, 1f)]
        [TestCase(2.1, 1f)]
        [TestCase(0, 0f)]
        [TestCase(0, 1.51f)]
        public void InvalidPracticeRangeCannotStart(double start, float speed)
        {
            var run = new PulsePlayback(new[] { new TapNote(0, 2) }, 3, false);
            Assert.Throws<ArgumentOutOfRangeException>(() => run.Begin(.045, .11, 0, start: start, speed: speed));
            Assert.IsFalse(run.Active);
        }

        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void DriftCanBePlayedThroughAtHeadsetRefreshRates(int fps)
        {
            var chart = SimaiChart.Parse(File.ReadAllText("Assets/WashingVR/Resources/WashingVR/DriftChart.txt"));
            var playback = new PulsePlayback(chart, 24, true, 100);
            playback.Begin(.045, .11, 0, TapMode.Trigger);
            int next = 0;
            for (int frame = 0; frame <= 24 * fps; ++frame)
            {
                double time = frame / (double)fps;
                while (next < chart.Length && chart[next].Seconds <= time)
                {
                    var note = chart[next++];
                    var pos = note.Point(0);
                    int hand = next % 2;
                    playback.Input.Trigger(hand, true, pos.X * .3f, pos.Y * .3f, -.35f, time, time, .3f, 1);
                }
                for (int i = Math.Max(0, next - 2); i < next; i++)
                {
                    var note = chart[i];
                    int hand = (i + 1) % 2;
                    if (time > note.End + .04)
                        playback.Input.Trigger(hand, false, 0, 0, -.35f, time, time, .3f, 1);
                    else if (note.Duration > 0)
                    {
                        float t = (float)Math.Clamp((time - note.Seconds - note.Delay) / note.Duration, 0, 1);
                        var pos = note.Point(t);
                        playback.Input.Motion(hand, pos.X * .3f, pos.Y * .3f, -.35f, time, time, .3f, 1);
                    }
                }
                var result = playback.Advance(time);
                if (frame == 24 * fps)
                {
                    Assert.IsNotNull(result);
                    for (int i = 0; i < chart.Length; i++)
                        Assert.AreEqual(Judgment.Perfect, result.GetJudgment(i), "Note " + i);
                    Assert.AreEqual(1000000, result.Score);
                }
            }
        }

        [Test]
        public void AstroOffsetAndDifficulty()
        {
            const string text = "&title=Test\n&first=0.48\n&inote_3=\n(120){8}1,2,3-6[4:1],E";
            var chart = AstroLevel.ReadChart(text);
            Assert.AreEqual(.48, chart[0].Seconds);
            Assert.AreEqual(1.98, chart[2].End, .0001);
            Assert.Throws<FormatException>(() => AstroLevel.ReadChart(text + "\n&inote_4=(120)4,E"));
        }

        [Test]
        public void TimingRowsPreserveScore()
        {
            var game = new TapSession(SimaiChart.Parse("(120){4}1,2,3,4,5,6b,E"), .045, .11);
            game.Hit(0, .0225);
            game.Hit(1, .47);
            game.Hit(2, 1.0775);
            game.Hit(3, 1.39);
            game.Hit(5, 2.5);
            var row = game.Row(NoteKind.Tap);
            Assert.AreEqual(1, row.Critical);
            Assert.AreEqual(1, row.Perfect);
            Assert.AreEqual(1, row.Great);
            Assert.AreEqual(1, row.Good);
            Assert.AreEqual(1, row.Miss);
            Assert.AreEqual(2, game.Fast);
            Assert.AreEqual(1, game.Late);
            Assert.AreEqual(4, game.MaxCombo);
            Assert.AreEqual(1, game.Combo);
            Assert.AreEqual(18, row.LostPercent);
            Assert.AreEqual(820000, game.Score);
            Assert.AreEqual("B", game.Rank);
        }

        [TestCase(0, 1000000, 0, 2)]
        [TestCase(.09, 666666, 33.333333, 2)]
        [TestCase(.20, 166666, 83.333333, 1)]
        public void BreakWeightsPointsButCountsOnce(double delay, int score, double lost, int combo)
        {
            var game = new TapSession(new[] { new TapNote(0, 1), new TapNote(1, 1, NoteKind.Break) }, .045, .11);
            game.Hit(0, 1);
            Assert.AreEqual(166666, game.Score);
            Assert.IsTrue(game.IsPaired(1));
            game.Hit(1, 1 + delay);
            Assert.IsTrue(game.Complete);
            Assert.AreEqual(score, game.Score);
            Assert.AreEqual(combo, game.MaxCombo);
            Assert.AreEqual(1, game.Row(NoteKind.Break).Count);
            Assert.AreEqual(lost, game.Row(NoteKind.Break).LostPercent, .000001);
        }

        [Test]
        public void PairColorFollowsSimultaneousHeadsAcrossKindsAndPractice()
        {
            var chart = new[] {
                new TapNote(0, 1, NoteKind.Slide, 1, 4, .5), new TapNote(5, 1),
                new TapNote(2, 1.01), new TapNote(3, 2.5),
                new TapNote(16, 3, NoteKind.Touch), new TapNote(24, 3, NoteKind.TouchHold, 1)
            };
            var run = new PulsePlayback(chart, 5, false);
            run.Begin(.045, .11, 0, start: 1, speed: .75f);
            var session = run.Input.Session;
            Assert.IsTrue(session.IsPaired(0));
            Assert.IsTrue(session.IsPaired(1));
            Assert.IsFalse(session.IsPaired(2));
            Assert.IsFalse(session.IsPaired(3)); // Coincides with the tail of the slide.
            Assert.IsTrue(session.IsPaired(4));
            Assert.IsTrue(session.IsPaired(5));
        }

        [TestCase("1-5", 120)]
        [TestCase("3^5", 150)]
        [TestCase("1>3", 100)]
        [TestCase("8<5", 100)]
        [TestCase("7v3", 120)]
        public void TraceWaitsOneBeatAfterActualHit(string token, int bpm)
        {
            var chart = SimaiChart.Parse($"({bpm}){{8}}{token}[4:2],E", 1);
            var n = chart[0];
            Assert.AreEqual(60.0 / bpm, n.Delay, .00001);
            Assert.AreEqual(120.0 / bpm, n.Duration, .00001);
            Assert.AreEqual(NoteKind.Slide, n.Kind);
            var game = new TapSession(chart, .045, .11);
            Assert.AreEqual(0, game.Hit(n.Zone, 1.03, 0));
            for (int i = 0; i <= 101; ++i)
            {
                game.Follow(0, n.Point(i / 100f), true, 1.03 + n.Delay + n.Duration * i / 100);
                if (i < 100) Assert.IsFalse(game.Complete);
            }
            Assert.AreEqual(1000000, game.Score);
            Assert.AreEqual("SSS", game.Rank);
        }

        [Test]
        public void DecoratedTouchesRetainPositionAndDurationAlongsideExHeads()
        {
            var chart = SimaiChart.Parse("(120){4}1x/Cf,B3f,Chf[4:1],4bx,5hx[4:2],6x-2[4:1],E");
            Assert.AreEqual(7, chart.Length);
            Assert.AreEqual(NoteKind.Touch, chart[1].Kind);
            Assert.AreEqual(24, chart[1].Zone);
            Assert.AreEqual(18, chart[2].Zone);
            Assert.AreEqual(NoteKind.TouchHold, chart[3].Kind);
            Assert.AreEqual(.5, chart[3].Duration);
            Assert.AreEqual(NoteKind.Break, chart[4].Kind);
            Assert.AreEqual(NoteKind.Hold, chart[5].Kind);
            Assert.AreEqual(NoteKind.Slide, chart[6].Kind);
            foreach (int i in new[] { 0, 4, 5, 6 }) Assert.IsTrue(chart[i].Retime(0, .75f).Ex);
            var game = new TapSession(chart, .045, .11);
            game.Hit(0, .09);
            Assert.AreEqual(1, game.Row(NoteKind.Tap).Critical);
            Assert.AreEqual(1, game.Late);
            game.Hit(4, 2, 0);
            game.Advance(4);
            Assert.AreEqual(1, game.Row(NoteKind.Hold).Miss);
            Assert.AreEqual(1, game.Row(NoteKind.Break).Miss);
        }

        [Test]
        public void ArrowSpeedUsesLengthAndTime()
        {
            var slow = SimaiChart.Parse("(120){4}1-5[4:2],E")[0];
            var fast = SimaiChart.Parse("(120){4}1-5[4:1],E")[0];
            Assert.AreEqual(2 * slow.ArrowOffset(.01, .3f), fast.ArrowOffset(.01, .3f), .00001);
        }

        [TestCase("1-5[4:1]")]
        [TestCase("1h[4:1]")]
        [TestCase("Ch[4:1]")]
        public void HeadAloneDoesNotEarnNote(string token)
        {
            var chart = SimaiChart.Parse("(120){4}" + token + ",E");
            var game = new TapSession(chart, .045, .11);
            game.Hit(chart[0].Zone, 0, 0);
            Assert.IsFalse(game.Complete);
            game.Advance(2);
            Assert.AreEqual(1, game.MissCount);
        }

        [TestCase(TapMode.Trigger)]
        [TestCase(TapMode.Hit)]
        [TestCase(TapMode.TriggerAndHit)]
        public void TouchHoldNeedsSustainedContact(TapMode mode)
        {
            var chart = SimaiChart.Parse("(120){8},,,,Ch[4:1],,B1,E");
            var game = new TapSession(chart, .045, .11);
            var input = new StrikeInput();
            input.Reset(game, mode);
            input.Motion(0, 0, 0, -.04f, .98, .98, .3f, 1);
            input.Trigger(0, true, 0, 0, -.04f, 1, 1, .3f, 1);
            input.Motion(0, 0, 0, 0, 1, 1, .3f, 1);
            for (int i = 0; i <= 50; ++i) input.Advance(1 + i * .01);
            Assert.AreEqual(1, game.Row(NoteKind.TouchHold).Critical);
            Assert.AreEqual(0, game.MissCount);
        }

        [Test]
        public void OverlappingMissExpiresDuringHold()
        {
            var game = new TapSession(SimaiChart.Parse("(120){4}1h[4:2],2,E"), .045, .11);
            game.Hit(0, 0, 0);
            for (int i = 0; i <= 100; ++i)
            {
                game.Follow(0, new TapNote(0, 0).Point(0), true, i * .01);
                game.Advance(i * .01);
            }
            Assert.AreEqual(1, game.MissCount);
            Assert.AreEqual(1, game.Combo);
        }
    }
}
