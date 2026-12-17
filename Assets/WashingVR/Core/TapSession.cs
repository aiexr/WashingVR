using System;

namespace WashingVR.Core
{
    public enum Judgment { Pending, Perfect, Good, Miss }

    public readonly struct TapNote
    {
        public readonly int Zone;
        public readonly double Seconds;

        public TapNote(int zone, double seconds)
        {
            if ((uint)zone >= 8) throw new ArgumentOutOfRangeException(nameof(zone));
            if (!(seconds >= 0 && seconds < double.PositiveInfinity))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            Zone = zone;
            Seconds = seconds;
        }
    }

    // All arithmetic at judgment boundaries uses integer microseconds. Callers
    // provide song-relative input timestamps, never a rendered frame number.
    public sealed class TapSession
    {
        readonly TapNote[] notes;
        readonly Judgment[] results;
        readonly long perfect, good, firstPlayable;
        int first;
        long watermark = long.MinValue;

        public Judgment LastJudgment { get; private set; }
        public int Combo { get; private set; }
        public int PerfectCount { get; private set; }
        public int GoodCount { get; private set; }
        public int MissCount { get; private set; }
        public int Score => (int)((PerfectCount * 1000000L + GoodCount * 600000L) / notes.Length);
        public bool Complete => PerfectCount + GoodCount + MissCount == notes.Length;

        static long Micros(double time) => checked((long)Math.Round(time * 1000000, MidpointRounding.AwayFromZero));

        public TapSession(TapNote[] notes, double perfectSeconds, double goodSeconds)
        {
            if (notes == null || notes.Length == 0) throw new ArgumentException("Empty chart", nameof(notes));
            if (!(perfectSeconds > 0 && goodSeconds >= perfectSeconds && goodSeconds < 1))
                throw new ArgumentException("Expected 0 < perfect <= good < 1 second");
            perfect = Micros(perfectSeconds);
            good = Micros(goodSeconds);
            firstPlayable = Micros(notes[0].Seconds) - good;
            this.notes = (TapNote[])notes.Clone();
            results = new Judgment[notes.Length];
            for (int i = 1; i < notes.Length; ++i)
                if (notes[i].Seconds < notes[i-1].Seconds) throw new ArgumentException("Unsorted chart");
        }

        public bool InCountIn(double songSeconds) => Micros(songSeconds) < firstPlayable;

        public Judgment GetJudgment(int index) => results[index];

        // An input can claim only one note. Equal distances favor the older note.
        public int Hit(int zone, double songSeconds)
        {
            if ((uint)zone >= 8) return -1;
            long now = Micros(songSeconds);
            if (now < watermark) return -1;
            Expire(now);
            int best = -1;
            long nearest = good + 1;
            for (int i = first; i < notes.Length; ++i)
            {
                long delta = Micros(notes[i].Seconds) - now;
                if (delta > good) break;
                if (notes[i].Zone != zone || results[i] != Judgment.Pending || Math.Abs(delta) >= nearest) continue;
                best = i;
                nearest = Math.Abs(delta);
            }
            if (best < 0) return -1;
            if (nearest <= perfect)
            {
                results[best] = Judgment.Perfect;
                ++PerfectCount;
            }
            else
            {
                results[best] = Judgment.Good;
                ++GoodCount;
            }
            LastJudgment = results[best];
            ++Combo;
            return best;
        }

        public void Advance(double songSeconds) => Expire(Micros(songSeconds));

        void Expire(long now)
        {
            if (now < watermark) return;
            watermark = now;
            while (first < notes.Length)
            {
                if (results[first] == Judgment.Pending)
                {
                    if (Micros(notes[first].Seconds) + good >= now) break;
                    results[first] = Judgment.Miss;
                    LastJudgment = Judgment.Miss;
                    ++MissCount;
                    Combo = 0;
                }
                ++first;
            }
        }
    }
}
