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
        static readonly int Travel = Shader.PropertyToID("_Travel");
        float travel;
        static readonly int Motion = Shader.PropertyToID("_Motion");

        public ArcadeBooth(Transform trackingSpace, Transform board)
        {
            paint = new Material(Resources.Load<Material>("WashingVR/Booth"));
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
            if (moving) travel = (travel + Time.unscaledDeltaTime / 12) % 1;
            paint.SetFloat(Travel, travel);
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
        // UV.x stores lamp phase, UV.y selects the surface in Booth.shader.
        enum Surface { Cabinet, Mascot, Interior, Sky, Tower, Rail }
        Surface surface;
        readonly List<Vector3> normals = new List<Vector3>();
        int wall;

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, bulbs);
            mesh.SetTriangles(triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        Vector3 Rotate(float x, float y, float z) =>
            wall == 1 ? new Vector3(z, y, -x) : wall == 2 ? new Vector3(-x, y, -z) :
                wall == 3 ? new Vector3(-z, y, x) : new Vector3(x, y, z);

        void Point(float x, float y, float z, int color, float phase = -1,
            float nx = 0, float ny = 0, float nz = -1)
        {
            positions.Add(Rotate(x, y, z));
            normals.Add(Rotate(nx, ny, nz));
            colors.Add(new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255));
            bulbs.Add(new Vector2(phase, (float)surface));
        }

        void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(c); triangles.Add(d); triangles.Add(a);
        }

        // A rounded face with a shaded return. Depth is measured from the front surface.
        void Panel(float x, float y, float z, float w, float h, int color,
            float radius = 0, float depth = 0, int side = Plum, float phase = -1)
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
                Point(u, v, z, color, phase);
                if (depth > 0) Point(u, v, z + depth, side);
                int last = i == 0 ? center + 1 + (4 * steps - 1) * stride : next - stride;
                triangles.Add(center); triangles.Add(last); triangles.Add(next);
                if (depth > 0) Quad(last, next, next + 1, last + 1);
            }
        }

        void Dot(float x, float y, float z, float radius, int color, float phase = -1) =>
            Panel(x, y, z, radius * 2, radius * 2, color, radius, phase: phase);

        // Analytic normals keep the curved highlights smooth across each bevel.
        void Enamel(float x, float y, float front, float w, float h, float corner, float bevel,
            int tint, float phase = -1)
        {
            bool round = w == h && w == 2 * corner;
            int steps = w > .6f ? 16 : 8;
            int count = 4 * steps;
            int layers = round ? (w > .6f ? 18 : 8) : 5;
            int middle = positions.Count;
            Point(x, y, front, tint, phase);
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
                    Point(x + dx + u * radius, y + dy + v * radius, front + bevel * (1 - cos),
                        tint, phase, u * sin, v * sin, -cos);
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
                        p.color, -1, direction * x * .75f, direction * y * .75f, -.66f);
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

            g.Bezel();

            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 11; i++)
                {
                    float y = (i - 5) * .17f;
                    float x = s * (1.368f - .28f * y * y);
                    g.Enamel(x, y, .024f, .044f, .123f, .022f, .021f, s < 0 ? Mint : Pink, i * .08f);
                }
                for (int i = 0; i < 5; i++)
                {
                    g.Panel(s * (.86f + i * .088f), 1.37f, .048f, .045f, .18f, Ink, .022f);
                    float lamp = s * (.41f + i * .17f);
                    g.Dot(lamp, 1.66f, .067f, .068f, Ice);
                    g.Dot(lamp, 1.66f, .066f, .059f, Teal);
                    g.Dome(lamp, 1.66f, .012f, .055f, i % 2 == 0 ? Gold : Ice, i * .10f);
                }
                for (int i = 0; i < 3; i++)
                    g.Panel(s * (1.23f - i * .09f), -1.82f, .06f, .05f, .18f, Teal, .025f);
                g.Bubble(s * 1.15f, 1.04f, .045f, .11f);
                g.Bubble(s * .99f, 1.15f, .043f, .052f);
            }

            // The bubble leans out over the marquee. Set the face on its curved surface.
            g.Enamel(0, 1.69f, .074f, .48f, .26f, .125f, .12f, 0x8ae4e5);
            g.surface = Surface.Mascot;
            g.Dome(0, 1.985f, .008f, .335f, 0x53dfe4);
            g.surface = Surface.Cabinet;

            g.Dome(.29f, 2.26f, .17f, .094f, 0x66d2ee);
            g.Dome(.405f, 2.356f, .22f, .043f, Ice);
            for (int s = -1; s <= 1; s += 2)
                g.Enamel(.153f * s, 1.665f, -.013f, .146f, .125f, .062f, .060f, Ice);

            // A single speaker grille below the judgment, clear of the playfield.
            for (int i = -6; i <= 6; ++i)
            {
                float h = .19f - .016f * Math.Abs(i);
                g.Panel(.076f * i, -1.76f, .073f, .038f, h, Teal, .019f);
            }
            return g;
        }

        public static BoothGeometry Room()
        {
            var g = new BoothGeometry();
            for (int side = 0; side < 4; side++)
            {
                g.wall = side;
                g.surface = Surface.Interior;
                g.Panel(0, -1.04f, 1.10f, 2.24f, 1.04f, 0x34335f);
                g.Enamel(0, .919f, .98f, 2.21f, .30f, .045f, .044f, Plum);
                g.Panel(0, .05f, 1.00f, .08f, 1.64f, Ink, .015f, .08f, Teal);
                g.Panel(0, -.85f, 1.07f, 2.22f, .15f, Teal, depth: .04f);
                g.Panel(0, -.80f, 1.061f, 2.22f, .024f, Mint);
                for (int i = 0; i < 9; i++)
                {
                    float x = .235f * (i - 4);
                    g.Panel(x, -1.24f, 1.09f, .21f, .55f, 0x2a234c, .03f);
                    int tint = i % 2 == 0 ? Pink : Cream;
                    g.Panel(x, .88f, .977f, .225f, .115f, Ink, .052f);
                    g.Enamel(x, .88f, .95f, .18f, .038f, .019f, .018f, tint, i / 9f);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    g.Panel(s * 1.077f, -.24f, 1.06f, .080f, 2.60f, Ink, depth: .04f, side: Plum);
                    g.Enamel(s * 1.064f, -.24f, 1.033f, .065f, 2.60f, .032f, .031f, Teal);
                    g.Panel(s * 1.064f, -.24f, 1.028f, .018f, 2.52f, Mint, phase: .55f);
                    float x = s * .541f;
                    g.Panel(x, -.563f, .916f, 1.04f, .083f, Plum, .025f, .20f);
                    g.Panel(x, .76f, .982f, .90f, .064f, Teal, .014f, .10f);
                    g.Panel(x, .74f, .971f, .86f, .015f, Pink, phase: .35f);
                    g.Panel(x, -.53f, .910f, .85f, .016f, Pink, phase: .65f);
                }
                g.City();
            }
            g.surface = Surface.Interior;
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
            Point(x, y, z, color, -1, 0, 1, 0); Point(x + size, y, z, color, -1, 0, 1, 0);
            Point(x + size, y, z + size, color, -1, 0, 1, 0); Point(x, y, z + size, color, -1, 0, 1, 0);
            Quad(n, n + 1, n + 2, n + 3);
        }

        void City()
        {
            surface = Surface.Sky;
            Panel(0, 0, 14, 28.1f, 28, Ink);
            surface = Surface.Tower;
            var random = new System.Random(155 + wall);
            for (int row = 0; row < 3; row++)
            {
                float spacing = row == 0 ? .81f : row == 1 ? 1.04f : 1.35f;
                int count = row == 0 ? 3 : row == 1 ? 5 : 7;
                for (int i = -count; i <= count; i++)
                {
                    float x = (i + (row % 2) * .48f) * spacing;
                    float z = count + (float)random.NextDouble() * .72f + row;
                    float w = spacing * (.57f + .34f * (float)random.NextDouble());
                    float roof = z * (.18f * row - .31f + .46f * (float)random.NextDouble());
                    int trim = random.Next(3) == 0 ? Mint : Pink;
                    Tower(x, z, w, roof, trim, random);
                }
            }
            // The elevated line runs between the booth and the first block.
            Panel(0, -.85f, 2.43f, 4.90f, .13f, Ink, depth: .18f);
            Panel(0, -.84f, 2.42f, 4.88f, .014f, Pink);
            for (int i = -2; i <= 2; i++)
                Panel(i, -1.52f, 2.48f, .11f, 1.26f, Ink, depth: .18f);
            surface = Surface.Rail;
            Panel(0, -.695f, 2.46f, 4.94f, .18f, Ice);
        }

        void Tower(float x, float z, float w, float roof, int trim, System.Random random)
        {
            // Return walls and rooftop equipment are visible when leaning sideways.
            Panel(x, (roof - 8) * .5f, z, w, roof + 8, 0x252048, depth: w, side: 0x100e2e);
            Panel(x, roof + .06f, z + .12f, w * .57f, .13f, 0x211e45, depth: .26f);
            Panel(x, roof - .025f, z - .01f, w, .036f, trim);
            if (random.Next(3) == 0)
            {
                Panel(x, roof + .35f, z + .18f, .03f, .48f, Ink);
                Dot(x, roof + .59f, z + .17f, .035f, Pink);
                Panel(x + w * .42f, roof - .59f, z - .02f, .046f, 1.10f, trim);
            }
            float edge = x + (x < 0 ? 1 : -1) * (w * .5f + .008f);
            int glass = random.Next(2) == 0 ? 0xffbd86 : 0x7fbbef;
            for (int floor = 0; floor < 12; floor++)
            {
                float y = roof - .16f - floor * .155f;
                for (int col = -1; col <= 1; col++)
                {
                    if (random.Next(5) < 2)
                        Panel(x + col * w * .24f, y, z - .012f, w * .15f, .064f, glass);
                }
                if (random.Next(3) == 0) continue;
                int n = positions.Count;
                Point(edge, y, z + .08f, Teal);
                Point(edge, y, z + w * .75f, Teal);
                Point(edge, y + .04f, z + w * .75f, Teal);
                Point(edge, y + .04f, z + .08f, Teal);
                Quad(n, n + 1, n + 2, n + 3);
            }
        }
    }
}
