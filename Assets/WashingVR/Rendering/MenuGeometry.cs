using UnityEngine;

namespace WashingVR.Rendering
{
    public sealed partial class OrbitView
    {
        static readonly Color32 Cyan = new Color32(64, 211, 255, 255);
        static readonly Color32 Purple = new Color32(137, 98, 240, 255);
        static readonly Color32 Rose = new Color32(255, 81, 136, 255);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 start, Color32 end)
        {
            int first = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            colors.Add(start); colors.Add(start); colors.Add(end); colors.Add(end);
            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
            indices.Add(first + 2); indices.Add(first + 1); indices.Add(first + 3);
        }

        public void Band(float scale, int y, int width, int height, Color32 left, Color32 right)
        {
            float dx = width * scale / 2, dy = height * scale / 2;
            var top = new Vector3(dy * .27f, dy, 0);
            var bottom = top * -1;
            var a = new Vector3(-dx, y * scale, 0);
            var b = new Vector3(dx, y * scale, 0);
            Quad(a + top, a + bottom, b + top, b + bottom, left, right);
        }

        // Each track gets a vinyl sleeve made from the same arcs as the board.
        public void Sleeve(float scale, int x, int y, int size, int index, int bpm, bool focus, bool selected)
        {
            var center = new Vector3(x * scale, y * scale, 0);
            float r = size * scale / 2;
            Color32 tint = index == 0 ? Mint : index == 1 ? Cyan : index == 2 ? Rose : Amber;
            Color32 shade = index == 0 ? Cyan : index == 2 ? Amber : Purple;
            void Square(float radius, Color32 from, Color32 to)
            {
                var a = new Vector3(-radius, radius, 0);
                var b = new Vector3(-radius, -radius, 0);
                Quad(center + a, center + b, center + b * -1, center + a * -1, from, to);
            }
            Square(r + scale * (focus ? 12 : 5), focus ? Pearl : tint, focus ? Pearl : shade);
            Square(r, Ink, Ink);
            Square(r * .95f, shade, tint);
            Arc(center, r * .88f, r * .88f, 0, 360, 64, Ink, Rail);
            for (int i = 0; i < 4; i++)
                Arc(center, r * (.81f - i * .09f), r * .012f, 0, 360, 64, new Color32(65, 87, 117, 255));
            for (int i = 0; i < 2; i++)
                Arc(center, r * .86f, r * .40f, 26 + 180 * i, 39, 12, new Color32(186, 246, 255, 48));
            int steps = bpm == 0 ? 8 : bpm / 10;
            for (int i = 0; i < steps; i++)
                Arc(center, r * .76f, r * (i % 3 == 0 ? .22f : .09f), i * 360f / steps, 5, 2, tint);
            Arc(center, r * .42f, r * .42f, 0, 360, 48, tint, shade);
            Arc(center, r * .31f, r * .025f, 0, 360, 36, Pearl);
            Arc(center, r * .13f, r * .13f, 0, 360, 24, Ink);
            if (!selected && !focus) Square(r, new Color32(0, 7, 40, 88), new Color32(0, 7, 40, 66));
        }

        public void Medal(float scale, int y, float earned)
        {
            var center = new Vector3(0, y * scale, 0);
            Arc(center, 188 * scale, 188 * scale, 0, 360, 96, Ink, Purple);
            Arc(center, 171 * scale, 160 * scale, 0, 360, 96, Ink, new Color32(42, 22, 85, 255));
            Arc(center, 180 * scale, 10 * scale, 0, 360 * earned, 96, Rose, Cyan);
            for (int i = 0; i < 24; ++i)
                Arc(center, 160 * scale, (i % 6 == 0 ? 12 : 5) * scale, i * 15 - 4, 8, 3, i % 6 == 0 ? Pearl : Purple);
        }
    }
}
