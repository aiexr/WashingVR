using System;
using System.Numerics;
using NUnit.Framework;
using WashingVR.ChartImport;
using WashingVR.Core;
using WashingVR.Gameplay;

namespace WashingVR.Tests
{
    public sealed class OsuTests
    {
        const string Header = "osu file format v14\n[General]\nAudioFilename: demo.ogg\n";
        const string Mania = Header + "Mode: 3\n[Difficulty]\nCircleSize:4\n[HitObjects]\n";

        [Test]
        public void ManiaKeepsChordsAndHoldTimes()
        {
            var map = new OsuMap(Mania + "0,192,1234,5,0\n512,192,1234,128,0,1984:0:0:0:0:");
            Assert.AreEqual("demo.ogg", map.Audio);
            Assert.AreEqual(2, map.Notes.Length);
            Assert.AreNotEqual(map.Notes[0].Zone, map.Notes[1].Zone);
            Assert.AreEqual(1.234, map.Notes[0].Seconds);
            Assert.AreEqual(1.984, map.Notes[1].End, .00001);
            Assert.AreEqual(NoteKind.Hold, map.Notes[1].Kind);
        }

        [Test]
        public void StandardHonorsTempoAndSliderVelocity()
        {
            var map = new OsuMap(Header + "Mode: 0\n[Difficulty]\nSliderMultiplier:1.5\n" +
                "[TimingPoints]\n0,500,4,0,0,90,1,0\n1000,-50,4,0,0,90,0,0\n3000,400,4,0,0,90,1,0\n" +
                "[HitObjects]\n256,192,500,1,0\n20,260,1000,2,0,L|460:60,1,600\n" +
                "20,260,3000,2,0,L|460:60,1,600\n20,260,5000,2,0,L|460:60,2,150\n256,192,6500,8,0,8000");
            Assert.AreEqual(NoteKind.Touch, map.Notes[0].Kind);
            Assert.AreEqual(NoteKind.Slide, map.Notes[1].Kind);
            Assert.AreEqual(.5, map.Notes[1].Delay);
            Assert.AreEqual(2, map.Notes[1].End);
            Assert.AreEqual(.4, map.Notes[2].Delay);
            Assert.AreEqual(4.6, map.Notes[2].End, .00001);
            Assert.AreEqual(NoteKind.Slide, map.Notes[3].Kind);
            Assert.AreEqual(2, map.Notes[3].Spans);
            Assert.AreEqual(5.8, map.Notes[3].End, .00001);
            Assert.AreEqual(map.Notes[3].Point(0), map.Notes[3].Point(1));
            Assert.AreEqual(NoteKind.TouchHold, map.Notes[4].Kind);
        }

        static TapNote StandardSlider(string path, int spans = 1, int length = 256)
        {
            var map = new OsuMap(Header + "Mode: 0\n[Difficulty]\nSliderMultiplier:1\n" +
                "[TimingPoints]\n0,500,4,0,0,90,1,0\n[HitObjects]\n" +
                $"256,192,1000,2,0,{path},{spans},{length}");
            return map.Notes[0];
        }

        [TestCase("L|512:192", 160, .625)]
        [TestCase("L|288:192", 192, .75)]
        public void DeclaredLengthTrimsAndExtends(string path, int length, double x)
        {
            var note = StandardSlider(path, length: length);
            Assert.AreEqual(NoteKind.Slide, note.Kind);
            Assert.IsTrue(note.Screen);
            Assert.AreEqual(Vector2.Zero, note.Point(0));
            Assert.AreEqual(x, note.Point(1).X, .0001);
            Assert.AreEqual(x / 2, note.Point(.5f).X, .0001);
            Assert.AreEqual(1 + length * .005, note.End, .00001);
        }

