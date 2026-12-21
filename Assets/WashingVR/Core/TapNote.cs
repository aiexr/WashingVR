using System;
using System.Numerics;

namespace WashingVR.Core
{
    public enum NoteKind { Tap, Hold, Slide, Touch, TouchHold, Break }
    public enum SlideShape { Line, Clockwise, Counterclockwise, Fold }

    // Paths use board radii. Both judgment and rendering sample this same curve.
    public readonly struct TapNote
    {
        public readonly int Zone, EndZone;
        public readonly double Seconds, Duration, Delay;
        public readonly NoteKind Kind;
        public readonly SlideShape Shape;
        public bool Screen => Kind == NoteKind.Touch || Kind == NoteKind.TouchHold;
        public double End => Seconds + Delay + Duration;

        public TapNote(int zone, double seconds, NoteKind kind = NoteKind.Tap, double duration = 0,
            int endZone = 0, double delay = 0, SlideShape shape = SlideShape.Line)
        {
            Zone = zone;
            Seconds = seconds;
            Kind = kind;
            Duration = duration;
            EndZone = endZone;
            Delay = delay;
            Shape = shape;
            if (Screen ? zone < 8 || zone >= 48 : (uint)zone >= 8)
                throw new ArgumentOutOfRangeException(nameof(zone));
            if (!(seconds >= 0 && End < double.PositiveInfinity))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            bool slide = kind == NoteKind.Slide;
            bool sustained = slide || kind == NoteKind.Hold || kind == NoteKind.TouchHold;
            if (sustained ? !(duration > 0) : duration != 0)
                throw new ArgumentOutOfRangeException(nameof(duration));
            if (slide ? !(delay > 0) || (uint)endZone >= 8 : delay != 0)
                throw new ArgumentOutOfRangeException(nameof(delay));
        }

        static Vector2 Polar(double zone, float radius)
        {
            double angle = (zone + .5) * Math.PI / 4;
            return new Vector2((float)Math.Sin(angle), (float)Math.Cos(angle)) * radius;
        }

        int Sweep => Shape == SlideShape.Clockwise ?
            (EndZone - Zone + 7) % 8 + 1 : -((Zone - EndZone + 7) % 8 + 1);

        public float Length => Shape == SlideShape.Line ? Vector2.Distance(Polar(Zone, 1), Polar(EndZone, 1)) :
            Shape == SlideShape.Fold ? 2 : Math.Abs(Sweep) * (float)Math.PI / 4;

        public Vector2 Point(float progress)
        {
            int index = Zone % 8;
            switch (Zone / 8)
            {
                case 1: return Polar(index, .82f);
                case 2: return Polar(index, .45f);
                case 3: return Vector2.Zero;
                case 4: return Polar(index - .5, .93f);
                case 5: return Polar(index - .5, .64f);
            }
            if (Kind != NoteKind.Slide) return Polar(index, 1);
            switch (Shape)
            {
                case SlideShape.Line: return Vector2.Lerp(Polar(Zone, 1), Polar(EndZone, 1), progress);
                case SlideShape.Fold: return progress < .5f ? Polar(Zone, 1 - progress * 2) : Polar(EndZone, progress * 2 - 1);
                default: return Polar(Zone + progress * Sweep, 1);
            }
        }

        public float ArrowOffset(double elapsed, float spacing) =>
            (float)((elapsed * Length / Duration % spacing + spacing) % spacing);
    }
}
