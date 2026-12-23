#nullable enable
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
        public readonly bool Ex;
        public readonly SlideShape Shape;
        readonly SlideRoute? route;
        public bool Screen => Kind == NoteKind.Touch || Kind == NoteKind.TouchHold ||
            (route != null && Zone >= 8);
        public int Spans => route?.Spans ?? 1;
        public int TrackSegments => route?.Segments ?? (Shape == SlideShape.Line ? 1 : Shape == SlideShape.Fold ? 2 : 48);
        public double End => Seconds + Delay + Duration;

        public TapNote(int zone, double seconds, NoteKind kind = NoteKind.Tap, double duration = 0,
            int endZone = 0, double delay = 0, SlideShape shape = SlideShape.Line, SlideRoute? route = null, bool ex = false)
        {
            Zone = zone;
            Seconds = seconds;
            Kind = kind;
            Ex = ex;
            Duration = duration;
            EndZone = endZone;
            Delay = delay;
            Shape = shape;
            this.route = route;
            if (route != null && kind != NoteKind.Slide) throw new ArgumentException(nameof(route));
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

        // Practice runs keep the original geometry, including repeat spans.
        public TapNote Retime(double start, float speed) =>
            new TapNote(Zone, Math.Max(0, Seconds - start) / speed, Kind, Duration / speed,
                EndZone, Delay / speed, Shape, route, Ex);

        static Vector2 Polar(double zone, float radius)
        {
            double angle = (zone + .5) * Math.PI / 4;
            return new Vector2((float)Math.Sin(angle), (float)Math.Cos(angle)) * radius;
        }

        int Sweep => Shape == SlideShape.Clockwise ?
            (EndZone - Zone + 7) % 8 + 1 : -((Zone - EndZone + 7) % 8 + 1);

        public float Length => route != null ? route.Length : Shape == SlideShape.Line ? Vector2.Distance(Polar(Zone, 1), Polar(EndZone, 1)) :
            Shape == SlideShape.Fold ? 2 : Math.Abs(Sweep) * (float)Math.PI / 4;

        // Outer heads grow on the inner ring and meet their target on the beat.
        // A screen note closes in place. Its position can be anywhere on the glass.
        public const float SpawnRadius = .25f;
        public static float ApproachRadius(float progress) =>
            SpawnRadius + (1 - SpawnRadius) * Math.Clamp(progress, 0, 1);
        public Vector2 ApproachPoint(float progress) => Screen ? Point(0) : Point(0) * ApproachRadius(progress);

        public Vector2 Point(float progress)
        {
            if (route != null)
            {
                float span = Math.Clamp(progress, 0, 1) * Spans;
                int pass = Math.Min((int)span, Spans - 1);
                return TrackPoint(span - pass, (pass & 1) != 0);
            }
            return TrackPoint(progress);
        }

        public Vector2 TrackVertex(int index) => route?.Vertex(index) ?? TrackPoint((float)index / TrackSegments);

        public Vector2 TrackPoint(float progress, bool reverse = false)
        {
            if (route != null) return route.Point(reverse ? 1 - progress : progress);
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
            (float)((elapsed * Length * Spans / Duration % spacing + spacing) % spacing);
    }
}
