using System;
using UnityEngine;
using WashingVR.Core;

namespace WashingVR.Rendering
{
    public sealed partial class OrbitView
    {
        static Vector3 Position(TapNote note, float radius, float t)
        {
            var p = note.Point(t);
            return new Vector3(p.X * radius, p.Y * radius, 0);
        }

        void Stroke(Vector3 a, Vector3 b, float width, Color32 color)
        {
            float dx = b.x - a.x, dy = b.y - a.y;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length <= 0) return;
            var side = new Vector3(-dy, dx, 0) * (width / length);
            Quad(a + side, a + side * -1, b + side, b + side * -1, color, color);
        }

        void Track(TapNote note, float r, float width, Color32 tint)
        {
            int segments = note.Shape == SlideShape.Line ? 1 : note.Shape == SlideShape.Fold ? 2 : 48;
            var point = Position(note, r, 0);
            Arc(point, width, width, 0, 360, 24, tint);
            for (int i = 1; i <= segments; ++i)
            {
                var next = Position(note, r, (float)i / segments);
                Stroke(point, next, width, tint);
                Arc(next, width, width, 0, 360, i == segments ? 24 : 12, tint);
                point = next;
            }
        }

        void Slider(TapNote note, float r, double elapsed)
        {
            Track(note, r, .105f * r, Pearl);
            Track(note, r, .094f * r, Purple);
            Track(note, r, .075f * r, new Color32(64, 52, 153, 255));
            Track(note, r, .055f * r, new Color32(43, 39, 114, 255));
            // Arrows preview the path's actual speed during the waiting beat.
            const float spacing = .26f;
            float length = note.Length;
            for (float d = note.ArrowOffset(elapsed, spacing); d < length - .06f; d += spacing)
            {
                if (d <= .1f) continue;
                var tip = Position(note, r, d / length);
                var tail = Position(note, r, (d - .048f) / length);
                var side = new Vector3(tip.y - tail.y, tail.x - tip.x, 0);
                float width = .013f * r;
                Arc(tip, width, width, 0, 360, 10, Pearl);
                for (int direction = -1; direction <= 1; direction += 2)
                {
                    var end = tail + side * direction;
                    Stroke(tip, end, width, Pearl);
                    Arc(end, width, width, 0, 360, 10, Pearl);
                }
            }
        }

        public void Special(TapNote note, float r, float approach, bool started, double elapsed)
        {
            // Bound geometry from dense imported charts on the 16-bit mesh.
            if (vertices.Count > 53000) return;
            bool slide = note.Kind == NoteKind.Slide;
            bool hold = note.Kind == NoteKind.Hold || note.Kind == NoteKind.TouchHold;
            Color32 color = slide ? Cyan : hold ? Rose : note.Kind == NoteKind.Break ? Amber : Mint;
            float t = started ? (float)Math.Clamp((elapsed - note.Delay) / note.Duration, 0, 1) : 0;
            if (slide) Slider(note, r, elapsed - note.Delay);
            var point = Position(note, r, t);
            Arc(point, r * .123f, r * .123f, 0, 360, 36, Ink, Pearl);
            Arc(point, r * .112f, r * .112f, 0, 360, 36, Ink, color);
            Arc(point, r * .121f, r * .012f, 0, 360, 36, Pearl);
            if (hold)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = .027f * r * side;
                    Stroke(point + new Vector3(x, -.05f * r, 0), point + new Vector3(x, .05f * r, 0), .012f * r, Pearl);
                }
            }
            else Arc(point, r * .042f, r * .042f, 0, 360, 20, color);
            float outer = started ? .16f : .14f + .18f * (1 - approach);
            float fraction = started && slide && elapsed < note.Delay ? (float)(1 - elapsed / note.Delay) :
                started && hold ? 1 - t : 1;
            Arc(point, outer * r, .016f * r, 0, 360 * fraction, 48, color);
        }
    }
}
