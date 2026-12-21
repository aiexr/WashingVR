using System;
using System.Collections.Generic;
using UnityEngine;

namespace WashingVR.Rendering
{
    // Two fixed meshes. The room follows recentering only. The cabinet uses
    // board radii as units so the glass always fits the eight strike zones.
    public sealed class ArcadeBooth : IDisposable
    {
        readonly Material paint;
        readonly Transform room, cabinet;
        readonly Mesh shell, machine;
        static readonly int Chase = Shader.PropertyToID("_Chase");
        static readonly int Motion = Shader.PropertyToID("_Motion");

        public ArcadeBooth(Transform trackingSpace, Transform board)
        {
            paint = new Material(Resources.Load<Material>("WashingVR/OrbitInk")) { renderQueue = 2000 };
            paint.SetInt("_WriteDepth", 1);
            room = new GameObject("Night arcade").transform;
            room.SetParent(trackingSpace, false);
            cabinet = new GameObject("Bubble cabinet").transform;
            cabinet.SetParent(board, false);
            shell = Attach(room, BoothGeometry.Room());
            machine = Attach(cabinet, BoothGeometry.Cabinet());
        }

        Mesh Attach(Transform parent, BoothGeometry geometry)
        {
            var mesh = geometry.Build(parent.name);
            parent.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            parent.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return mesh;
        }

        public void Center(Vector3 origin, Quaternion facing)
        {
            room.localPosition = origin;
            room.localRotation = facing;
        }

        public void Resize(float radius) => cabinet.localScale = Vector3.one * radius;

        public void Lights(bool moving, float phase)
        {
            paint.SetFloat(Motion, moving ? 1 : 0);
            paint.SetFloat(Chase, phase);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(shell);
            UnityEngine.Object.Destroy(machine);
            UnityEngine.Object.Destroy(paint);
        }
    }

    // Each wall is drawn facing the player. Positive depth goes away from them.
    sealed class BoothGeometry
    {
        const int Ink = 0x191835, Plum = 0x47345f, Teal = 0x257289, Mint = 0x65f5d4;
        const int Pink = 0xff719a, Cream = 0xffeac0, Gold = 0xffbe55, Ice = 0xd8fff5;
        readonly List<Vector3> positions = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector2> bulbs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        int wall;

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions);
            mesh.SetColors(colors);
            mesh.SetUVs(0, bulbs);
            mesh.SetTriangles(triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        void Point(float x, float y, float z, int color, float phase = -1)
        {
            positions.Add(wall == 1 ? new Vector3(z, y, -x) : wall == 2 ? new Vector3(-x, y, -z) :
                wall == 3 ? new Vector3(-z, y, x) : new Vector3(x, y, z));
            colors.Add(new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255));
            bulbs.Add(new Vector2(phase, phase < 0 ? 0 : 1));
        }

