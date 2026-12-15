using System;
using System.IO;
using NUnit.Framework;
using WashingVR.ChartImport;
using WashingVR.Core;

namespace WashingVR.Tests
{
    public sealed class TapTests
    {
        static TapSession Session(params TapNote[] notes) => new TapSession(notes, .045, .110);

        [TestCase(-.110001, Judgment.Pending)]
        [TestCase(-.11, Judgment.Good)]
        [TestCase(-.045, Judgment.Perfect)]
        [TestCase(.045, Judgment.Perfect)]
        [TestCase(.045001, Judgment.Good)]
        [TestCase(.11, Judgment.Good)]
        [TestCase(.110001, Judgment.Miss)]
        public void InclusiveWindows(double offset, Judgment result)
        {
            var game = Session(new TapNote(4, 12));
            game.Hit(4, 12 + offset);
            Assert.AreEqual(result, game.GetJudgment(0));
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
        [TestCase("(120){4}1h[4:1],E")]
        [TestCase("(120){4}1-6[4:1],E")]
        [TestCase("(120){4}1,E,2")]
        [TestCase("1,2,3")]
        public void InvalidAndUnsupportedChartsFail(string text)
        {
            Assert.Throws<FormatException>(() => SimaiChart.Parse(text));
        }

        [Test]
        public void DecodeOriginalPcmAndRejectInvalidPairs()
        {
            var bytes = File.ReadAllBytes("Assets/WashingVR/Resources/WashingVR/Pulse.wav");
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

        [TestCase(30)]
        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void ReplayUsesInputTimeAcrossFrameRates(int hz)
        {
            string path = "Assets/WashingVR/Resources/WashingVR/PulseChart.txt";
            var chart = SimaiChart.Parse(File.ReadAllText(path));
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
