using System;
using System.IO;
using NUnit.Framework;
using WashingVR.ChartImport;
using WashingVR.Core;
using WashingVR.Gameplay;

namespace WashingVR.Tests
{
    public sealed class TapTests
    {
        const string PulseChartPath = "Assets/WashingVR/Resources/WashingVR/PulseChart.txt";
        const string PulseAudioPath = "Assets/WashingVR/Resources/WashingVR/Pulse.wav";

        static TapSession Session(params TapNote[] notes) => new TapSession(notes, .045, .110);

        [TestCase(-.110001, Judgment.Pending)]
        [TestCase(-.11, Judgment.Good)]
        [TestCase(-.109999, Judgment.Good)]
        [TestCase(-.045001, Judgment.Good)]
        [TestCase(-.045, Judgment.Perfect)]
        [TestCase(-.044999, Judgment.Perfect)]
        [TestCase(.044999, Judgment.Perfect)]
        [TestCase(.045, Judgment.Perfect)]
        [TestCase(.045001, Judgment.Good)]
        [TestCase(.109999, Judgment.Good)]
        [TestCase(.11, Judgment.Good)]
        [TestCase(.110001, Judgment.Miss)]
        public void InclusiveWindows(double offset, Judgment result)
        {
            var game = Session(new TapNote(4, 12));
            game.Hit(4, 12 + offset);
            Assert.AreEqual(result, game.GetJudgment(0));
        }

        [Test]
        public void PulseCountInPreservesFirstJudgmentWindow()
        {
            var chart = SimaiChart.Parse(File.ReadAllText(PulseChartPath));
            Assert.AreEqual(40, chart.Length);
            Assert.AreEqual(2, chart[0].Seconds);
            var game = Session(chart);
            var first = chart[0];

            CheckEarlyTap(-1);
            CheckEarlyTap(-.001);
            CheckEarlyTap(0);
            CheckEarlyTap(first.Seconds - .110001);

            double validTime = first.Seconds - .109999;
            Assert.AreEqual(0, game.Hit(first.Zone, validTime));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(0));
            Assert.AreEqual(15000, game.Score);
            Assert.AreEqual(1, game.Combo);

            Assert.AreEqual(-1, game.Hit(first.Zone, validTime));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
            Assert.AreEqual(0, game.PerfectCount);
            Assert.AreEqual(1, game.GoodCount);
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(15000, game.Score);
            Assert.AreEqual(1, game.Combo);

            Assert.AreEqual(1, game.Hit(chart[1].Zone, chart[1].Seconds));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(1));
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(1, game.GoodCount);
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(40000, game.Score);
            Assert.AreEqual(2, game.Combo);
            Assert.IsFalse(game.Complete);

