#nullable enable
using System;
using System.Numerics;

namespace WashingVR.Core
{
    public enum Judgment { Pending, Perfect, Good, Miss }

    // All arithmetic at judgment boundaries uses integer microseconds. Callers
    // provide song-relative input timestamps, never a rendered frame number.
    public sealed class TapSession
    {
        readonly TapNote[] notes;
        readonly Judgment[] results;
        readonly bool[] paired;
        readonly long totalWeight;
        long earned;
        readonly long perfect, good, firstPlayable;
        int first;
        long watermark = long.MinValue;

        // A sustained head makes contact immediately, but is only scored at the end.
        // Progress locates the impact on the route. Controller -1 means visual feedback only.
        // Pairing follows the original head even when a hold or slide ends on a different beat.
        public event Action<TapNote, float, Judgment, int, bool>? Feedback;

        public Judgment LastJudgment { get; private set; }
        public TimingGrade LastGrade { get; private set; }
        public int LastTiming { get; private set; } // -1 fast, +1 late, 0 unmarked
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int Fast { get; private set; }
        public int Late { get; private set; }
        public int NoteCount => notes.Length;
        readonly TimingRow[] rows = new TimingRow[6];
        public TimingRow Row(NoteKind kind) => rows[(int)kind];
        bool HasScreenNotes { get; }
        // Left hand, right hand and desktop pointer each own at most one trace.
        sealed class Trace
        {
            public int Index = -1, Controller = -1;
            public long Hit, LastContact, PreviousTime;
            public int Cleared, Steps;
            public Vector2 Previous;
            public bool Finger;
            public long Grace => Finger ? 140000 : 80000;
        }
        readonly Trace[] traces = { new Trace(), new Trace(), new Trace() };
        readonly long[] starts;
        int expiry;
        public int PerfectCount { get; private set; }
        public int GoodCount { get; private set; }
        public int MissCount { get; private set; }
        public int Score => (int)(earned / totalWeight);
        public string Rank => Score >= 1000000 ? "SSS" : Score >= 980000 ? "SS" :
            Score >= 950000 ? "S" : Score >= 900000 ? "A" : Score >= 800000 ? "B" : Score >= 700000 ? "C" : "D";
        public bool Complete => PerfectCount + GoodCount + MissCount == notes.Length;

        static long Micros(double time) => checked((long)Math.Round(time * 1000000, MidpointRounding.AwayFromZero));
        static int Weight(NoteKind kind) => kind == NoteKind.Break ? 5 : 1;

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
            paired = new bool[notes.Length];
            starts = new long[notes.Length];
            Array.Fill(starts, long.MinValue);
            foreach (var note in notes)
            {
                totalWeight += Weight(note.Kind);
                HasScreenNotes |= note.Screen;
            }
            for (int i = 0; i < rows.Length; i++) rows[i] = new TimingRow(Weight((NoteKind)i), totalWeight);
            // Group heads once so hitting one note never recolors its partner.
            for (int i = 1; i < notes.Length; ++i)
            {
                if (notes[i].Seconds < notes[i-1].Seconds) throw new ArgumentException("Unsorted chart");
                if (Micros(notes[i].Seconds) == Micros(notes[i-1].Seconds))
                    paired[i] = paired[i - 1] = true;
            }
        }

        public bool InCountIn(double songSeconds) => Micros(songSeconds) < firstPlayable;

        public Judgment GetJudgment(int index) => results[index];
        public bool IsPaired(int index) => paired[index];

        public bool Tracing(int hand) => traces[hand].Index >= 0;
        public bool Started(int index) => starts[index] != long.MinValue;
        public double StartTime(int index) => Started(index) ? starts[index] / 1000000.0 : notes[index].Seconds;

        // Resolve a physical sensor to a pending chart head. C1 and C2 share C.
        public int ScreenNote(int sensor, double seconds)
        {
            if (!HasScreenNotes || sensor < 8) return -1;
            long now = Micros(seconds);
            for (int i = first; i < notes.Length; ++i)
            {
                var note = notes[i];
                long delta = Micros(note.Seconds) - now;
                if (delta > good) break;
                if (note.Screen && delta >= -good && results[i] == Judgment.Pending && !Started(i) &&
                    (note.Zone == sensor || (sensor == 24 && note.Zone / 8 == 3))) return note.Zone;
            }
            return -1;
        }

