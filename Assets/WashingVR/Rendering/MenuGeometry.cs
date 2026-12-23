#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
#endif
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.Rendering
{
    public sealed partial class OrbitView
    {
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            int first = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int i = 0; i < 4; ++i) colors.Add(color);
            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
            indices.Add(first + 2); indices.Add(first + 1); indices.Add(first + 3);
        }

        public void Dim(float radius, float amount)
        {
            Arc(Vector3.zero, radius * 1.21f, radius * 1.21f, 0, 360, 96, Fade(Charcoal, amount));
        }

        public void Band(float scale, int y, int width, int height, Color32 color)
        {
            float dx = width * scale / 2, dy = height * scale / 2;
            var top = new Vector3(dy * .27f, dy, 0);
            var bottom = top * -1;
            var a = new Vector3(-dx, y * scale, 0);
            var b = new Vector3(dx, y * scale, 0);
            Quad(a + top, a + bottom, b + top, b + bottom, color);
        }

        public void FolderIcon(float scale, int x, int y, bool selected)
        {
            Vector3 P(int u, int v) => new Vector3((x + u) * scale, (y + v) * scale, 0);
            Quad(P(-31, 22), P(-31, -23), P(-6, 22), P(8, -23), Ink);
            Quad(P(-31, 14), P(-31, -23), P(28, 14), P(28, -23), Ink);
            Quad(P(-26, 8), P(-31, -23), P(34, 8), P(28, -23), Ink);
            Quad(P(-22, 4), P(-26, -18), P(28, 4), P(24, -18), selected ? Aqua : Gold);
        }

        public void DropArrow(float scale, int x, int y)
        {
            Vector3 P(int u, int v) => new Vector3((x + u) * scale, (y + v) * scale, 0);
            Stroke(P(-16, 8), P(3, -11), 5 * scale, Ink);
            Stroke(P(-3, -11), P(16, 8), 5 * scale, Ink);
        }

        public void Heart(float scale, int x, int y, bool saved, float size)
        {
            var center = new Vector3(x * scale, y * scale, 0);
            void Fill(float unit, Color32 color)
            {
                Vector3 P(float u, float v) => center + new Vector3(u * unit, v * unit, 0);
                Arc(P(-13, 9), 17 * unit, 17 * unit, 0, 360, 28, color);
                Arc(P(13, 9), 17 * unit, 17 * unit, 0, 360, 28, color);
                Quad(P(0, 16), P(-25, -3), P(25, -3), P(0, -29), color);
            }
            Fill(scale * size, saved ? Vermilion : Ink);
            if (!saved) Fill(scale * size * .70f, Pearl);
        }

        // Each track gets a vinyl sleeve made from the same arcs as the board.
        public void Sleeve(float scale, float x, float y, float size, int index, int bpm, string folder, bool focus, float emphasis, float turn = 0)
        {
            var center = new Vector3(x * scale, y * scale, 0);
            float r = size * scale / 2;
            Color32 tint = index % 3 == 0 ? Aqua : index % 3 == 1 ? Gold : Vermilion;
            void Square(float radius, Color32 color)
            {
                var a = new Vector3(-radius, radius, 0);
                var b = new Vector3(-radius, -radius, 0);
                Quad(center + a, center + b, center + b * -1, center + a * -1, color);
            }
            Square(r + scale * (focus ? 12 : 5) * Mathf.Min(1, size / 216),
                focus ? (Color)Aqua : Color.Lerp(Ink, Pearl, emphasis));
            Square(r, Ink);
#if WASHING_QUEST
            int layer = Covers.Lookup(folder);
            if (layer >= 0)
            {
                coverQuads.Add((vertices.Count,layer));
                Square(r * .96f, Pearl);
            }
            else
#endif
            {
                DrawRecord();
            }
            if (emphasis < 1 && !focus) Square(r, new Color32(16, 20, 22, (byte)(66 * (1 - emphasis))));
            if (size < 150) Square(r + 5 * scale, Fade(Charcoal, 1 - size / 150));

            void DrawRecord()
            {
                Square(r * .96f, tint);
                // Two offset diagonals printed across the jacket, under the vinyl.
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 Corner(float u, float v) => center + new Vector3(u, v, 0) * (side * r);
                    Quad(Corner(-.96f, .26f), Corner(-.96f, .65f),
                        Corner(-.26f, .96f), Corner(-.65f, .96f), Pearl);
                }
                Arc(center, r * .84f, r * .84f, 0, 360, 64, Ink);
                for (int i = 0; i < 4; i++)
                    Arc(center, r * (.78f - i * .09f), r * .012f, 0, 360, 64, Rail);
                for (int i = 0; i < 2; i++)
                    Arc(center, r * .81f, r * .40f, 26 + 180 * i, 39, 12, new Color32(255, 248, 237, 38));
                int steps = bpm == 0 ? 8 : bpm / 10;
                for (int i = 0; i < steps; i++)
                    Arc(center, r * .73f, r * (i % 3 == 0 ? .20f : .08f), turn + i * 360f / steps, 5, 2, tint);
                Arc(center, r * .40f, r * .40f, 0, 360, 48, tint);
                Arc(center, r * .31f, r * .025f, 0, 360, 36, Ink);
                Arc(center, r * .10f, r * .10f, 0, 360, 24, Pearl);
                Arc(center, r * .06f, r * .06f, 0, 360, 20, Ink);
            }
        }

        public void Timeline(float scale, int halfWidth, int y, float fraction)
        {
            Vector3 left = new Vector3(-halfWidth * scale, y * scale, 0);
            Vector3 right = new Vector3(halfWidth * scale, y * scale, 0);
            Vector3 thumb = left + new Vector3(2 * halfWidth * scale * fraction, 0, 0);
            Stroke(left, right, 10 * scale, Rail);
            Stroke(left, thumb, 10 * scale, Aqua);
            for (int i = 0; i <= 10; ++i)
            {
                var mark = left + new Vector3(2 * halfWidth * scale * i / 10, 0, 0);
                Stroke(mark, mark + new Vector3(0, -23 * scale, 0), 2 * scale, Paper);
            }
            Arc(thumb, 36 * scale, 36 * scale, 0, 360, 36, Pearl);
            Arc(thumb, 25 * scale, 25 * scale, 0, 360, 36, Vermilion);
        }

        public void Medal(float scale, int y, float earned)
        {
            var center = new Vector3(0, y * scale, 0);
            Arc(center, 188 * scale, 188 * scale, 0, 360, 96, Charcoal);
            Arc(center, 180 * scale, 10 * scale, 0, 360, 96, Rail);
            Arc(center, 180 * scale, 10 * scale, 0, 360 * earned, 96, Gold);
            for (int i = 0; i < 24; ++i)
                Arc(center, 160 * scale, (i % 6 == 0 ? 12 : 5) * scale, i * 15 - 4, 8, 3, i % 6 == 0 ? Pearl : Rail);
        }
    }
}