        void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(c); triangles.Add(d); triangles.Add(a);
        }

        // A rounded face with a shaded return. Depth is measured from the front surface.
        void Panel(float x, float y, float z, float w, float h, int color,
            float radius = 0, float depth = 0, int side = Plum, float phase = -1, int edge = -1)
        {
            int steps = radius == 0 ? 1 : radius > .5f ? 24 : 6;
            int center = positions.Count;
            Point(x, y, z, color, phase);
            int stride = depth > 0 ? 2 : 1;
            for (int i = 0; i < 4 * steps; i++)
            {
                int corner = i / steps;
                float a = (corner + i % steps / (float)Math.Max(1, steps - 1)) * Mathf.PI / 2;
                float u = x + (corner == 0 || corner == 3 ? 1 : -1) * (w / 2 - radius) + radius * Mathf.Cos(a);
                float v = y + (corner < 2 ? 1 : -1) * (h / 2 - radius) + radius * Mathf.Sin(a);
                int next = positions.Count;
                Point(u, v, z, edge < 0 ? color : edge, edge < 0 ? phase : -1);
                if (depth > 0) Point(u, v, z + depth, side);
                int last = i == 0 ? center + 1 + (4 * steps - 1) * stride : next - stride;
                triangles.Add(center); triangles.Add(last); triangles.Add(next);
                if (depth > 0) Quad(last, next, next + 1, last + 1);
            }
        }

        void Dot(float x, float y, float z, float radius, int color, float phase = -1) =>
            Panel(x, y, z, radius * 2, radius * 2, color, radius, phase: phase);

        void Spark(float x, float y, float z, float r, int color, float phase)
        {
            int start = positions.Count;
            Point(x, y, z, color, phase);
            for (int i = 0; i < 8; ++i)
            {
                float a = i * Mathf.PI / 4;
                float size = i % 2 == 0 ? r : r * .34f;
                Point(x + .8f * size * Mathf.Sin(a), y + size * Mathf.Cos(a), z, color, phase);
                triangles.Add(start); triangles.Add(start + i + 1); triangles.Add(start + (i + 1) % 8 + 1);
            }
        }

        // Bake soft overhead lighting and a violet bounce into the enamel. The
        // profile turns from a flat center through a quarter-circle to a vertical lip.
        static int Shade(int color, float x, float y, float z)
        {
            float light = Mathf.Max(0, -.48f * x + .72f * y + .5f * z);
            float shine = Mathf.Max(0, -.27f * x + .41f * y + .87f * z);
            shine *= shine; shine *= shine; shine *= shine;
            shine *= shine;
            float diffuse = .38f + .44f * z + .32f * light;
            int Channel(int shift, float bounce) => Math.Min(255,
                (int)(((color >> shift) & 255) * diffuse + 64 * shine + (1 - z) * bounce));
            return Channel(16, 24) << 16 | Channel(8, 12) << 8 | Channel(0, 54);
        }

        void Enamel(float x, float y, float front, float w, float h, float corner, float bevel,
            int tint, float phase = -1)
        {
            bool round = w == h && w == 2 * corner;
            int steps = w > 1 ? 12 : 6;
            int count = 4 * steps;
            int layers = round ? 8 : 4;
            int middle = positions.Count;
            Point(x, y, front, Shade(tint, 0, 0, 1), phase);
            for (int row = 0; row <= layers; row++)
            {
                float slope = (row + .02f) / (layers + .02f) * Mathf.PI / 2;
                float sin = Mathf.Sin(slope), cos = Mathf.Cos(slope);
                float radius = corner - bevel * (1 - sin);
                int first = positions.Count;
                for (int i = 0; i < count; ++i)
                {
                    int q = i / steps;
                    float a = (q + i % steps / (float)(round ? steps : steps - 1)) * Mathf.PI / 2;
                    float u = Mathf.Cos(a), v = Mathf.Sin(a);
                    float dx = (q == 0 || q == 3 ? 1 : -1) * (w / 2 - corner);
                    float dy = (q < 2 ? 1 : -1) * (h / 2 - corner);
                    int color = Shade(tint, u * sin, v * sin, cos);
                    Point(x + dx + u * radius, y + dy + v * radius, front + bevel * (1 - cos), color, phase);
                    int p = first + i, next = first + (i + 1) % count;
                    if (row == 0)
                    {
                        triangles.Add(middle); triangles.Add(p); triangles.Add(next);
                    }
                    else Quad(p - count, next - count, next, p);
                }
            }
        }

        void Dome(float x, float y, float z, float r, int color, float phase = -1) =>
            Enamel(x, y, z, 2 * r, 2 * r, r, r, color, phase);

        void Bezel()
        {
            // Each pair is a radius and a depth behind the strike plane.
            var profile = new (float radius, float z, int color)[] {
                (1.34f, .085f, Ink), (1.331f, .048f, 0x646388), (1.315f, .018f, Cream),
                (1.29f, .003f, Ice), (1.275f, .003f, 0xb5b6d6), (1.249f, .025f, Teal),
                (1.227f, .055f, Ink), (1.215f, .084f, Ink)
            };
            for (int i = 0; i <= 96; i++)
            {
                float a = 2 * Mathf.PI * i / 96;
                float x = Mathf.Cos(a), y = Mathf.Sin(a);
                for (int j = 0; j < profile.Length; j++)
                {
                    var p = profile[j];
                    int n = positions.Count;
                    float direction = j < 4 ? 1 : -1;
                    Point(x * p.radius, y * p.radius, p.z,
                        Shade(p.color, direction * x * .75f, direction * y * .75f, .66f));
                    if (i > 0 && j > 0) Quad(n - profile.Length - 1, n - profile.Length, n, n - 1);
                }
            }
        }

        void Bubble(float x, float y, float z, float r)
        {
            Dot(x, y, z, r, Ice);
            Dot(x, y, z - .004f, r * .87f, 0x54cddd);
            Dot(x - r * .31f, y + r * .4f, z - .008f, r * .25f, Ice);
        }

        public static BoothGeometry Cabinet()
        {
            var g = new BoothGeometry();
            // Recessed pedestal, enamel case and the raised circular gasket.
            g.Panel(0, -5.4f, .23f, 2.54f, 8.2f, Teal, .12f, .43f, Ink);
            g.Panel(0, -.13f, .29f, 3.16f, 4.10f, Plum, .32f, .39f, Ink);
            g.Enamel(0, -.13f, .16f, 3.16f, 4.10f, .32f, .13f, 0xff749b);
            g.Enamel(0, -.12f, .115f, 3.00f, 3.94f, .28f, .06f, Cream);
            g.Enamel(0, -.12f, .085f, 2.89f, 3.82f, .27f, .05f, 0x52c5c2);
            g.Enamel(0, 0, .072f, 2.78f, 3.22f, .26f, .025f, 0x25516d);
            g.Enamel(0, 1.405f, .032f, 1.51f, .23f, .10f, .055f, Ink);
            g.Enamel(0, -1.42f, .024f, 2.57f, .35f, .10f, .05f, Ink);
            g.Bezel();

            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 11; i++)
                {
                    float y = (i - 5) * .17f;
                    float x = s * (1.352f - .315f * y * y);
                    g.Enamel(x, y, .024f, .044f, .123f, .022f, .021f, s < 0 ? Mint : Pink, i * .08f);
                }
                for (int i = 0; i < 5; i++)
                {
                    g.Panel(s * (.86f + i * .088f), 1.37f, .048f, .045f, .18f, Ink, .022f);
                    float lamp = s * (.43f + i * .18f);
                    g.Panel(lamp, 1.66f, .067f, .18f, .18f, Cream, .09f, phase: i * .1f, edge: 0x52c5c2);
                    g.Dot(lamp, 1.66f, .066f, .063f, Teal);
                    g.Dome(lamp, 1.66f, .01f, .056f, i % 2 == 0 ? Gold : Ice, i * .10f);
                }
                for (int i = 0; i < 3; i++)
                    g.Panel(s * (1.16f - i * .09f), -1.82f, .06f, .05f, .18f, Teal, .025f);
                g.Bubble(s * 1.15f, 1.04f, .045f, .11f);
                g.Bubble(s * .99f, 1.15f, .043f, .052f);
                g.Spark(s * 1.19f, -1.06f, .042f, .10f, Gold, .2f);
                g.Spark(s * 1.02f, -1.16f, .042f, .045f, Ice, .4f);
            }

            // The bubble leans out over the marquee. Set the face on its curved surface.
            g.Enamel(0, 1.69f, .074f, .48f, .26f, .125f, .12f, 0x8ae4e5);
            g.Dome(0, 1.945f, .008f, .335f, 0x8ae4e5);

            g.Dome(.29f, 2.22f, .17f, .094f, 0x66d2ee);
            g.Dome(.405f, 2.316f, .22f, .043f, Ice);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Enamel(.106f * s, 1.943f, .017f, .048f, .077f, .023f, .018f, Ink);
                g.Dot(.106f * s - .006f, 1.958f, .012f, .009f, Ice);
                g.Enamel(.168f * s, 1.875f, .044f, .076f, .037f, .018f, .018f, Pink);
                g.Enamel(.153f * s, 1.65f, .018f, .146f, .112f, .056f, .054f, Ice);
            }
            for (int i = -4; i <= 4; i++)
                g.Dot(i * .009f, 1.854f + i * i * .0015f, .012f, .009f, Ink);

            // Backlit settings strip and twin raised star caps.
            g.Enamel(0, -1.75f, .015f, 1.06f, .20f, .08f, .065f, Teal);
            g.Panel(0, -1.75f, .010f, .97f, .14f, Ink, .055f);
            for (int s = -1; s <= 1; s += 2)
            {
                g.Enamel(s * .74f, -1.74f, .030f, .288f, .288f, .144f, .053f, Ink);
                g.Enamel(s * .74f, -1.74f, .003f, .22f, .22f, .11f, .054f, s < 0 ? Gold : Pink);
                g.Spark(s * .74f, -1.74f, .001f, .058f, Cream, 0);
            }
            return g;
        }

        public static BoothGeometry Room()
        {
            var g = new BoothGeometry();
            for (int side = 0; side < 4; side++)
            {
                g.wall = side;
                g.Panel(0, -.25f, 1.42f, 2.86f, 2.66f, Plum);
                g.Panel(0, -1.04f, 1.10f, 2.24f, 1.04f, 0x34335f);
                g.Enamel(0, .919f, .98f, 2.21f, .30f, .045f, .044f, Plum);
                g.Panel(0, .05f, 1.00f, .14f, 1.64f, Ink, .015f, .40f, Teal);
                g.Panel(0, -.85f, 1.07f, 2.22f, .15f, Teal, depth: .04f);
                g.Panel(0, -.80f, 1.061f, 2.22f, .024f, Mint);
                for (int i = 0; i < 9; i++)
                {
                    float x = .235f * (i - 4);
                    g.Panel(x, -1.24f, 1.09f, .21f, .55f, 0x2a234c, .03f);
                    int tint = i % 2 == 0 ? Pink : Cream;
                    g.Panel(x, .88f, .977f, .235f, .18f, tint, .055f, phase: i / 9f, edge: Plum);
                    g.Enamel(x, .88f, .95f, .18f, .038f, .019f, .018f, tint, i / 9f);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    g.Panel(s * 1.028f, -.24f, 1.046f, .20f, 2.60f, Ink, depth: .36f, side: Plum);
                    g.Enamel(s * 1.038f, -.24f, .98f, .12f, 2.60f, .06f, .06f, Teal);
                    g.Panel(s * 1.038f, -.24f, .97f, .024f, 2.52f, Mint);
                    g.Panel(s * .945f, .10f, 1.014f, .13f, 1.60f, Plum, .025f, .18f, Ink);
                    g.Window(s * .492f, s + side * 7);
                }
            }
            g.wall = 0;
            // Checker tiles underfoot and an inset luminous ceiling.
            for (int i = -4; i < 4; i++)
                for (int j = -4; j < 4; j++)
                    g.Tile(i * .28f, j * .28f, -1.55f, .28f, (i + j) % 2 == 0 ? 0x272344 : 0x343359);
            g.Tile(-1.12f, -1.12f, 1.06f, 2.24f, Ink);
            g.Tile(-.8f, -.8f, 1.05f, 1.6f, Teal);
            g.Tile(-.77f, -.77f, 1.04f, 1.54f, 0x7dd8d6);
            g.Tile(-.74f, -.74f, 1.03f, 1.48f, Plum);
            return g;
        }

        void Tile(float x, float z, float y, float size, int color)
        {
            int n = positions.Count;
            Point(x, y, z, color); Point(x + size, y, z, color);
            Point(x + size, y, z + size, color); Point(x, y, z + size, color);
            Quad(n, n + 1, n + 2, n + 3);
        }

        void Window(float x, int seed)
        {
            // Separate sky, distant roofs and near shopfronts give stereo parallax.
            Panel(x, .08f, 1.39f, 1.48f, 1.91f, 0x242550);
            if (seed == 1)
            {
                Dot(x + .38f, .53f, 1.37f, .12f, Cream);
                Dot(x + .335f, .56f, 1.36f, .11f, 0x242550);
            }
            for (int i = 0; i < 8; i++)
            {
                float y = -.1f + .064f * ((i * 5 + seed + 8) % 7);
                float u = x + (i - 3.5f) * .148f;
                Panel(u, y - .43f, 1.29f, .146f, .86f, 0x484278);
                Panel(u, y, 1.28f, .145f, .013f, Pink, phase: i * .19f);
            }
            for (int i = 0; i < 9; i++)
            {
                float u = x + (i - 4) * .105f;
                float top = -.24f + .046f * ((i * 3 + seed + 7) % 8);
                Panel(u, (top - .56f) / 2, 1.115f, .096f, top + .56f, i % 2 == 0 ? Ink : 0x393466, depth: .095f, side: 0x231b43);
                for (int j = 0; j < 4; j++)
                    Panel(u, top - .046f - .068f * j, 1.11f, .044f, .022f, j % 2 == 0 ? Gold : Pink,
                        phase: i * .27f + j * .33f);
                if (i < 5) Spark(u, .28f + ((i * 7 + seed + 5) % 5) * .082f, 1.32f, .025f, Ice, i * .31f);
            }
            Panel(x, -.563f, .916f, .91f, .083f, Plum, .025f, .20f);
            Panel(x, .76f, .982f, .91f, .044f, Teal, .014f, .24f);
            Panel(x, .74f, .971f, .90f, .015f, Pink);
            Panel(x, -.53f, .910f, .85f, .016f, Pink);
        }
    }
}