        [TestCase("L|384:64|512:192", .49)]
        [TestCase("B|384:64|512:192", .24)]
        [TestCase("B|384:64|384:64|512:192", .49)]
        [TestCase("P|384:64|512:192", .49)]
        [TestCase("C|384:64|512:192", .49)]
        public void CurveFollowsAnchorsAndFitsCabinet(string path, double minHeight)
        {
            var note = StandardSlider(path, length: 410);
            float height = 0;
            for (int i = 0; i <= 200; ++i)
            {
                var point = note.Point(i / 200f);
                height = Math.Max(height, point.Y);
                Assert.LessOrEqual(point.Length(), 1.00001f);
            }
            Assert.Greater(height, minHeight);
        }

        [Test]
        public void TightBendKeepsItsApexAndGentleBendStaysSmooth()
        {
            var arc = StandardSlider("P|384:64|512:192", length: 402);
            var gentle = StandardSlider("B|384:150|512:192", length: 260);
            Assert.LessOrEqual(arc.TrackSegments, 5);
            Assert.GreaterOrEqual(arc.TrackSegments, 2);
            Assert.Greater(gentle.TrackSegments, arc.TrackSegments);
            Assert.AreEqual(.5f, arc.Point(.5f).Y, .002f);
            Assert.AreEqual(3.01, arc.End, .0001);
            float distance = 0;
            for (int i = 1; i <= arc.TrackSegments; ++i)
            {
                distance += Vector2.Distance(arc.TrackVertex(i - 1), arc.TrackVertex(i));
                Assert.Less(Vector2.Distance(arc.TrackVertex(i), arc.Point(distance / arc.Length)), .0001f);
            }
        }

        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void ReversingSliderCanBeFollowedFromCenter(int fps)
        {
            var note = StandardSlider("P|352:96|448:192", 2, 302);
            Assert.AreEqual(.5, note.Delay);
            Assert.AreEqual(4.02, note.End, .0001);
            Assert.AreEqual(note.Point(.25f), note.Point(.75f));
            Assert.AreEqual(note.TrackPoint(1), note.Point(.5f));
            var single = StandardSlider("P|352:96|448:192", 1, 302);
            Assert.AreEqual(single.Length, note.Length);
            Assert.AreEqual(.01 * note.Length * 2 / note.Duration, note.ArrowOffset(.01, .26f), .00001);
            var session = new TapSession(new[] { note }, .045, .11);
            var input = new StrikeInput();
            input.Reset(session);
            for (int frame = 0; frame <= 5 * fps; ++frame)
            {
                double now = frame / (double)fps;
                float t = (float)Math.Clamp((now - note.Seconds - note.Delay) / note.Duration, 0, 1);
                var p = note.Point(t);
                input.Pointer(p.X, p.Y, now >= note.Seconds && now < note.End + .03, now);
                input.Advance(now);
                if (now < note.End) Assert.IsFalse(session.Complete);
            }
            Assert.AreEqual(1, session.Row(NoteKind.Slide).Critical);
            Assert.AreEqual(1000000, session.Score);
        }

        [Test]
        public void ShortSliderStaysOnItsTouchTarget()
        {
            var note = StandardSlider("L|352:192", length: 80);
            Assert.AreEqual(NoteKind.TouchHold, note.Kind);
            Assert.AreEqual(.4, note.Duration);
            Assert.AreEqual(Vector2.Zero, note.Point(0));
        }

        [TestCase("Q|500:0")]
        [TestCase("L|no:point|400:200")]
        [TestCase("B|256:192")]
        [TestCase("P|NaN:1|100:100")]
        public void InvalidPathsFailImport(string path)
        {
            Assert.Throws<FormatException>(() => StandardSlider(path));
        }

        [TestCase("32,192,0,1,0\n176,192,0,1,0\n412,192,0,1,0")]
        [TestCase("32,192,1000,128,0,900:0:0:0:0:")]
        [TestCase("32,192,500,2,0")]
        public void RejectInvalidOrUnplayableMaps(string objects)
        {
            Assert.Catch<Exception>(() => new OsuMap(Mania + objects));
        }
    }
}