            void CheckEarlyTap(double time)
            {
                game.Advance(time);
                Assert.AreEqual(-1, game.Hit(first.Zone, time));
                Assert.AreEqual(0, game.Score);
                Assert.AreEqual(0, game.Combo);
                Assert.AreEqual(0, game.PerfectCount);
                Assert.AreEqual(0, game.GoodCount);
                Assert.AreEqual(0, game.MissCount);
                Assert.IsFalse(game.Complete);
                for (int i = 0; i < chart.Length; i++)
                    Assert.AreEqual(Judgment.Pending, game.GetJudgment(i),
                        "Pulse note {0} changed during count-in at {1}s.", i, time);
            }
        }

        [Test]
        public void TimestampedHitsSurviveDelayedFrameExpiration()
        {
            var game = Session(
                new TapNote(6, 1), new TapNote(4, 1.1), new TapNote(2, 1.15),
                new TapNote(7, 1.25), new TapNote(3, 1.65));
            game.Advance(.9);

            // Submit captured hits in timestamp order before advancing the frame clock.
            Assert.AreEqual(0, game.Hit(6, 1.01));
            Assert.AreEqual(2, game.Hit(2, 1.08));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(2));
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(320000, game.Score);
            Assert.AreEqual(2, game.Combo);

            game.Advance(1.5);
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Miss, game.GetJudgment(1));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(2));
            Assert.AreEqual(Judgment.Miss, game.GetJudgment(3));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(4));
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(1, game.GoodCount);
            Assert.AreEqual(2, game.MissCount);
            Assert.AreEqual(320000, game.Score);
            Assert.AreEqual(0, game.Combo);
            Assert.IsFalse(game.Complete);

            game.Advance(1.5);
            game.Advance(1.55);
            Assert.AreEqual(2, game.MissCount);
            Assert.AreEqual(320000, game.Score);
            Assert.AreEqual(0, game.Combo);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(4));

            Assert.AreEqual(4, game.Hit(3, 1.65));
            game.Advance(2);
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(4));
            Assert.AreEqual(2, game.PerfectCount);
            Assert.AreEqual(1, game.GoodCount);
            Assert.AreEqual(2, game.MissCount);
            Assert.AreEqual(520000, game.Score);
            Assert.AreEqual(1, game.Combo);
            Assert.IsTrue(game.Complete);
        }

        [Test]
        public void DelayedFrameMatchesFineGrainedAdvancementAcrossMultipleNotes()
        {
            var chart = new[]
            {
                new TapNote(0, 1), new TapNote(1, 1.2), new TapNote(2, 1.4),
                new TapNote(3, 1.53), new TapNote(4, 1.8)
            };
            var fine = Session(chart);
            var delayed = Session(chart);
            Assert.AreEqual(0, fine.Hit(0, 1));
            Assert.AreEqual(0, delayed.Hit(0, 1));

            for (int tick = 101; tick <= 160; tick++)
                fine.Advance(tick / 100d);
            delayed.Advance(1.6);

            CheckRemainingNotes(fine);
            CheckRemainingNotes(delayed);

            static void CheckRemainingNotes(TapSession game)
            {
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
                Assert.AreEqual(Judgment.Miss, game.GetJudgment(1));
                Assert.AreEqual(Judgment.Miss, game.GetJudgment(2));
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(3));
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(4));
                Assert.AreEqual(1, game.PerfectCount);
                Assert.AreEqual(0, game.GoodCount);
                Assert.AreEqual(2, game.MissCount);
                Assert.AreEqual(200000, game.Score);
                Assert.AreEqual(0, game.Combo);
                Assert.IsFalse(game.Complete);

                Assert.AreEqual(3, game.Hit(3, 1.61));
                Assert.AreEqual(Judgment.Good, game.GetJudgment(3));
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(4));
                Assert.AreEqual(320000, game.Score);
                Assert.AreEqual(1, game.Combo);
                Assert.IsFalse(game.Complete);

                Assert.AreEqual(4, game.Hit(4, 1.8));
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(4));
                Assert.AreEqual(2, game.PerfectCount);
                Assert.AreEqual(1, game.GoodCount);
                Assert.AreEqual(2, game.MissCount);
                Assert.AreEqual(520000, game.Score);
                Assert.AreEqual(2, game.Combo);
                Assert.IsTrue(game.Complete);
            }
        }

        [Test]
        public void AutomaticMissExpiresOnceAndLeavesNextSameZoneNotePlayable()
        {
            var game = Session(new TapNote(3, 12), new TapNote(3, 12.15));
            game.Advance(12.109999);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(0));
            game.Advance(12.11);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(0));
            Assert.AreEqual(0, game.MissCount);

            game.Advance(12.110001);
            Assert.AreEqual(Judgment.Miss, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
            Assert.AreEqual(1, game.MissCount);
            Assert.AreEqual(0, game.Score);
            Assert.AreEqual(0, game.Combo);
            Assert.IsFalse(game.Complete);

            game.Advance(12.12);
            Assert.AreEqual(1, game.MissCount);
            Assert.AreEqual(1, game.Hit(3, 12.12));
            Assert.AreEqual(-1, game.Hit(3, 12.15));
            game.Advance(13);
            Assert.AreEqual(Judgment.Miss, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(1));
            Assert.AreEqual(1, game.MissCount);
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(0, game.GoodCount);
            Assert.AreEqual(500000, game.Score);
            Assert.AreEqual(1, game.Combo);
            Assert.IsTrue(game.Complete);
        }

        [Test]
        public void DelayedBatchRecoversOnNextSameZoneNoteAfterMiss()
        {
            var chart = new[]
            {
                new TapNote(0, 1), new TapNote(1, 1.2),
                new TapNote(3, 1.4), new TapNote(3, 1.6)
            };
            var immediate = Session(chart);
            var delayed = Session(chart);
            EstablishCombo(immediate);
            EstablishCombo(delayed);

            // Only the immediate frame expires the missed note before the recovery hit.
            immediate.Advance(chart[2].Seconds + .110001);
            Assert.AreEqual(Judgment.Miss, immediate.GetJudgment(2));
            Assert.AreEqual(Judgment.Pending, immediate.GetJudgment(3));
            Assert.AreEqual(1, immediate.MissCount);
            Assert.AreEqual(500000, immediate.Score);
            Assert.AreEqual(0, immediate.Combo);
            Assert.IsFalse(immediate.Complete);
            Assert.AreEqual(Judgment.Pending, delayed.GetJudgment(2));
            Assert.AreEqual(0, delayed.MissCount);
            Assert.AreEqual(2, delayed.Combo);

            Assert.AreEqual(3, immediate.Hit(3, 1.52));
            Assert.AreEqual(3, delayed.Hit(3, 1.52));
            AssertRecovered(immediate);
            AssertRecovered(delayed);

            AdvanceBoth(1.8);
            AdvanceBoth(1.8);
            AdvanceBoth(2);

            static void EstablishCombo(TapSession game)
            {
                Assert.AreEqual(0, game.Hit(0, 1));
                Assert.AreEqual(1, game.Hit(1, 1.2));
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(2));
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(3));
                Assert.AreEqual(0, game.MissCount);
                Assert.AreEqual(500000, game.Score);
                Assert.AreEqual(2, game.Combo);
                Assert.IsFalse(game.Complete);
            }

            void AdvanceBoth(double time)
            {
                immediate.Advance(time);
                delayed.Advance(time);
                AssertRecovered(immediate);
                AssertRecovered(delayed);
            }

            static void AssertRecovered(TapSession game)
            {
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(1));
                Assert.AreEqual(Judgment.Miss, game.GetJudgment(2));
                Assert.AreEqual(Judgment.Good, game.GetJudgment(3));
                Assert.AreEqual(2, game.PerfectCount);
                Assert.AreEqual(1, game.GoodCount);
                Assert.AreEqual(1, game.MissCount);
                Assert.AreEqual(2 * 250000 + 150000, game.Score);
                Assert.AreEqual(1, game.Combo);
                Assert.IsTrue(game.Complete);
            }
        }

        [Test]
        public void ConsumedSameZoneNoteCannotInterceptNextValidHit()
        {
            var game = Session(new TapNote(2, 1), new TapNote(2, 1.15));
            Assert.AreEqual(0, game.Hit(2, 1));
            Assert.AreEqual(-1, game.Hit(2, 1));
            Assert.AreEqual(-1, game.Hit(2, 1.039999));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
            Assert.AreEqual(500000, game.Score);
            Assert.AreEqual(1, game.Combo);

            // Both windows overlap, but the closer first note is already consumed.
            Assert.AreEqual(1, game.Hit(2, 1.06));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(1));
            Assert.AreEqual(800000, game.Score);
            Assert.AreEqual(2, game.Combo);
            Assert.AreEqual(-1, game.Hit(2, 1.15));
            game.Advance(2);
            Assert.AreEqual(Judgment.Good, game.GetJudgment(1));
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(1, game.GoodCount);
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(800000, game.Score);
            Assert.AreEqual(2, game.Combo);
            Assert.IsTrue(game.Complete);
        }

        [Test]
        public void PulsePlaybackCountsBellsScoresBothHandsAndClosesOnceAtAudioEnd()
        {
            string text = File.ReadAllText(PulseChartPath);
            var chart = SimaiChart.Parse(text);
            double duration = PulseAudioTiming(text).Duration;
            var playback = new PulsePlayback(chart, duration, true);
            const double latency = .06;
            playback.Begin(.045, .110, latency);
            var game = playback.Input.Session;
            Assert.IsNull(playback.Advance(-.001));
            Assert.AreEqual(0, playback.BeatsLeft);
            for (int beat = 0; beat < 4; ++beat)
            {
                Assert.IsNull(playback.Advance(beat * .5));
                Assert.AreEqual(4 - beat, playback.BeatsLeft);
                Assert.IsNull(playback.Advance((beat + 1) * .5 - .001));
                Assert.AreEqual(4 - beat, playback.BeatsLeft);
            }
            Assert.IsNull(playback.Advance(2));
            Assert.AreEqual(0, playback.BeatsLeft);
            Assert.AreEqual(0, game.Score);

            int zones = 0, feedback = 0;
            game.Feedback += (hit, progress, judgment, hand, paired) =>
            {
                int zone = hit.Zone;
                Assert.AreEqual(Judgment.Perfect, judgment);
                Assert.AreEqual(chart[feedback].Zone, zone);
                Assert.AreEqual(feedback % 2, hand);
                zones |= 1 << zone;
                ++feedback;
            };
            for (int i = 0; i < chart.Length; ++i)
            {
                var note = chart[i];
                double angle = (note.Zone + .5) * Math.PI / 4;
                float x = .29f * (float)Math.Sin(angle), y = .29f * (float)Math.Cos(angle);
                double at = note.Seconds + latency;
                playback.Input.Motion(i % 2, x, y, -.04f, 10 + at - .02, playback.Calibrated(at - .02), .29f, 1);
                playback.Input.Motion(i % 2, x, y, .04f, 10 + at + .02, playback.Calibrated(at + .02), .29f, 1);
                if (i + 1 < chart.Length && chart[i + 1].Seconds == note.Seconds) continue;
                Assert.IsNull(playback.Advance(at + .03));
                Assert.AreEqual(i + 1, playback.FirstPending);
                Assert.AreEqual((i + 1) * 25000, game.Score);
            }
            Assert.AreEqual(0xff, zones);
            Assert.AreEqual(40, feedback);
            Assert.AreEqual(Judgment.Perfect, game.LastJudgment);
            Assert.IsNull(playback.Advance(duration - .001));
            var results = playback.Advance(duration);
            Assert.AreEqual(1000000, results.Score);
            Assert.AreEqual(40, results.PerfectCount);
            Assert.IsFalse(playback.Active);
            Assert.IsNull(playback.Advance(duration));
            Assert.IsNull(playback.Advance(duration + 1));

            playback.Begin(.045, .110, 0);
            Assert.IsNull(playback.Advance(0));
            Assert.AreEqual(4, playback.BeatsLeft);
            Assert.AreEqual(0, playback.FirstPending);
            Assert.AreEqual(Judgment.Pending, playback.Input.Session.LastJudgment);
            Assert.AreEqual(0, playback.Input.Session.Score);
            Assert.AreEqual(1000000, results.Score);
        }

        [Test]
        public void RetryDuringPlaybackDropsPendingTapsAndPreviousJudgment()
        {
            var chart = SimaiChart.Parse(File.ReadAllText(PulseChartPath));
            var playback = new PulsePlayback(chart, 20, true);
            playback.Begin(.045, .110, 0);
            playback.Input.PreviewTap(chart[0].Zone, 1.90);
            playback.Advance(1.93);
            Assert.AreEqual(0, playback.BeatsLeft);
            Assert.AreEqual(Judgment.Good, playback.Input.Session.LastJudgment);
            Assert.AreEqual(15000, playback.Input.Session.Score);
            playback.Input.PreviewTap(chart[1].Zone, chart[1].Seconds);
            playback.Begin(.045, .110, 0);
            var retry = playback.Input.Session;
            Assert.IsNull(playback.Advance(-1));
            Assert.AreEqual(Judgment.Pending, retry.LastJudgment);
            Assert.AreEqual(0, retry.Combo);
            Assert.AreEqual(0, retry.Score);
            playback.Advance(2.55);
            Assert.AreEqual(Judgment.Miss, retry.LastJudgment);
            Assert.AreEqual(1, retry.MissCount);
            Assert.AreEqual(Judgment.Pending, retry.GetJudgment(1));
            Assert.AreEqual(0, retry.Score);
            playback.Stop();
            Assert.IsNull(playback.Advance(21));
            Assert.IsFalse(playback.Active);
        }

        [Test]
        public void RetryDuringAudioTailDoesNotCloseTheNewRun()
        {
            var chart = SimaiChart.Parse(File.ReadAllText(PulseChartPath));
            var playback = new PulsePlayback(chart, 20, true);
            playback.Begin(.045, .110, 0);
            foreach (var note in chart) playback.Input.PreviewTap(note.Zone, note.Seconds);
            Assert.IsNull(playback.Advance(18));
            Assert.IsTrue(playback.Input.Session.Complete);
            Assert.AreEqual(1000000, playback.Input.Session.Score);

            playback.Begin(.045, .110, 0);
            Assert.IsNull(playback.Advance(-1));
            Assert.IsNull(playback.Advance(1)); // When the previous clip would have ended.
            Assert.AreEqual(2, playback.BeatsLeft);
            Assert.AreEqual(0, playback.Input.Session.Score);
            playback.Input.PreviewTap(chart[0].Zone, 2);
            playback.Advance(2.02);
            Assert.AreEqual(25000, playback.Input.Session.Score);
            var results = playback.Advance(20);
            Assert.AreEqual(1, results.PerfectCount);
            Assert.AreEqual(39, results.MissCount);
            Assert.AreEqual(25000, results.Score);
            Assert.IsNull(playback.Advance(21));
        }

        [Test]
        public void LocalPlaybackWaitsForFinalJudgmentAfterClipEndsWithoutPulseBells()
        {
            var playback = new PulsePlayback(new[] { new TapNote(2, .99) }, 1, false);
            playback.Begin(.045, .110, 0);
            Assert.IsNull(playback.Advance(.5));
            Assert.AreEqual(0, playback.BeatsLeft);
            Assert.IsNull(playback.Advance(1));
            playback.Input.PreviewTap(2, 1.10);
            Assert.IsNull(playback.Advance(1.11));
            var results = playback.Advance(1.13);
            Assert.AreEqual(Judgment.Good, results.LastJudgment);
            Assert.AreEqual(600000, results.Score);
            Assert.IsNull(playback.Advance(2));
        }

        [Test]
        public void PulseControllerCrossingsScoreEveryNoteIncludingChords()
        {
            var chart = SimaiChart.Parse(File.ReadAllText(PulseChartPath));
            var game = Session(chart);
            var hands = new ZoneCrossing[2];
            int emitted = 0, zones = 0;
            bool playedChord = false;
            for (int i = 0; i < chart.Length; i++)
            {
                var note = chart[i];
                ref var hand = ref hands[i % 2];
                double angle = (note.Zone + .5) * Math.PI / 4;
                float x = .29f * (float)Math.Sin(angle);
                float y = .29f * (float)Math.Cos(angle);
                double time = note.Seconds;
                Assert.AreEqual(-1, hand.Sample(x, y, -.04f, time - .02, .29f, 1, out _));
                int zone = hand.Sample(x, y, .04f, time + .02, .29f, 1, out var when);
                Assert.AreEqual(note.Zone, zone, "Pulse crossing at note {0}.", i);
                Assert.AreEqual(time, when, 1e-7);
                ++emitted;
                zones |= 1 << zone;
                if (i > 0 && chart[i - 1].Seconds == time) playedChord = true;

                Assert.AreEqual(i, game.Hit(zone, when));
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(i));
                Assert.AreEqual(emitted * 25000, game.Score);
                Assert.AreEqual(-1, hand.Sample(x, y, .04f, time + .04, .29f, 1, out _));
            }

            Assert.AreEqual(40, emitted);
            Assert.AreEqual(0xff, zones);
            Assert.IsTrue(playedChord);
            Assert.AreEqual(40, game.PerfectCount);
            Assert.AreEqual(40, game.Combo);
            Assert.AreEqual(1000000, game.Score);
            Assert.IsTrue(game.Complete);
        }

        [Test]
        public void AllEightZonesRejectWrongAndDuplicateTaps()
        {
            var chart = new TapNote[8];
            for (int zone = 0; zone < chart.Length; zone++)
                chart[zone] = new TapNote(zone, zone + 1);
            var game = Session(chart);

            for (int zone = 0; zone < chart.Length; zone++)
            {
                double time = chart[zone].Seconds;
                for (int other = 0; other < chart.Length; other++)
                {
                    if (other == zone) continue;
                    Assert.AreEqual(-1, game.Hit(other, time),
                        "Zone {0} incorrectly accepted a tap for zone {1}.", other, zone);
                }
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(zone));
                Assert.AreEqual(zone * 125000, game.Score);
                Assert.AreEqual(zone, game.Combo);

                Assert.AreEqual(zone, game.Hit(zone, time));
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(zone));
                Assert.AreEqual(-1, game.Hit(zone, time));
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(zone));
                Assert.AreEqual((zone + 1) * 125000, game.Score);
                Assert.AreEqual(zone + 1, game.Combo);
            }

            Assert.IsTrue(game.Complete);
            Assert.AreEqual(8, game.PerfectCount);
            Assert.AreEqual(0, game.GoodCount);
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(1000000, game.Score);
        }

        [Test]
        public void SimultaneousNotesKeepIndependentJudgments()
        {
            var game = Session(new TapNote(1, 2), new TapNote(6, 2));
            Assert.AreEqual(1, game.Hit(6, 1.92));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(1));
            Assert.AreEqual(300000, game.Score);
            Assert.IsFalse(game.Complete);

            Assert.AreEqual(-1, game.Hit(6, 2));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(1));
            Assert.AreEqual(300000, game.Score);
            Assert.AreEqual(1, game.Combo);

            Assert.AreEqual(0, game.Hit(1, 2));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(1));
            Assert.AreEqual(1, game.PerfectCount);
            Assert.AreEqual(1, game.GoodCount);
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(2, game.Combo);
            Assert.AreEqual(800000, game.Score);
            Assert.IsTrue(game.Complete);
        }

        static TapNote[] ChordChart() => new[]
        {
            new TapNote(0, 1), new TapNote(1, 2),
            new TapNote(6, 2), new TapNote(3, 2.5)
        };

        [TestCase(1, 2)]
        [TestCase(2, 1)]
        public void StaggeredChordAcceptsPartnerAtDeadline(int firstIndex, int partnerIndex)
        {
            var chart = ChordChart();
            var game = Session(chart);
            Assert.AreEqual(0, game.Hit(0, 1));
            Assert.AreEqual(firstIndex, game.Hit(chart[firstIndex].Zone, 2));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(firstIndex));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(partnerIndex));
            Assert.AreEqual(500000, game.Score);
            Assert.AreEqual(2, game.Combo);

            double deadline = chart[partnerIndex].Seconds + .110;
            Assert.AreEqual(partnerIndex, game.Hit(chart[partnerIndex].Zone, deadline));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(partnerIndex));
            Assert.AreEqual(650000, game.Score);
            Assert.AreEqual(3, game.Combo);
            Assert.AreEqual(-1, game.Hit(chart[partnerIndex].Zone, deadline));
            Assert.AreEqual(-1, game.Hit(chart[firstIndex].Zone, deadline));

            game.Advance(2.3);
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(firstIndex));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(partnerIndex));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(3));
            Assert.AreEqual(2, game.PerfectCount);
            Assert.AreEqual(1, game.GoodCount);
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(650000, game.Score);
            Assert.AreEqual(3, game.Combo);
            Assert.IsFalse(game.Complete);

            Assert.AreEqual(3, game.Hit(3, 2.5));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(3));
            Assert.AreEqual(3, game.PerfectCount);
            Assert.AreEqual(1, game.GoodCount);
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(900000, game.Score);
            Assert.AreEqual(4, game.Combo);
            Assert.IsTrue(game.Complete);
        }

        [TestCase(1, 2)]
        [TestCase(2, 1)]
        public void PartialChordExpiresOnlyUntouchedMember(int hitIndex, int missedIndex)
        {
            var chart = ChordChart();
            var game = Session(chart);
            Assert.AreEqual(0, game.Hit(0, 1));
            Assert.AreEqual(hitIndex, game.Hit(chart[hitIndex].Zone, 2));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(hitIndex));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(missedIndex));
            Assert.AreEqual(500000, game.Score);
            Assert.AreEqual(2, game.Combo);

            Assert.AreEqual(-1, game.Hit(chart[hitIndex].Zone, 2.08));
            game.Advance(2.110);
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(hitIndex));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(missedIndex));
            Assert.AreEqual(2, game.PerfectCount);
            Assert.AreEqual(0, game.GoodCount);
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(500000, game.Score);
            Assert.AreEqual(2, game.Combo);
            Assert.IsFalse(game.Complete);

            game.Advance(2.110001);
            AssertExpiredChord();
            game.Advance(2.110001);
            game.Advance(2.2);
            AssertExpiredChord();

            Assert.AreEqual(3, game.Hit(3, 2.5));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(hitIndex));
            Assert.AreEqual(Judgment.Miss, game.GetJudgment(missedIndex));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(3));
            Assert.AreEqual(3, game.PerfectCount);
            Assert.AreEqual(0, game.GoodCount);
            Assert.AreEqual(1, game.MissCount);
            Assert.AreEqual(750000, game.Score);
            Assert.AreEqual(1, game.Combo);
            Assert.IsTrue(game.Complete);

            void AssertExpiredChord()
            {
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(hitIndex));
                Assert.AreEqual(Judgment.Miss, game.GetJudgment(missedIndex));
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(3));
                Assert.AreEqual(2, game.PerfectCount);
                Assert.AreEqual(0, game.GoodCount);
                Assert.AreEqual(1, game.MissCount);
                Assert.AreEqual(500000, game.Score);
                Assert.AreEqual(0, game.Combo);
                Assert.IsFalse(game.Complete);
            }
        }

        [TestCase(1, 2)]
        [TestCase(2, 1)]
        public void DelayedBatchRestartsComboAfterExpiredNote(int hitIndex, int missedIndex)
        {
            var chart = ChordChart();
            var game = Session(chart);
            Assert.AreEqual(0, game.Hit(0, 1));
            Assert.AreEqual(hitIndex, game.Hit(chart[hitIndex].Zone, 2));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(hitIndex));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(missedIndex));
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(3));
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(500000, game.Score);
            Assert.AreEqual(2, game.Combo);
            Assert.IsFalse(game.Complete);

            // The captured hit follows the skipped partner's deadline, before frame advancement.
            Assert.AreEqual(3, game.Hit(3, 2.58));
            AssertRecovered();

            game.Advance(2.8);
            AssertRecovered();
            game.Advance(2.8);
            game.Advance(3);
            AssertRecovered();

            void AssertRecovered()
            {
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(hitIndex));
                Assert.AreEqual(Judgment.Miss, game.GetJudgment(missedIndex));
                Assert.AreEqual(Judgment.Good, game.GetJudgment(3));
                Assert.AreEqual(2, game.PerfectCount);
                Assert.AreEqual(1, game.GoodCount);
                Assert.AreEqual(1, game.MissCount);
                Assert.AreEqual(2 * 250000 + 150000, game.Score);
                Assert.AreEqual(1, game.Combo);
                Assert.IsTrue(game.Complete);
            }
        }

        [Test]
        public void ChordAndComboReset()
        {
            var game = Session(new TapNote(0, 1), new TapNote(7, 1), new TapNote(0, 2), new TapNote(1, 3));
            Assert.AreEqual(-1, game.Hit(2, 1));
            Assert.AreEqual(1, game.Hit(7, 1));
            Assert.AreEqual(-1, game.Hit(7, 1));
            Assert.AreEqual(0, game.Hit(0, 1.08));
            Assert.AreEqual(2, game.Combo);
            game.Advance(2.111);
            Assert.AreEqual(0, game.Combo);
            Assert.AreEqual(-1, game.Hit(0, 2));
            game.Hit(1, 3);
            Assert.AreEqual(650000, game.Score);
            Assert.AreEqual(1, game.MissCount);
            Assert.IsTrue(game.Complete);
        }

        [Test]
        public void RetryClearsMixedResultsAndReplaysConsumedNotes()
        {
            var chart = new[]
            {
                new TapNote(0, 1), new TapNote(1, 2),
                new TapNote(2, 3), new TapNote(3, 4)
            };
            var game = Session(chart);
            game.Hit(0, 1);
            game.Advance(2.2);
            game.Hit(2, 3.08);
            game.Hit(3, 4);

            Assert.IsTrue(game.Complete);
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
            Assert.AreEqual(Judgment.Miss, game.GetJudgment(1));
            Assert.AreEqual(Judgment.Good, game.GetJudgment(2));
            Assert.AreEqual(Judgment.Perfect, game.GetJudgment(3));
            Assert.AreEqual(2, game.PerfectCount);
            Assert.AreEqual(1, game.GoodCount);
            Assert.AreEqual(1, game.MissCount);
            Assert.AreEqual(650000, game.Score);
            Assert.AreEqual(2, game.Combo);

            var retry = Session(chart);
            Assert.IsFalse(retry.Complete);
            Assert.AreEqual(0, retry.Score);
            Assert.AreEqual(0, retry.Combo);
            Assert.AreEqual(0, retry.PerfectCount);
            Assert.AreEqual(0, retry.GoodCount);
            Assert.AreEqual(0, retry.MissCount);
            for (int i = 0; i < chart.Length; i++)
                Assert.AreEqual(Judgment.Pending, retry.GetJudgment(i));

            for (int i = 0; i < chart.Length; i++)
            {
                Assert.AreEqual(i, retry.Hit(chart[i].Zone, chart[i].Seconds));
                Assert.AreEqual(Judgment.Perfect, retry.GetJudgment(i));
            }
            Assert.IsTrue(retry.Complete);
            Assert.AreEqual(chart.Length, retry.PerfectCount);
            Assert.AreEqual(0, retry.GoodCount);
            Assert.AreEqual(0, retry.MissCount);
            Assert.AreEqual(chart.Length, retry.Combo);
            Assert.AreEqual(1000000, retry.Score);
        }

        [TestCase(1.05, 0)]
        [TestCase(1.061, 1)]
        public void ClosestThenEarliest(double at, int expected)
        {
            var game = Session(new TapNote(2, 1), new TapNote(2, 1.1));
            Assert.AreEqual(expected, game.Hit(2, at));
            Assert.AreEqual(1, game.PerfectCount + game.GoodCount);
        }

        [Test]
        public void TempoAndSubdivisionChanges()
        {
            var notes = SimaiChart.Parse("(120){4}1/5,,(60)8,{8}4,2,E");
            Assert.AreEqual(5, notes.Length);
            Assert.AreEqual(4, notes[1].Zone);
            Assert.AreEqual(0, notes[1].Seconds);
            Assert.AreEqual(1, notes[2].Seconds);
            Assert.AreEqual(2, notes[3].Seconds);
            Assert.AreEqual(2.5, notes[4].Seconds);
        }

        [TestCase("")]
        [TestCase("(120){4},,E")]
        [TestCase("(0){4}1,2,E")]
        [TestCase("(120){0}1,2,E")]
        [TestCase("(120){4}9,E")]
        [TestCase("(120){4}1/1,E")]
        [TestCase("(120){4}1h[0:1],E")]
        [TestCase("(120){4}1-6[4:0],E")]
        [TestCase("(120){4}1,E,2")]
        [TestCase("1,2,3")]
        public void InvalidAndUnsupportedChartsFail(string text)
        {
            Assert.Throws<FormatException>(() => SimaiChart.Parse(text));
        }

        [TestCase("")]
        [TestCase("(60){8}8,3/5,9,E")]
        public void FailedChartImportDoesNotContaminatePulse(string invalid)
        {
            var pulse = File.ReadAllText(PulseChartPath);
            var original = SimaiChart.Parse(pulse);
            Assert.AreEqual(40, original.Length);
            // Snapshot values before the failed import can affect shared parser state.
            var expected = Array.ConvertAll(original, note => (note.Zone, note.Seconds));
            var clean = Session(original);
            foreach (var note in expected)
                clean.Hit(note.Zone, note.Seconds);
            Assert.IsTrue(clean.Complete);
            Assert.AreEqual(40, clean.PerfectCount);
            Assert.AreEqual(0, clean.MissCount);
            Assert.AreEqual(1000000, clean.Score);

            Assert.Throws<FormatException>(() => SimaiChart.Parse(invalid));

            var recovered = SimaiChart.Parse(pulse);
            Assert.AreEqual(expected.Length, recovered.Length);
            var game = Session(recovered);
            int coveredZones = 0;
            bool sawChord = false;
            for (int i = 0; i < expected.Length; i++)
            {
                var note = expected[i];
                Assert.AreEqual(note.Zone, recovered[i].Zone, "Pulse zone at note {0}.", i);
                Assert.AreEqual(note.Seconds, recovered[i].Seconds, "Pulse time at note {0}.", i);
                Assert.IsTrue(note.Zone >= 0 && note.Zone < 8);
                coveredZones |= 1 << note.Zone;
                if (i > 0)
                {
                    Assert.GreaterOrEqual(note.Seconds, expected[i - 1].Seconds);
                    if (note.Seconds == expected[i - 1].Seconds)
                    {
                        Assert.AreNotEqual(expected[i - 1].Zone, note.Zone);
                        sawChord = true;
                    }
                }

                Assert.IsFalse(game.Complete);
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(i));
                Assert.AreEqual(i, game.Hit(note.Zone, note.Seconds));
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(i));
                Assert.AreEqual(i + 1, game.PerfectCount);
                Assert.AreEqual(0, game.GoodCount);
                Assert.AreEqual(0, game.MissCount);
                Assert.AreEqual(i + 1, game.Combo);
                Assert.AreEqual((i + 1) * 25000, game.Score);
                Assert.AreEqual(i + 1 == expected.Length, game.Complete);
            }
            Assert.AreEqual(0xff, coveredZones, "Recovered Pulse must cover all eight zones.");
            Assert.IsTrue(sawChord, "Recovered Pulse must exercise simultaneous notes.");
            AssertRecovered();
            game.Advance(expected[expected.Length - 1].Seconds + 1);
            AssertRecovered();

            void AssertRecovered()
            {
                Assert.IsTrue(game.Complete);
                Assert.AreEqual(clean.PerfectCount, game.PerfectCount);
                Assert.AreEqual(0, game.GoodCount);
                Assert.AreEqual(0, game.MissCount);
                Assert.AreEqual(clean.Combo, game.Combo);
                Assert.AreEqual(clean.Score, game.Score);
                for (int i = 0; i < expected.Length; i++)
                    Assert.AreEqual(Judgment.Perfect, game.GetJudgment(i),
                        "Recovered Pulse judgment at note {0}.", i);
            }
        }

        [Test]
        public void PulseStartsFreshAfterFailedSwitchDuringPartialRun()
        {
            var pulse = File.ReadAllText(PulseChartPath);
            var original = SimaiChart.Parse(pulse);
            Assert.AreEqual(40, original.Length);
            var firstZone = original[0].Zone;
            var active = Session(original);
            Assert.AreEqual(0, active.Hit(firstZone, 1.92));
            Assert.AreEqual(1, active.Hit(original[1].Zone, original[1].Seconds));
            Assert.AreEqual(Judgment.Good, active.GetJudgment(0));
            Assert.AreEqual(Judgment.Perfect, active.GetJudgment(1));
            Assert.AreEqual(40000, active.Score);
            Assert.AreEqual(2, active.Combo);
            Assert.IsFalse(active.Complete);

            Assert.Throws<FormatException>(() => SimaiChart.Parse("(60){8}8,3/5,9,E"));

            var restored = SimaiChart.Parse(pulse);
            Assert.AreEqual(40, restored.Length);
            Assert.AreEqual(firstZone, restored[0].Zone);
            Assert.AreEqual(2, restored[0].Seconds);
            var fresh = Session(restored);
            Assert.IsFalse(fresh.Complete);
            Assert.AreEqual(0, fresh.Score);
            Assert.AreEqual(0, fresh.Combo);
            Assert.AreEqual(0, fresh.PerfectCount);
            Assert.AreEqual(0, fresh.GoodCount);
            Assert.AreEqual(0, fresh.MissCount);
            for (int i = 0; i < restored.Length; i++)
                Assert.AreEqual(Judgment.Pending, fresh.GetJudgment(i));

            Assert.AreEqual(-1, fresh.Hit(firstZone, 1.88));
            Assert.AreEqual(Judgment.Pending, fresh.GetJudgment(0));
            Assert.AreEqual(0, fresh.Score);
            Assert.AreEqual(0, fresh.Combo);
            Assert.AreEqual(0, fresh.Hit(firstZone, 2));
            Assert.AreEqual(Judgment.Perfect, fresh.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, fresh.GetJudgment(1));
            Assert.AreEqual(25000, fresh.Score);
            Assert.AreEqual(1, fresh.Combo);
            Assert.AreEqual(1, fresh.PerfectCount);
            Assert.AreEqual(0, fresh.GoodCount);
            Assert.AreEqual(0, fresh.MissCount);
            Assert.IsFalse(fresh.Complete);

            Assert.AreEqual(Judgment.Good, active.GetJudgment(0));
            Assert.AreEqual(Judgment.Perfect, active.GetJudgment(1));
            Assert.AreEqual(40000, active.Score);
            Assert.AreEqual(2, active.Combo);
        }

        [Test]
        public void DecodeOriginalPcmAndRejectInvalidPairs()
        {
            var bytes = File.ReadAllBytes(PulseAudioPath);
            var song = new LocalSong("(120){4}1,E", new MemoryStream(bytes));
            Assert.AreEqual(48000, song.Rate);
            Assert.AreEqual(1, song.Channels);
            Assert.AreEqual(960000, song.Samples.Length);
            Assert.IsTrue(Array.Exists(song.Samples, x => Math.Abs(x) > .25f));
            Assert.Throws<FormatException>(() => new LocalSong("(1){4},1,E", new MemoryStream(bytes)));
            Assert.Throws<FormatException>(() => new LocalSong("(120)1,E", new MemoryStream(bytes, 0, 45)));
            bytes[20] = 3;
            Assert.Throws<FormatException>(() => new LocalSong("(120)1,E", new MemoryStream(bytes)));
        }

        static (double Duration, double SampleRate) PulseAudioTiming(string chart) =>
            PulseAudioTiming(chart, out _);

        static (double Duration, double SampleRate) PulseAudioTiming(string chart, out LocalSong song)
        {
            using var audio = new MemoryStream(File.ReadAllBytes(PulseAudioPath));
            song = new LocalSong(chart, audio);
            Assert.Greater(song.Rate, 0);
            Assert.Greater(song.Channels, 0);
            return (song.Samples.Length / (double)song.Channels / song.Rate, song.Rate);
        }

        [Test]
        public void OriginalPulseNotesFallWithinAudioDuration()
        {
            var chart = File.ReadAllText(PulseChartPath);
            double duration = PulseAudioTiming(chart, out var song).Duration;
            var notes = SimaiChart.Parse(chart);
            Assert.Greater(notes.Length, 0);
            int coveredZones = 0;
            int groupStart = 0;
            for (int i = 0; i < notes.Length; i++)
            {
                double seconds = notes[i].Seconds;
                Assert.IsFalse(double.IsNaN(seconds) || double.IsInfinity(seconds),
                    "Pulse note {0} has a non-finite timestamp.", i);
                Assert.IsTrue(seconds >= 0 && seconds < duration,
                    "Pulse note {0} at {1}s is outside audio duration {2}s.", i, seconds, duration);
                if (i > 0)
                    Assert.GreaterOrEqual(seconds, notes[i - 1].Seconds,
                        "Pulse note {0} is out of chronological order.", i);

                int zone = notes[i].Zone;
                Assert.IsTrue(zone >= 0 && zone < 8,
                    "Pulse note {0} has invalid zone {1}.", i, zone);
                coveredZones |= 1 << zone;

                if (i + 1 == notes.Length || notes[i + 1].Seconds != seconds)
                {
                    Assert.LessOrEqual(i - groupStart + 1, 2,
                        "Pulse requires more than two simultaneous hits at {0}s.", seconds);
                    if (i > groupStart)
                        Assert.AreNotEqual(notes[groupStart].Zone, zone,
                            "Pulse repeats zone {0} at {1}s.", zone, seconds);
                    groupStart = i + 1;
                }
            }
            Assert.AreEqual(0xff, coveredZones, "Pulse must cover all eight zones.");
            double deadline = notes[notes.Length - 1].Seconds + .110;
            Assert.Less(deadline, duration,
                "Final judgment deadline {0}s must precede audio end {1}s.", deadline, duration);

            // Include every channel of each PCM frame within the playable interval.
            int firstFrame = (int)Math.Ceiling(notes[0].Seconds * song.Rate);
            int lastFrame = (int)Math.Floor(notes[notes.Length - 1].Seconds * song.Rate);
            int firstSample = firstFrame * song.Channels;
            int endSample = (lastFrame + 1) * song.Channels;
            var samples = song.Samples;
            bool heardSignal = false;
            for (int i = firstSample; i < endSample; i++)
            {
                var sample = samples[i];
                if (double.IsNaN(sample) || double.IsInfinity(sample))
                    Assert.Fail($"Pulse has a non-finite PCM sample at index {i}.");
                if (sample != 0) heardSignal = true;
            }
            Assert.IsTrue(heardSignal, "Pulse audio is silent between the first and last notes.");
        }

