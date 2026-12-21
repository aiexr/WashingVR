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
            Assert.AreEqual(30, row.LostPercent(game.NoteCount));
            Assert.AreEqual(700000, game.Score);
            Assert.AreEqual("C", game.Rank);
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