        // An input can claim only one note. Equal distances favor the older note.
        public int Hit(int zone, double songSeconds, int hand = -1, int controller = -1, bool finger = false)
        {
            if ((uint)zone >= 48) return -1;
            long now = Micros(songSeconds);
            if (now < watermark) return -1;
            Expire(now);
            int best = -1;
            long nearest = good + 1;
            for (int i = first; i < notes.Length; ++i)
            {
                long delta = Micros(notes[i].Seconds) - now;
                if (delta > good) break;
                if (notes[i].Zone != zone || results[i] != Judgment.Pending || Started(i) || Math.Abs(delta) >= nearest) continue;
                best = i;
                nearest = Math.Abs(delta);
            }
            if (best < 0) return -1;
            if (notes[best].Duration > 0)
            {
                if ((uint)hand >= traces.Length || traces[hand].Index >= 0) return -1;
                var trace = traces[hand];
                trace.Index = best;
                trace.Controller = controller;
                trace.Hit = now;
                trace.Finger = finger;
                trace.Cleared = trace.Steps = 0;
                if (notes[best].Kind == NoteKind.Slide)
                {
                    var slide = notes[best];
                    trace.Steps = Math.Max(2, (int)Math.Ceiling(slide.Length / .34f)) * slide.Spans;
                    trace.Previous = slide.Point(0);
                    trace.PreviousTime = long.MinValue / 2;
                }
                trace.LastContact = now + Micros(notes[best].Delay);
                starts[best] = now;
                Feedback?.Invoke(notes[best], 0, Judgment.Pending, controller, paired[best]);
            }
            else Award(best, now, controller);
            return best;
        }

        void Award(int best, long now, int controller)
        {
            long nearest = Math.Abs(now - Micros(notes[best].Seconds));
            // EX forgives timing within the hit window, never a missing head or dropped trace.
            long graded = notes[best].Ex ? 0 : nearest;
            if (graded <= perfect)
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
            earned += Weight(notes[best].Kind) * (LastJudgment == Judgment.Perfect ? 1000000L : 600000L);
            LastGrade = Row(notes[best].Kind).Record(graded, perfect, good);
            LastTiming = nearest > perfect / 2 ? Math.Sign(now - Micros(notes[best].Seconds)) : 0;
            if (LastTiming < 0) Fast++;
            if (LastTiming > 0) Late++;
            ++Combo;
            MaxCombo = Math.Max(Combo, MaxCombo);
            Feedback?.Invoke(notes[best], 1, LastJudgment, controller, paired[best]);
        }

        void Miss(int i, float progress = 0)
        {
            results[i] = LastJudgment = Judgment.Miss;
            LastGrade = TimingGrade.Miss;
            LastTiming = 0;
            ++MissCount;
            Row(notes[i].Kind).Miss++;
            Combo = 0;
            Feedback?.Invoke(notes[i], progress, LastJudgment, -1, paired[i]);
        }

        const long SlideLate = 200000;

        // The star is a timing guide. Sweep ordered regions of the route, including
        // every turnaround. A lift or brief tracking gap preserves cleared regions.
        void FollowSlide(Trace trace, TapNote note, Vector2 point, bool down, long now)
        {
            long start = trace.Hit + Micros(note.Delay);
            long end = start + Micros(note.Duration);
            if (now < start - Math.Min(150000, Micros(note.Delay) / 2)) return;
            if (down && now <= end + SlideLate && trace.Cleared < trace.Steps)
            {
                Vector2 delta = point - trace.Previous;
                float length2 = delta.LengthSquared();
                // Only interpolate contiguous samples. A jump straight to the
                // destination must not clear an untouched path.
                bool sweep = now >= trace.PreviousTime && now - trace.PreviousTime <= 80000 &&
                    length2 > 0 && length2 <= 1;
                int perPass = trace.Steps / note.Spans;
                float radius = Math.Min(.31f, note.Length * .38f);
                float along = 0;
                // Tolerate one missed region between samples. Never skip the
                // turnaround or jump straight to the end of a short slide.
                for (int step = trace.Cleared + 1; step <= trace.Steps; ++step)
                {
                    var target = note.Point((float)step / trace.Steps);
                    if (sweep) along = Math.Clamp(Vector2.Dot(target - trace.Previous, delta) / length2, along, 1);
                    var nearest = sweep ? trace.Previous + delta * along : point;
                    if (Vector2.DistanceSquared(nearest, target) > radius * radius)
                    {
                        if (step != trace.Cleared + 1 || step % perPass == 0 ||
                            (step + 1) % perPass == 0 || perPass < 4) break;
                        continue;
                    }
                    trace.Cleared = step;
                    if (step % perPass == 0) break;
                }
                trace.Previous = point;
            }
            trace.PreviousTime = down ? now : long.MinValue / 2;
            if (now >= end && trace.Cleared == trace.Steps)
                Award(trace.Index, trace.Hit, trace.Controller);
            else if (now > end + SlideLate)
                Miss(trace.Index, (float)trace.Cleared / trace.Steps);
            else return;
            trace.Index = -1;
        }