#if UNITY_EDITOR
        [Test]
        public void AndroidBuildConfigurationSupportsQuest()
        {
            Assert.IsTrue(UnityEditor.BuildPipeline.IsBuildTargetSupported(
                UnityEditor.BuildTargetGroup.Android, UnityEditor.BuildTarget.Android),
                "Android Build Support is unavailable. Install it for this Editor in Unity Hub, including Android SDK & NDK Tools and OpenJDK.");

            var backend = UnityEditor.PlayerSettings.GetScriptingBackend(
                UnityEditor.Build.NamedBuildTarget.Android);
            Assert.AreEqual(UnityEditor.ScriptingImplementation.IL2CPP, backend,
                "Set Scripting Backend to IL2CPP in Project Settings > Player > Android > Other Settings.");

            var architectures = UnityEditor.PlayerSettings.Android.targetArchitectures;
            Assert.IsTrue((architectures & UnityEditor.AndroidArchitecture.ARM64) != 0,
                "Android architectures are {0}. Enable ARM64 in Project Settings > Player > Android > Other Settings > Target Architectures.",
                architectures);
        }

        [Test]
        public void AndroidOpenXRHasQuestControllerSupport()
        {
            const UnityEditor.BuildTargetGroup target = UnityEditor.BuildTargetGroup.Android;
            // Resolve public package APIs without adding XR assembly references to this fixture.
            var types = UnityEditor.TypeCache.GetTypesDerivedFrom<UnityEngine.ScriptableObject>();
            var generalType = RequireType("UnityEngine.XR.Management.XRGeneralSettings");
            var loaderType = RequireType("UnityEngine.XR.OpenXR.OpenXRLoader");
            var settingsType = RequireType("UnityEngine.XR.OpenXR.OpenXRSettings");
            var key = generalType.GetField("k_SettingsKey")?.GetValue(null) as string;
            Assert.IsFalse(string.IsNullOrEmpty(key),
                "Cannot resolve XRGeneralSettings.k_SettingsKey. Check the XR Plug-in Management package version.");
            Assert.IsTrue(UnityEditor.EditorBuildSettings.TryGetConfigObject<UnityEngine.ScriptableObject>(
                key, out var providers) && providers != null,
                "XR settings are not registered. Configure Android in Project Settings > XR Plug-in Management.");

            var signature = new[] { typeof(UnityEditor.BuildTargetGroup) };
            var arguments = new object[] { target };
            var managerGetter = providers.GetType().GetMethod("ManagerSettingsForBuildTarget", signature);
            Assert.IsNotNull(managerGetter,
                "Cannot inspect per-platform XR managers. Check the registered XR Plug-in Management settings.");
            var manager = managerGetter.Invoke(providers, arguments) as UnityEngine.ScriptableObject;
            Assert.IsTrue(manager != null,
                "Android XR manager is missing. Enable OpenXR on the Android tab of XR Plug-in Management.");
            var loaders = manager.GetType().GetProperty("activeLoaders")?.GetValue(manager)
                as System.Collections.IEnumerable;
            Assert.IsNotNull(loaders,
                "Cannot read Android XR loader assignments. Check the XR Plug-in Management package and settings.");
            bool hasOpenXR = false;
            foreach (var loader in loaders)
            {
                if (loader is UnityEngine.Object asset && asset && loaderType.IsInstanceOfType(asset))
                {
                    hasOpenXR = true;
                    break;
                }
            }
            Assert.IsTrue(hasOpenXR,
                "Android has no OpenXR loader. Enable OpenXR in Project Settings > XR Plug-in Management > Android.");

            // The package's platform getter can create missing settings. Inspect only registered assignments.
            var constants = settingsType.Assembly.GetType("UnityEngine.XR.OpenXR.Constants");
            var openXRKey = constants?.GetField("k_SettingsKey",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic)?.GetValue(null) as string;
            Assert.IsFalse(string.IsNullOrEmpty(openXRKey),
                "Cannot resolve the OpenXR registration key. Check the OpenXR package version.");
            Assert.IsTrue(UnityEditor.EditorBuildSettings.TryGetConfigObject<UnityEngine.ScriptableObject>(
                openXRKey, out var packageSettings) && packageSettings != null,
                "OpenXR package settings are not registered. Configure OpenXR in XR Plug-in Management.");

            using var serialized = new UnityEditor.SerializedObject(packageSettings);
            var keys = serialized.FindProperty("Keys");
            var values = serialized.FindProperty("Values");
            Assert.IsTrue(keys != null && keys.isArray && values != null && values.isArray,
                "Cannot inspect the registered OpenXR platform mapping. Check the OpenXR package version.");
            Assert.AreEqual(keys.arraySize, values.arraySize,
                "The registered OpenXR platform keys and settings references are inconsistent.");
            int androidIndex = -1;
            for (int i = 0; i < keys.arraySize; i++)
            {
                // BuildTargetGroup values are not enum display indices.
                if (keys.GetArrayElementAtIndex(i).intValue != (int)target) continue;
                androidIndex = i;
                break;
            }
            Assert.GreaterOrEqual(androidIndex, 0,
                "Android OpenXR settings are missing. Configure OpenXR for Android in XR Plug-in Management.");
            var assignment = values.GetArrayElementAtIndex(androidIndex);
            Assert.AreEqual(UnityEditor.SerializedPropertyType.ObjectReference, assignment.propertyType,
                "Cannot inspect the Android OpenXR settings reference. Check the OpenXR package version.");
            var settings = assignment.objectReferenceValue;
            Assert.IsTrue(settings != null && settingsType.IsInstanceOfType(settings),
                "Android OpenXR settings reference is missing or invalid. Restore the Android OpenXR settings asset.");
            var getFeature = settingsType.GetMethod("GetFeature", Type.EmptyTypes);
            Assert.IsTrue(getFeature != null && getFeature.IsGenericMethodDefinition,
                "Cannot inspect OpenXR features. Check the OpenXR package version.");
            RequireEnabled("UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile",
                "Oculus Touch Controller Profile");
            RequireEnabled("UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature",
                "Meta Quest Support");

            Type RequireType(string fullName)
            {
                foreach (var type in types)
                    if (type.FullName == fullName) return type;
                Assert.Fail($"Missing {fullName}. Check XR Plug-in Management and OpenXR package installation and compilation.");
                return null;
            }

            void RequireEnabled(string fullName, string label)
            {
                var featureType = RequireType(fullName);
                var feature = getFeature.MakeGenericMethod(featureType).Invoke(settings, null) as UnityEngine.Object;
                Assert.IsTrue(feature != null,
                    "Android OpenXR is missing {0}. Add it under XR Plug-in Management > OpenXR > Android.", label);
                var enabled = featureType.GetProperty("enabled");
                Assert.IsNotNull(enabled, "Cannot inspect {0}. Check the OpenXR package version.", label);
                Assert.IsTrue(enabled.GetValue(feature) is true,
                    "Android OpenXR has {0} disabled. Enable it under XR Plug-in Management > OpenXR > Android.", label);
            }
        }

        [Test]
        public void AndroidQualityLevelsUseUniversalRenderPipeline()
        {
            var levels = UnityEngine.QualitySettings.GetActiveQualityLevelsForPlatform("Android");
            Assert.IsTrue(levels != null && levels.Length > 0,
                "No Android quality levels enabled. Enable at least one in Project Settings > Quality.");

            // Avoid requiring a direct URP assembly reference in the portable test fixture.
            var urpType = Type.GetType(
                "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset, Unity.RenderPipelines.Universal.Runtime");
            Assert.IsNotNull(urpType,
                "URP is unavailable. Check the Universal RP package installation and compilation errors.");

            var names = UnityEngine.QualitySettings.names;
            var defaultPipeline = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
            System.Text.StringBuilder failures = null;
            foreach (int level in levels)
            {
                var qualityPipeline = UnityEngine.QualitySettings.GetRenderPipelineAssetAt(level);
                var pipeline = qualityPipeline ? qualityPipeline : defaultPipeline;
                string issue;
                if (!pipeline)
                    issue = "no render pipeline asset. Assign a URP asset in Project Settings > Graphics or set a Quality override.";
                else if (!urpType.IsInstanceOfType(pipeline))
                    issue = $"uses {pipeline.GetType().FullName}. Assign a Universal Render Pipeline asset instead.";
                else
                    issue = DefaultRendererIssue(pipeline);
                if (issue == null) continue;

                failures ??= new System.Text.StringBuilder();
                failures.Append("Android quality '").Append(names[level]).Append("' (index ").Append(level).Append("): ");
                if (pipeline)
                    failures.Append(qualityPipeline ? "Quality override" : "Graphics default")
                        .Append(" '").Append(pipeline.name).Append("' (")
                        .Append(UnityEditor.AssetDatabase.GetAssetPath(pipeline)).Append(") ");
                failures.AppendLine(issue);
            }
            if (failures != null) Assert.Fail(failures.ToString());

            static string DefaultRendererIssue(UnityEngine.Rendering.RenderPipelineAsset pipeline)
            {
                // Inspect serialized assignments without constructing a renderer or modifying the asset.
                using var serialized = new UnityEditor.SerializedObject(pipeline);
                var renderers = serialized.FindProperty("m_RendererDataList");
                var defaultIndex = serialized.FindProperty("m_DefaultRendererIndex");
                if (renderers == null || !renderers.isArray || defaultIndex == null ||
                    defaultIndex.propertyType != UnityEditor.SerializedPropertyType.Integer)
                    return "cannot inspect the Renderer List or default index. Check the installed URP package and asset import errors.";

                int count = renderers.arraySize;
                if (count == 0)
                    return "has an empty Renderer List. Assign renderer data in the pipeline Inspector and select it as default.";

                int index = defaultIndex.intValue;
                if (index < 0 || index >= count)
                    return $"has default renderer index {index} outside its {count}-entry Renderer List. Select a valid default in the pipeline Inspector.";

                var selected = renderers.GetArrayElementAtIndex(index);
                if (selected.propertyType != UnityEditor.SerializedPropertyType.ObjectReference ||
                    !selected.objectReferenceValue)
                    return $"has missing renderer data at default index {index}. Restore the renderer asset or assign a valid Renderer List entry as default.";
                return null;
            }
        }

        [Test]
        public void PulseAudioClipPreservesDecodedPlayableFrames()
        {
            var chart = File.ReadAllText(PulseChartPath);
            PulseAudioTiming(chart, out var song);
            var notes = SimaiChart.Parse(chart);
            Assert.Greater(notes.Length, 0);
            var samples = song.Samples;
            int channels = song.Channels;
            Assert.AreEqual(0, samples.Length % channels);
            int frameCount = samples.Length / channels;
            int firstFrame = (int)Math.Ceiling(notes[0].Seconds * song.Rate);
            int endFrame = (int)Math.Floor(notes[notes.Length - 1].Seconds * song.Rate) + 1;
            Assert.GreaterOrEqual(firstFrame, 0);
            Assert.LessOrEqual(endFrame, frameCount);
            int playableFrames = endFrame - firstFrame;
            Assert.GreaterOrEqual(playableFrames, 3);

            var clip = UnityEngine.AudioClip.Create("Pulse PCM regression", frameCount, channels, song.Rate, false);
            try
            {
                Assert.IsTrue(clip != null, "Unity could not create the Pulse clip.");
                Assert.AreEqual(frameCount, clip.samples);
                Assert.AreEqual(channels, clip.channels);
                Assert.AreEqual(song.Rate, clip.frequency);
                Assert.IsTrue(clip.SetData(samples, 0), "Pulse PCM upload failed.");

                var readback = new float[channels];
                for (int part = 0; part < 3; part++)
                {
                    int start = firstFrame + playableFrames * part / 3;
                    int end = firstFrame + playableFrames * (part + 1) / 3;
                    int index = Array.FindIndex(samples, start * channels, (end - start) * channels,
                        value => Math.Abs(value) > 1e-5f);
                    Assert.GreaterOrEqual(index, 0,
                        "No non-silent Pulse frame in [{0}, {1}).", start, end);

                    // Unity offsets count frames; decoded PCM indices count interleaved samples.
                    int frame = index / channels;
                    Assert.IsTrue(clip.GetData(readback, frame),
                        "Pulse PCM readback failed at frame {0}.", frame);
                    for (int channel = 0; channel < channels; channel++)
                        Assert.AreEqual(samples[frame * channels + channel], readback[channel], 1e-6f,
                            "Pulse PCM mismatch at frame {0}, channel {1}.", frame, channel);
                }
            }
            finally
            {
                if (clip) UnityEngine.Object.DestroyImmediate(clip);
            }
        }
