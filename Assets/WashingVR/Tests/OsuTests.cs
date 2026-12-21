using System;
using NUnit.Framework;
using WashingVR.ChartImport;
using WashingVR.Core;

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
            Assert.AreEqual(NoteKind.Hold, map.Notes[3].Kind);
            Assert.AreEqual(NoteKind.TouchHold, map.Notes[4].Kind);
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
