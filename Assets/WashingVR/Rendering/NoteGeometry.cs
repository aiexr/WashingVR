using System;
using UnityEngine;
using static WashingVR.Rendering.CabinetPalette;
using WashingVR.Core;
using Point2 = System.Numerics.Vector2;

namespace WashingVR.Rendering
{
    public sealed partial class OrbitView
    {
        // Grow out of the inner rail without easing the travel time to the dot.
        static float Entry(float approach)
        {
            float remaining = Math.Max(0, 1 - approach * 5);
            return 1 - remaining * remaining;
        }

        static Vector3 Position(Point2 p, float radius)
        {
            return new Vector3(p.X * radius, p.Y * radius, 0);
        }

        void Stroke(Vector3 a, Vector3 b, float width, Color32 color)
        {
            float dx = b.x - a.x, dy = b.y - a.y;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length <= 0) return;
            var side = new Vector3(-dy, dx, 0) * (width / length);
            Quad(a + side, a + side * -1, b + side, b + side * -1, color);
        }

        void Track(TapNote note, float r, float width, Color32 tint)
        {
            var point = Position(note.TrackVertex(0), r);
            Arc(point, width, width, 0, 360, 24, tint);
            Vector3 side = default;
            for (int i = 1; i <= note.TrackSegments; ++i)
            {
                var next = Position(note.TrackVertex(i), r);
                var edge = new Point2(point.y - next.y, next.x - point.x);
                if (edge.LengthSquared() == 0) continue;
                var normal = Point2.Normalize(edge);
                if (i == 1) side = Position(normal, width);
                var join = Position(normal, width);
                var outgoing = join;
                if (i < note.TrackSegments)
                {
                    var after = Position(note.TrackVertex(i + 1), r);
                    var turn = new Point2(next.y - after.y, after.x - next.x);
                    if (turn.LengthSquared() > 0)
                    {
                        turn = Point2.Normalize(turn);
                        float dot = Point2.Dot(normal, turn);
                        // Share a miter across adjacent strips. Cap hairpins
                        // where the intersection would extend past the board.
                        if (dot > -.5f) outgoing = join = Position(normal + turn, width / (1 + dot));
                        else
                        {
                            Arc(next, width, width, 0, 360, 24, tint);
                            outgoing = Position(turn, width);
                        }
                    }
                }
                Quad(point + side, point + side * -1, next + join, next + join * -1, tint);
                point = next;
                side = outgoing;
            }
            Arc(point, width, width, 0, 360, 24, tint);
        }

        void Slider(TapNote note, float r, double elapsed, bool paired, float entry)
        {
            float widthScale = r * entry;
            Track(note, r, .108f * widthScale, Ink);
            Track(note, r, .098f * widthScale, NoteColor(note.Kind, paired));
            Track(note, r, .074f * widthScale, paired ? Tint(0x75530a) : Tint(0x124782));
            // Arrows preview the path's actual speed during the waiting beat.
            const float spacing = .26f;
            float length = note.Length;
            if (entry < .5f) return;
            double span = Math.Clamp(elapsed / note.Duration, 0, 1) * note.Spans;
            int pass = Math.Min((int)span, note.Spans - 1);
            bool reverse = (pass & 1) != 0;
            // Clear arrows behind the hand, then repopulate on each reversal.
            double covered = (span - pass) * length;
            for (float d = note.ArrowOffset(elapsed, spacing); d < length - .06f; d += spacing)
            {
                if (d <= covered + .1f) continue;
                var tip = Position(note.TrackPoint(d / length, reverse), r);
                var tail = Position(note.TrackPoint((d - .048f) / length, reverse), r);
                var side = new Vector3(tip.y - tail.y, tail.x - tip.x, 0);
                float width = .013f * widthScale;
                Arc(tip, width, width, 0, 360, 10, Pearl);
                for (int direction = -1; direction <= 1; direction += 2)
                {
                    var end = tail + side * direction;
                    Stroke(tip, end, width, Pearl);
                    Arc(end, width, width, 0, 360, 10, Pearl);
                }
            }
        }

        public void Special(TapNote note, float r, float approach, bool started, double elapsed, bool paired = false)
        {
            // Bound geometry from dense imported charts on the 16-bit mesh.
            if (vertices.Count > 53000) return;
            bool slide = note.Kind == NoteKind.Slide;
            bool hold = note.Kind == NoteKind.Hold || note.Kind == NoteKind.TouchHold;
            Color32 color = NoteColor(note.Kind, paired);
            float t = started ? (float)Math.Clamp((elapsed - note.Delay) / note.Duration, 0, 1) : 0;
            float entry = started ? 1 : Entry(approach);
            if (entry <= 0) return;
            if (slide) Slider(note, r, elapsed - note.Delay, paired, entry);
            var point = Position(note.Point(t), r);
            if (!started && !note.Screen && !slide) point = point * (.38f + .62f * approach);
            r *= entry;
            Arc(point, r * .123f, r * .123f, 0, 360, 36, Ink);
            Arc(point, r * .112f, r * .112f, 0, 360, 36, color);
            Arc(point, r * .121f, r * .012f, 0, 360, 36, Pearl);
            Arc(point, r * .082f, r * .082f, 0, 360, 32, Ink);
            if (hold)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = .027f * r * side;
                    Stroke(point + new Vector3(x, -.05f * r, 0), point + new Vector3(x, .05f * r, 0), .012f * r, Pearl);
                }
            }
            else if (note.Kind == NoteKind.Break)
                Arc(point, r * .058f, r * .058f, 0, 360, 4, BreakOrange);
            else Arc(point, r * .042f, r * .042f, 0, 360, 20, color);
            float outer = started ? .16f : .14f + .18f * (1 - approach);
            float fraction = started && slide && elapsed < note.Delay ? (float)(1 - elapsed / note.Delay) :
                started && hold ? 1 - t : 1;
            if (note.Screen && !started)
            {
                // The four gaps close on the beat, even for a stationary center touch.
                float gap = (1 - approach) * 58;
                for (int i = 0; i < 4; ++i)
                    Arc(point, outer * r, .021f * r, 90 * i + gap / 2, 90 - gap, 12, color);
            }
            else if (started || slide)
                Arc(point, outer * r, .016f * r, 0, 360 * fraction, 48, color);
        }
    }
}