#endif

        [TestCase(Judgment.Good, 990000, 40)]
        [TestCase(Judgment.Miss, 975000, 0)]
        public void PulseFinalNoteCompletesExactlyOnce(Judgment expected, int score, int combo)
        {
            var pulse = File.ReadAllText(PulseChartPath);
            var chart = SimaiChart.Parse(pulse);
            Assert.AreEqual(40, chart.Length);
            int last = chart.Length - 1;
            var game = Session(chart);
            for (int i = 0; i < last; i++)
                Assert.AreEqual(i, game.Hit(chart[i].Zone, chart[i].Seconds));

            double deadline = chart[last].Seconds + .110;
            game.Advance(deadline);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(last));
            Assert.AreEqual(39, game.PerfectCount);
            Assert.AreEqual(0, game.GoodCount);
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(975000, game.Score);
            Assert.AreEqual(39, game.Combo);
            Assert.IsFalse(game.Complete);

            if (expected == Judgment.Good)
                Assert.AreEqual(last, game.Hit(chart[last].Zone, deadline));
            else
                game.Advance(deadline + .000001);

            AssertFinalState();
            game.Advance(deadline + .000001);
            double retryStart = deadline + 1;
            game.Advance(retryStart);
            AssertFinalState();

            double duration = PulseAudioTiming(pulse).Duration;
            double remainingTail = duration - retryStart;
            Assert.Greater(remainingTail, 0);
            Assert.Less(remainingTail, chart[0].Seconds);
            var retry = Session(chart);
            AssertFreshRetry();

            // The completed run and its retry have independent time origins.
            game.Advance(duration);
            retry.Advance(remainingTail);
            AssertFinalState();
            AssertFreshRetry();

            Assert.AreEqual(0, retry.Hit(chart[0].Zone, chart[0].Seconds));
            Assert.AreEqual(Judgment.Perfect, retry.GetJudgment(0));
            Assert.AreEqual(25000, retry.Score);
            Assert.AreEqual(1, retry.Combo);
            Assert.AreEqual(-1, retry.Hit(chart[0].Zone, chart[0].Seconds));
            Assert.AreEqual(Judgment.Perfect, retry.GetJudgment(0));
            Assert.AreEqual(Judgment.Pending, retry.GetJudgment(1));
            Assert.AreEqual(1, retry.PerfectCount);
            Assert.AreEqual(0, retry.GoodCount);
            Assert.AreEqual(0, retry.MissCount);
            Assert.AreEqual(25000, retry.Score);
            Assert.AreEqual(1, retry.Combo);
            Assert.IsFalse(retry.Complete);
            AssertFinalState();

            void AssertFreshRetry()
            {
                Assert.IsFalse(retry.Complete);
                Assert.AreEqual(0, retry.Score);
                Assert.AreEqual(0, retry.Combo);
                Assert.AreEqual(0, retry.PerfectCount);
                Assert.AreEqual(0, retry.GoodCount);
                Assert.AreEqual(0, retry.MissCount);
                for (int i = 0; i < chart.Length; i++)
                    Assert.AreEqual(Judgment.Pending, retry.GetJudgment(i));
            }

            void AssertFinalState()
            {
                Assert.AreEqual(expected, game.GetJudgment(last));
                Assert.AreEqual(39, game.PerfectCount);
                Assert.AreEqual(expected == Judgment.Good ? 1 : 0, game.GoodCount);
                Assert.AreEqual(expected == Judgment.Miss ? 1 : 0, game.MissCount);
                Assert.AreEqual(score, game.Score);
                Assert.AreEqual(combo, game.Combo);
                Assert.IsTrue(game.Complete);
            }
        }

        static double NearestPcmTime(double time, double sampleRate) =>
            Math.Round(time * sampleRate) / sampleRate;

        [Test]
        public void OffGridPcmHitsStraddleJudgmentBoundaries()
        {
            double rate = PulseAudioTiming(File.ReadAllText(PulseChartPath)).SampleRate;
            double frame = 1d / rate;

            // Each pair rounds to adjacent PCM frames on opposite sides of a judgment change.
            CheckHit(11.890 - .75 * frame, Judgment.Pending, 0, 0);
            CheckHit(11.890 - .25 * frame, Judgment.Good, 600000, 1);
            CheckHit(11.955 - .75 * frame, Judgment.Good, 600000, 1);
            CheckHit(11.955 - .25 * frame, Judgment.Perfect, 1000000, 1);
            CheckHit(12.045 + .25 * frame, Judgment.Perfect, 1000000, 1);
            CheckHit(12.045 + .75 * frame, Judgment.Good, 600000, 1);
            CheckHit(12.110 + .25 * frame, Judgment.Good, 600000, 1);
            CheckHit(12.110 + .75 * frame, Judgment.Miss, 0, 0);

            void CheckHit(double captured, Judgment expected, int score, int combo)
            {
                var game = Session(new TapNote(4, 12));
                double time = NearestPcmTime(captured, rate);
                int index = game.Hit(4, time);
                bool accepted = expected == Judgment.Perfect || expected == Judgment.Good;
                Assert.AreEqual(accepted ? 0 : -1, index);
                Assert.AreEqual(expected, game.GetJudgment(0),
                    "Captured at {0}s, quantized to {1}s.", captured, time);
                Assert.AreEqual(score, game.Score);
                Assert.AreEqual(combo, game.Combo);
                Assert.AreEqual(expected == Judgment.Perfect ? 1 : 0, game.PerfectCount);
                Assert.AreEqual(expected == Judgment.Good ? 1 : 0, game.GoodCount);
                Assert.AreEqual(expected == Judgment.Miss ? 1 : 0, game.MissCount);
                Assert.AreEqual(expected != Judgment.Pending, game.Complete);
            }
        }

        [Test]
        public void OffGridPcmAdvancementExpiresNoteExactlyOnce()
        {
            double rate = PulseAudioTiming(File.ReadAllText(PulseChartPath)).SampleRate;
            var game = Session(new TapNote(0, 11), new TapNote(4, 12));
            Assert.AreEqual(0, game.Hit(0, 11));

            double down = NearestPcmTime(12.110 + .25 / rate, rate);
            double up = NearestPcmTime(12.110 + .75 / rate, rate);
            Assert.AreEqual(12.110, down, 1e-12);
            Assert.AreEqual(12.110 + 1d / rate, up, 1e-12);

            game.Advance(down);
            Assert.AreEqual(Judgment.Pending, game.GetJudgment(1));
            Assert.AreEqual(0, game.MissCount);
            Assert.AreEqual(500000, game.Score);
            Assert.AreEqual(1, game.Combo);
            Assert.IsFalse(game.Complete);

            game.Advance(up);
            AssertExpired();
            game.Advance(up);
            game.Advance(13);
            AssertExpired();

            void AssertExpired()
            {
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(0));
                Assert.AreEqual(Judgment.Miss, game.GetJudgment(1));
                Assert.AreEqual(1, game.PerfectCount);
                Assert.AreEqual(0, game.GoodCount);
                Assert.AreEqual(1, game.MissCount);
                Assert.AreEqual(500000, game.Score);
                Assert.AreEqual(0, game.Combo);
                Assert.IsTrue(game.Complete);
            }
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void PulsePerfectPlaythroughPreservesEveryJudgment(bool reverseChords, bool quantizeToPcm)
        {
            var pulse = File.ReadAllText(PulseChartPath);
            var chart = SimaiChart.Parse(pulse);
            Assert.AreEqual(40, chart.Length);
            var (duration, sampleRate) = PulseAudioTiming(pulse);
            var game = Session(chart);
            bool sawChord = false;
            double frameEnd = 0;

            for (int start = 0; start < chart.Length;)
            {
                double time = chart[start].Seconds;
                if (start > 0)
                    Assert.Greater(time, chart[start - 1].Seconds);
                int end = start + 1;
                while (end < chart.Length && chart[end].Seconds == time)
                {
                    for (int prior = start; prior < end; prior++)
                        Assert.AreNotEqual(chart[prior].Zone, chart[end].Zone);
                    sawChord = true;
                    end++;
                }

                double hitTime = time;
                if (quantizeToPcm)
                {
                    hitTime = NearestPcmTime(time, sampleRate);
                    // Finish each delayed frame only after submitting all its captured hits.
                    if (hitTime > frameEnd)
                    {
                        if (start > 0) game.Advance(frameEnd);
                        frameEnd = hitTime + .2;
                    }
                }

                // Reverse input order within this timestamp, never the chart itself.
                for (int offset = 0; offset < end - start; offset++)
                {
                    int index = reverseChords ? end - 1 - offset : start + offset;
                    var note = chart[index];
                    Assert.IsFalse(game.Complete);
                    Assert.AreEqual(Judgment.Pending, game.GetJudgment(index));
                    Assert.AreEqual(index, game.Hit(note.Zone, hitTime),
                        "Pulse note {0}, zone {1}, time {2}s.", index, note.Zone, hitTime);
                    Assert.AreEqual(Judgment.Perfect, game.GetJudgment(index));
                    int hits = start + offset + 1;
                    Assert.AreEqual(hits, game.PerfectCount);
                    Assert.AreEqual(0, game.GoodCount);
                    Assert.AreEqual(0, game.MissCount);
                    Assert.AreEqual(hits, game.Combo);
                    Assert.AreEqual(hits * 1000000 / chart.Length, game.Score);
                    Assert.AreEqual(hits == chart.Length, game.Complete);
                    if (hits < end)
                    {
                        int next = reverseChords ? index - 1 : index + 1;
                        Assert.AreEqual(Judgment.Pending, game.GetJudgment(next));
                    }
                    else if (end < chart.Length)
                        Assert.AreEqual(Judgment.Pending, game.GetJudgment(end));
                }
                start = end;
            }

            Assert.IsTrue(sawChord, "Pulse must exercise simultaneous notes.");
            AssertFinalResults();
            if (quantizeToPcm) game.Advance(frameEnd);
            game.Advance(duration + 1);
            AssertFinalResults();

            void AssertFinalResults()
            {
                Assert.IsTrue(game.Complete);
                Assert.AreEqual(40, game.PerfectCount);
                Assert.AreEqual(0, game.GoodCount);
                Assert.AreEqual(0, game.MissCount);
                Assert.AreEqual(40, game.Combo);
                Assert.AreEqual(1000000, game.Score);
                for (int i = 0; i < chart.Length; i++)
                    Assert.AreEqual(Judgment.Perfect, game.GetJudgment(i));
            }
        }

        [Test]
        public void PulseCompletesWithEveryNoteMissedExactlyOnce()
        {
            var chart = SimaiChart.Parse(File.ReadAllText(PulseChartPath));
            Assert.AreEqual(40, chart.Length);
            var game = Session(chart);
            double expiredAt = chart[chart.Length - 1].Seconds + .110001;
            Assert.IsFalse(game.Complete);
            Assert.AreEqual(0, game.MissCount);

            game.Advance(expiredAt);
            AssertAllMissed();

            game.Advance(expiredAt);
            game.Advance(expiredAt + 1);
            AssertAllMissed();

            for (int zone = 0; zone < 8; zone++)
                Assert.AreEqual(-1, game.Hit(zone, expiredAt + 1));
            AssertAllMissed();
            game.Advance(expiredAt + 2);
            AssertAllMissed();

            void AssertAllMissed()
            {
                Assert.IsTrue(game.Complete);
                Assert.AreEqual(chart.Length, game.MissCount);
                Assert.AreEqual(0, game.PerfectCount);
                Assert.AreEqual(0, game.GoodCount);
                Assert.AreEqual(0, game.Score);
                Assert.AreEqual(0, game.Combo);
                for (int i = 0; i < chart.Length; i++)
                    Assert.AreEqual(Judgment.Miss, game.GetJudgment(i),
                        "Pulse note {0} must remain missed.", i);
            }
        }

        [Test]
        public void PulseMixedPlaythroughRecoversAfterMissedChord()
        {
            var pulse = File.ReadAllText(PulseChartPath);
            var chart = SimaiChart.Parse(pulse);
            Assert.AreEqual(40, chart.Length);
            double duration = PulseAudioTiming(pulse).Duration;
            int last = chart.Length - 1;
            int missed = -1;
            for (int i = 1; i < last; i++)
            {
                if (chart[i].Seconds == chart[i - 1].Seconds &&
                    chart[i].Zone != chart[i - 1].Zone &&
                    chart[i + 1].Seconds > chart[i].Seconds + .110001)
                {
                    missed = i;
                    break;
                }
            }
            Assert.Greater(missed, 0, "Pulse needs a distinct-zone chord with time to expire before the next note.");
            Assert.Less(chart[last].Seconds + .080, duration);

            var snapshot = Array.ConvertAll(chart, note => (note.Zone, note.Seconds));
            var game = Session(chart);
            for (int i = 0; i < chart.Length; i++)
            {
                if (i > 0)
                    Assert.GreaterOrEqual(chart[i].Seconds, chart[i - 1].Seconds);
                Assert.IsFalse(game.Complete);
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(i));
                if (i == missed)
                {
                    double deadline = chart[i].Seconds + .110;
                    game.Advance(deadline);
                    Assert.AreEqual(Judgment.Perfect, game.GetJudgment(i - 1));
                    Assert.AreEqual(Judgment.Pending, game.GetJudgment(i));
                    Assert.AreEqual(0, game.MissCount);
                    Assert.AreEqual(i, game.Combo);
                    Assert.AreEqual(i * 25000, game.Score);

                    game.Advance(deadline + .000001);
                    AssertExpiredChord();
                    game.Advance(deadline + .000001);
                    AssertExpiredChord();
                    continue;
                }

                // Delay only the final input so no earlier hit can be reordered.
                double time = chart[i].Seconds + (i == last ? .080 : 0);
                Assert.AreEqual(i, game.Hit(chart[i].Zone, time));
                Assert.AreEqual(i == last ? Judgment.Good : Judgment.Perfect,
                    game.GetJudgment(i), "Pulse note {0}.", i);
                Assert.AreEqual(i < missed ? i + 1 : i - missed, game.Combo);
                Assert.AreEqual(i < missed ? 0 : 1, game.MissCount);
                Assert.AreEqual(i == last, game.Complete);
            }

            AssertFinalResults();
            game.Advance(duration);
            AssertFinalResults();
            game.Advance(duration + 1);
            AssertFinalResults();
            AssertChartUnchanged();

            var retry = Session(chart);
            Assert.IsFalse(retry.Complete);
            Assert.AreEqual(0, retry.Score);
            Assert.AreEqual(0, retry.Combo);
            Assert.AreEqual(0, retry.PerfectCount);
            Assert.AreEqual(0, retry.GoodCount);
            Assert.AreEqual(0, retry.MissCount);
            for (int i = 0; i < snapshot.Length; i++)
                Assert.AreEqual(Judgment.Pending, retry.GetJudgment(i));
            AssertFinalResults();

            for (int i = 0; i < snapshot.Length; i++)
            {
                var note = snapshot[i];
                Assert.AreEqual(i, retry.Hit(note.Zone, note.Seconds));
                Assert.AreEqual(Judgment.Perfect, retry.GetJudgment(i));
                Assert.AreEqual(i + 1, retry.PerfectCount);
                Assert.AreEqual(i + 1, retry.Combo);
                Assert.AreEqual((i + 1) * 25000, retry.Score);
                Assert.AreEqual(i == last, retry.Complete);
            }
            Assert.AreEqual(0, retry.GoodCount);
            Assert.AreEqual(0, retry.MissCount);
            Assert.AreEqual(40 * 25000, retry.Score);
            Assert.AreEqual(40, retry.Combo);
            Assert.IsTrue(retry.Complete);
            AssertFinalResults();
            AssertChartUnchanged();

            void AssertChartUnchanged()
            {
                for (int i = 0; i < snapshot.Length; i++)
                {
                    Assert.AreEqual(snapshot[i].Zone, chart[i].Zone, "Pulse zone at note {0}.", i);
                    Assert.AreEqual(snapshot[i].Seconds, chart[i].Seconds, "Pulse time at note {0}.", i);
                }
            }

            void AssertExpiredChord()
            {
                Assert.AreEqual(Judgment.Perfect, game.GetJudgment(missed - 1));
                Assert.AreEqual(Judgment.Miss, game.GetJudgment(missed));
                Assert.AreEqual(Judgment.Pending, game.GetJudgment(missed + 1));
                Assert.AreEqual(missed, game.PerfectCount);
                Assert.AreEqual(0, game.GoodCount);
                Assert.AreEqual(1, game.MissCount);
                Assert.AreEqual(missed * 25000, game.Score);
                Assert.AreEqual(0, game.Combo);
                Assert.IsFalse(game.Complete);
            }

            void AssertFinalResults()
            {
                Assert.IsTrue(game.Complete);
                Assert.AreEqual(38, game.PerfectCount);
                Assert.AreEqual(1, game.GoodCount);
                Assert.AreEqual(1, game.MissCount);
                Assert.AreEqual(38 * 25000 + 15000, game.Score);
                Assert.AreEqual(last - missed, game.Combo);
                for (int i = 0; i < chart.Length; i++)
                {
                    var expected = i == missed ? Judgment.Miss :
                        i == last ? Judgment.Good : Judgment.Perfect;
                    Assert.AreEqual(expected, game.GetJudgment(i), "Pulse note {0}.", i);
                }
            }
        }

        [Test]
        public void PulseDelayedBatchesPreserveEveryJudgmentAndScore()
        {
            var chart = SimaiChart.Parse(File.ReadAllText(PulseChartPath));
            Assert.AreEqual(40, chart.Length);
            var game = Session(chart);
            int next = 0;
            int perfect = 0;
            int good = 0;
            double previous = 0;
            bool sawChord = false;
            bool sawDelayedBatch = false;

            // Give simultaneous notes identical capture times, independent of delivery time.
            static bool IsGood(TapNote note) => (int)note.Seconds % 2 != 0;

            for (double frameEnd = chart[0].Seconds + 1; next < chart.Length; frameEnd += 1)
            {
                int start = next;
                while (next < chart.Length)
                {
                    var note = chart[next];
                    bool expectGood = IsGood(note);
                    double captured = note.Seconds - (expectGood ? .080 : .020);
                    if (captured > frameEnd) break;
                    Assert.GreaterOrEqual(captured, previous);
                    if (next > start && note.Seconds == chart[next - 1].Seconds)
                    {
                        Assert.AreEqual(previous, captured);
                        Assert.AreNotEqual(chart[next - 1].Zone, note.Zone);
                        sawChord = true;
                    }
                    if (note.Seconds > chart[start].Seconds && frameEnd > note.Seconds + .110)
                        sawDelayedBatch = true;
                    previous = captured;

                    Assert.IsFalse(game.Complete);
                    Assert.AreEqual(Judgment.Pending, game.GetJudgment(next));
                    Assert.AreEqual(next, game.Hit(note.Zone, captured),
                        "Pulse note {0} captured at {1}s, delivered at {2}s.", next, captured, frameEnd);
                    Assert.AreEqual(expectGood ? Judgment.Good : Judgment.Perfect,
                        game.GetJudgment(next), "Pulse note {0}.", next);
                    if (expectGood) good++;
                    else perfect++;
                    next++;
                    AssertProgress();
                }

                // Drain every captured hit before expiring notes, including the final batch.
                game.Advance(frameEnd);
                AssertProgress();
                if (next < chart.Length)
                    Assert.AreEqual(Judgment.Pending, game.GetJudgment(next));
            }

            Assert.IsTrue(sawChord, "Pulse must exercise simultaneous inputs.");
            Assert.IsTrue(sawDelayedBatch, "A batch must span at least two distinct judgment deadlines.");
            Assert.Greater(perfect, 0);
            Assert.Greater(good, 0);
            Assert.AreEqual(40, game.Combo);
            Assert.IsTrue(game.Complete);
            game.Advance(chart[chart.Length - 1].Seconds + 2);
            AssertProgress();
            for (int i = 0; i < chart.Length; i++)
                Assert.AreEqual(IsGood(chart[i]) ? Judgment.Good : Judgment.Perfect,
                    game.GetJudgment(i), "Final judgment for Pulse note {0}.", i);

            void AssertProgress()
            {
                Assert.AreEqual(perfect, game.PerfectCount);
                Assert.AreEqual(good, game.GoodCount);
                Assert.AreEqual(0, game.MissCount);
                Assert.AreEqual(perfect * 25000 + good * 15000, game.Score);
                Assert.AreEqual(next, game.Combo);
                Assert.AreEqual(next == chart.Length, game.Complete);
            }
        }

        [TestCase(30)]
        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void ReplayUsesInputTimeAcrossFrameRates(int hz)
        {
            var chart = SimaiChart.Parse(File.ReadAllText(PulseChartPath));
            Assert.AreEqual(40, chart.Length);
            Assert.AreEqual(2, chart[0].Seconds);
            Assert.AreEqual(17.5, chart[39].Seconds);
            var game = Session(chart);
            int next = 0;
            for (int frame = -hz; frame <= 20*hz; ++frame)
            {
                double now = frame / (double)hz;
                while (next < chart.Length)
                {
                    int index = next;
                    double time = chart[index].Seconds + (index < 4 ? .092 : .043);
                    if (time > now) break;
                    if (index != 6) game.Hit(chart[index].Zone, time);
                    next++;
                }
                game.Advance(now);
            }
            Assert.IsTrue(game.Complete);
            Assert.AreEqual(35, game.PerfectCount);
            Assert.AreEqual(4, game.GoodCount);
            Assert.AreEqual(1, game.MissCount);
            Assert.AreEqual(935000, game.Score);
            var retry = Session(chart);
            foreach (var note in chart) retry.Hit(note.Zone, note.Seconds);
            Assert.AreEqual(1000000, retry.Score);
        }
    }
}