        public float SlideProgress(int index)
        {
            foreach (var trace in traces)
                if (trace.Index == index && trace.Steps > 0) return (float)trace.Cleared / trace.Steps;
            return 0;
        }

        // Follow the contact closest to the next region, even when the player
        // rolls from a fingertip to the palm during a slide.
        public Vector2 TraceTarget(int hand, out int lane)
        {
            var trace = traces[hand];
            var note = notes[trace.Index];
            lane = note.Kind == NoteKind.Hold ? note.Zone : -1;
            return note.Point(trace.Steps == 0 ? 0 : Math.Min(1, (trace.Cleared + 1f) / trace.Steps));
        }

        public void Follow(int hand, Vector2 position, bool down, double seconds, int glassLane = -1,
            bool sameContact = true)
        {
            var trace = traces[hand];
            int i = trace.Index;
            if (i < 0) return;
            var note = notes[i];
            long now = Micros(seconds);
            if (note.Kind == NoteKind.Slide)
            {
                if (!sameContact) trace.PreviousTime = long.MinValue / 2;
                FollowSlide(trace, note, position, down, now);
                return;
            }
            long start = trace.Hit;
            if (now < start) return;
            long end = Micros(note.End);
            float t = Math.Min(1, (float)(now - start) / Micros(note.Duration));
            if (now - trace.LastContact > trace.Grace)
                Miss(i, t);
            else if (down && (Vector2.DistanceSquared(position, note.Point(t)) <= .22f * .22f ||
                (note.Screen && CabinetSize.TouchZone(position) == CabinetSize.TouchZone(note.Point(0))) ||
                (note.Kind == NoteKind.Hold && (glassLane == note.Zone || CabinetSize.ButtonZone(position) == note.Zone))))
            {
                trace.LastContact = now;
                if (now < end) return;
                Award(i, trace.Hit, trace.Controller);
            }
            else if (now >= end && trace.LastContact >= end - Math.Min(trace.Finger ? 95000 : 35000, Micros(note.Duration) / 4))
                Award(i, trace.Hit, trace.Controller);
            else return;
            trace.Index = -1;
        }

        public void Advance(double songSeconds) => Expire(Micros(songSeconds));

        void Expire(long now)
        {
            if (now < watermark) return;
            watermark = now;
            foreach (var trace in traces)
            {
                if (trace.Index < 0) continue;
                var note = notes[trace.Index];
                if (trace.Steps > 0)
                {
                    long end = trace.LastContact + Micros(note.Duration);
                    if (now > end + SlideLate || (now >= end && trace.Cleared == trace.Steps))
                        FollowSlide(trace, note, default, false, now);
                    continue;
                }
                if (now - trace.LastContact <= trace.Grace) continue;
                long elapsed = now - trace.Hit - Micros(note.Delay);
                Miss(trace.Index, Math.Clamp((float)elapsed / Micros(note.Duration), 0, 1));
                trace.Index = -1;
            }
            while (expiry < notes.Length && Micros(notes[expiry].Seconds) + good < now)
            {
                if (results[expiry] == Judgment.Pending && !Started(expiry)) Miss(expiry);
                ++expiry;
            }
            while (first < notes.Length && results[first] != Judgment.Pending) ++first;
        }
    }
}
