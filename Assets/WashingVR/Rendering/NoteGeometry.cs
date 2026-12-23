using System;
#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
#endif
using static WashingVR.Rendering.CabinetPalette;
using WashingVR.Core;
using WashingVR.Gameplay;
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

        // Keep the head at the button while the tail catches up at the lane's travel speed.
        void Hold(int zone, Vector3 head, Vector3 tail, float r, Color32 color)
        {
            float angle = ZoneCrossing.CenterDegrees(zone);
            void Outline(float radius, float width, Color32 tint)
            {
                Arc(head, radius, width, angle - 90, 180, 18, tint);
                Arc(tail, radius, width, angle + 90, 180, 18, tint);
                var side = Radial(angle + 90) * (radius - width / 2);
                Stroke(head + side, tail + side, width / 2, tint);
                Stroke(head - side, tail - side, width / 2, tint);
            }
            Outline(r * .113f, r * .056f, Ink);
            Outline(r * .105f, r * .040f, color);
            Outline(r * .105f, r * .009f, Pearl);
        }

        void Touch(Vector3 center, float r, float approach, Color32 color, bool hold, float progress)
        {
            // Each hollow panel travels toward the same contact point on the glass.
            float gap = (.012f + .103f * (1 - approach)) * r;
            for (int i = 0; i < 4; ++i)
            {
                var axis = Radial(90 * i);
                var side = Radial(90 * i + 90);
                var origin = center + axis * (gap + .056f * r);
                void Triangle(float size, Color32 tint)
                {
                    var tip = origin - axis * size;
                    var back = origin + axis * (.55f * size);
                    var edge = side * (.96f * size);
                    Quad(tip, tip, back - edge, back + edge, tint);
                }
                Triangle(.067f * r, Ink);
                Triangle(.059f * r, Pearl);
                Triangle(.050f * r, color);
                Triangle(.023f * r, Ink);
            }
            Arc(center, .013f * r, .013f * r, 0, 360, 12, color);
            if (!hold) return;
            float radius = gap + .112f * r;
            Arc(center, radius, .026f * r, 0, 360, 48, Ink);
            Arc(center, radius - .004f * r, .018f * r, 0, 360 * (1 - progress), 48, color);
        }

        void SlideHead(Vector3 center, float r, Color32 color, float angle)
        {
            // A hollow silhouette leaves the lane target visible through the head.
            var a = Radial(angle);
            for (int i = 1; i <= 10; ++i)
            {
                var b = Radial(angle + 36 * i) * (i % 2 == 0 ? 1 : .64f);
                void Band(float inner, float outer, Color32 tint) =>
                    Quad(center + a * (inner * r), center + a * (outer * r),
                         center + b * (inner * r), center + b * (outer * r), tint);
                Band(.061f, .155f, Ink);
                Band(.075f, .142f, color);
                Band(.127f, .142f, Pearl);
                a = b;
            }
        }

        public void SlideArrows(TapNote note, float r, double elapsed, bool paired)
        {
            // Reveal only after contact. Use the same path clock as the moving head.
            float reveal = (float)Math.Clamp(elapsed / Math.Min(.12, note.Delay), 0, 1);
            if (reveal <= 0) return;
            elapsed -= note.Delay;
            const float spacing = .147f;
            float length = note.Length;
            double span = Math.Clamp(elapsed / note.Duration, 0, 1) * note.Spans;
            int pass = Math.Min((int)span, note.Spans - 1);
            bool reverse = (pass & 1) != 0;
            // Clear arrows behind the hand, then repopulate on each reversal.
            double covered = (span - pass) * length;
            Color32 color = Fade(NoteColor(note.Kind, paired), .86f * reveal);
            for (float d = note.ArrowOffset(elapsed, spacing); d < length && vertices.Count < 48000; d += spacing)
            {
                if (d <= covered + .155f) continue;
                var tip = Position(note.TrackPoint(d / length, reverse), r);
                var tail = Position(note.TrackPoint((d - .038f) / length, reverse), r);
                var side = new Vector3(tip.y - tail.y, tail.x - tip.x, 0) * 1.22f;
                var step = (tip - tail) * .78f;
                Quad(tail - side - step, tail - side, tip - step, tip, color);
                Quad(tip - step, tip, tail + side - step, tail + side, color);
            }
        }

        public void Special(TapNote note, float r, float approach, bool started, double elapsed, bool paired,
            float approachSeconds)
        {
            // Bound geometry from dense imported charts on the 16-bit mesh.
            if (vertices.Count > 53000) return;
            float entry = started ? 1 : Entry(approach);
            if (entry <= 0) return;
            Color32 color = NoteColor(note.Kind, paired);
            var point = Position(started ? note.Point(0) : note.ApproachPoint(approach), r);
            float size = r * entry;
            switch (note.Kind)
            {
                case NoteKind.Hold:
                    float tail = (float)Math.Clamp(1 + (elapsed - note.Duration) / approachSeconds, 0, 1);
                    Hold(note.Zone, point, Position(note.ApproachPoint(tail), r), size, color);
                    break;
                case NoteKind.Touch:
                case NoteKind.TouchHold:
                    bool hold = note.Kind == NoteKind.TouchHold;
                    float progress = started && hold ? (float)Math.Clamp(elapsed / note.Duration, 0, 1) : 0;
                    Touch(point, size, started ? 1 : approach, color, hold, progress);
                    break;
                case NoteKind.Slide:
                    float t = started ? (float)Math.Clamp((elapsed - note.Delay) / note.Duration, 0, 1) : 0;
                    float wait = started ? (float)Math.Clamp(elapsed / note.Delay, 0, 1) : 0;
                    if (started && wait < 1)
                        Arc(point, size * .17f, size * .014f, 0, 360 * (1 - wait), 40, color);
                    if (started) point = Position(note.Point(t), r);
                    SlideHead(point, size, color, 72 * (approach + wait + t * note.Spans));
                    break;
                case NoteKind.Break:
                    Ring(point, size, BreakOrange);
                    if (paired) Arc(point, size * .125f, size * .015f, 0, 360, 36, Gold);
                    break;
            }
        }
    }
}
