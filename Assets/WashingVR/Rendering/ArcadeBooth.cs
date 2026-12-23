using System;
using System.Collections.Generic;
#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
#endif
using WashingVR.Core;

namespace WashingVR.Rendering
{
    // The room follows recentering only. The cabinet follows reach and height adjustments.
#if !WASHING_QUEST
    public sealed class ArcadeBooth : IDisposable
    {
        readonly Material paint;
        readonly Transform room, cabinet;
        readonly Mesh shell, machine;
        static readonly int Chase = Shader.PropertyToID("_Chase");
        static readonly int Travel = Shader.PropertyToID("_Travel");
        static readonly int PressA = Shader.PropertyToID("_PressA");
        static readonly int PressB = Shader.PropertyToID("_PressB");
        readonly float[] press = new float[8];
        int movingButtons;
        float travel;
        static readonly int Motion = Shader.PropertyToID("_Motion");

        public ArcadeBooth(Transform trackingSpace, Transform board)
        {
            paint = new Material(Resources.Load<Material>("WashingVR/Booth"));
            room = new GameObject("Spin room").transform;
            room.SetParent(trackingSpace, false);
            cabinet = new GameObject("Bubble cabinet").transform;
            cabinet.SetParent(board, false);
            cabinet.localScale = Vector3.one * CabinetSize.FrameScale;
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

        public void Buttons(int down)
        {
            if ((movingButtons | down) == 0) return;
            float dt = Time.unscaledDeltaTime;
            movingButtons = 0;
            for (int lane = 0; lane < 8; lane++)
            {
                bool held = (down & (1 << lane)) != 0;
                press[lane] = held ? Math.Min(1, press[lane] + dt * 60) : Math.Max(0, press[lane] - dt * 10);
                if (press[lane] > 0) movingButtons |= 1 << lane;
            }
            paint.SetVector(PressA, new Vector4(press[0], press[1], press[2], press[3]));
            paint.SetVector(PressB, new Vector4(press[4], press[5], press[6], press[7]));
        }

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
#endif
    // Each wall is drawn facing the player. Positive depth goes away from them.
    sealed partial class BoothGeometry
    {
        const int Ink = 0x1c2224, Steel = 0x909993, Teal = 0x126363;
        const int Red = CabinetPalette.Paint, Cream = CabinetPalette.Enamel, Aqua = CabinetPalette.Lamp;
        const int Ice = 0xe3fffb, Gold = CabinetPalette.Prize;
        readonly List<Vector3> positions = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<Vector2> bulbs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        // UV.x stores lamp phase, UV.y selects the surface in Booth.shader.
        // Drum windows pack local XY into UV.x and the low part of UV.y.
        const float WindowRadius = .188f;
        enum Surface { Cabinet, Mascot, Interior, Drum, TileWall, Faceplate }
        Surface surface;
        readonly List<Vector3> normals = new List<Vector3>();
        int wall;
        float drumX, drumY;

#if !WASHING_QUEST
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
#endif
        Vector3 Rotate(float x, float y, float z) =>
            wall == 1 ? new Vector3(z, y, -x) : wall == 2 ? new Vector3(-x, y, -z) :
                wall == 3 ? new Vector3(-z, y, x) : new Vector3(x, y, z);

        void Point(float x, float y, float z, int color, float phase = -1,
            float nx = 0, float ny = 0, float nz = -1)
        {
            positions.Add(Rotate(x, y, z));
            normals.Add(Rotate(nx, ny, nz));
            colors.Add(CabinetPalette.Tint(color));
            bulbs.Add(surface == Surface.Drum
                ? new Vector2((x - drumX) / WindowRadius, (float)surface + (y - drumY) / (4 * WindowRadius))
                : new Vector2(phase, (float)surface));
        }

        void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(c); triangles.Add(d); triangles.Add(a);
        }

        // A rounded face with a shaded return. Depth is measured from the front surface.
        void Panel(float x, float y, float z, float w, float h, int color,
            float radius = 0, float depth = 0, int side = Ink, float phase = -1)
        {
            int steps = radius == 0 ? 1 : radius > .5f ? 24 : radius > .15f ? 14 : 6;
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
            const float inner = CabinetSize.RimUnits * CabinetSize.GlassRadius / CabinetSize.RimRadius;
            var profile = new (float radius, float z, int color)[] {
                (CabinetSize.RimUnits, .085f, Ink), (1.331f, .048f, Steel), (1.315f, .018f, Cream),
                (1.30f, .003f, Cream), (1.29f, .003f, Red), (1.276f, .003f, Red),
                (1.265f, .009f, Cream), (1.24f, .012f, Cream), (1.06f, .012f, Cream),
                (1.04f, .007f, Cream), (1.023f, .012f, Steel), (1.012f, .027f, Ink),
                (inner, .05f, Ink), (inner - .006f, .084f, Ink)
            };
            for (int i = 0; i <= 96; i++)
            {
                float a = 2 * Mathf.PI * i / 96;
                float x = Mathf.Cos(a), y = Mathf.Sin(a);
                for (int j = 0; j < profile.Length; j++)
                {
                    var p = profile[j];
                    int n = positions.Count;
                    // The flat annulus faces the player. Only the rolled edges tilt.
                    var before = profile[Math.Max(0, j - 1)];
                    var after = profile[Math.Min(profile.Length - 1, j + 1)];
                    float radial = before.z - after.z, depth = after.radius - before.radius;
                    float length = (float)Math.Sqrt(radial * radial + depth * depth);
                    Point(x * p.radius, y * p.radius, p.z,
                        p.color, -1, x * radial / length, y * radial / length, depth / length);
                    if (i > 0 && j > 0) Quad(n - profile.Length - 1, n - profile.Length, n, n - 1);
                }
            }
        }

        void BezelButton(int lane)
        {
            // Build a horizontal rocker at twelve o'clock, then rotate its local axes into the lane.
            const float units = CabinetSize.RimUnits / CabinetSize.RimRadius;
            const float y = CabinetSize.ButtonRadius * units;
            const float w = CabinetSize.ButtonWidth * units, h = CabinetSize.ButtonHeight * units;
            int first = positions.Count;
            Enamel(0, y, -.004f, w + .040f, h + .040f, h / 2 + .020f, .015f, Ink);
            Enamel(0, y, -.009f, w + .021f, h + .021f, h / 2 + .0105f, .009f, Steel);
            Panel(0, y, -.011f, w + .010f, h + .010f, Ink, h / 2 + .005f);

            // Negative keys identify moving vertices without adding a draw call per button.
            float key = -2 - lane;
            Enamel(0, y, -.034f, w, h, h / 2, .032f, Teal, key);
            Enamel(0, y, -CabinetSize.ButtonFace, w - .032f, h - .032f, h / 2 - .016f, .017f, 0x72e2d8, key);
            for (int rib = -1; rib <= 1; rib++)
                Panel(rib * .044f, y, -.043f, .016f, rib == 0 ? .088f : .060f,
                    Teal, .008f, phase: key);

            float angle = CabinetSize.LaneDegrees(lane) * Mathf.Deg2Rad;
            float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            Vector3 RotateKey(Vector3 v) => new Vector3(cos * v.x + sin * v.y, cos * v.y - sin * v.x, v.z);
            for (int i = first; i < positions.Count; i++)
            {
                positions[i] = RotateKey(positions[i]);
                normals[i] = RotateKey(normals[i]);
            }
        }

        void Bubble(float x, float y, float z, float r)
        {
            Dot(x, y, z, r, Ice);
            Dot(x, y, z - .004f, r * .87f, Aqua);
            Dot(x - r * .31f, y + r * .4f, z - .008f, r * .25f, Ice);
        }

        public static BoothGeometry Cabinet()
        {
            var g = new BoothGeometry();
            // Recessed pedestal, enamel case and the raised circular gasket.
            g.Panel(0, -5.4f, .23f, 2.54f, 8.2f, Ink, .12f, .43f, Ink);
            g.Panel(0, -.13f, .29f, 3.16f, 4.10f, Ink, .32f, .39f, Ink);
            g.Enamel(0, -.13f, .16f, 3.16f, 4.10f, .32f, .13f, Red);
            g.Enamel(0, -.12f, .115f, 3.00f, 3.94f, .28f, .06f, Cream);
            g.Enamel(0, -.12f, .085f, 2.89f, 3.82f, .27f, .05f, Cream);
            g.surface = Surface.Faceplate;
            g.Enamel(0, 0, .072f, 2.78f, 3.22f, .26f, .025f, 0xf9f2e6);
            g.surface = Surface.Cabinet;
            g.Panel(0, 1.405f, .063f, 1.59f, .276f, Steel, .12f);
            g.Enamel(0, 1.405f, .032f, 1.51f, .23f, .10f, .055f, Ink);

            g.Bezel();
            for (int lane = 0; lane < 8; lane++) g.BezelButton(lane);

            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 5; i++)
                {
                    g.Vent(s * (.86f + i * .088f), 1.37f, .18f);
                    float lamp = s * (.41f + i * .17f);
                    g.Dot(lamp, 1.66f, .067f, .068f, Ice);
                    g.Dot(lamp, 1.66f, .066f, .059f, Ink);
                    g.Dome(lamp, 1.66f, .012f, .055f, i % 2 == 0 ? Gold : Ice, i * .10f);
                }
                g.Panel(s * .91f, -1.752f, .07f, .70f, .045f, Red);
                g.Panel(s * .91f, -1.814f, .07f, .70f, .018f, Red);
                g.Bubble(s * 1.15f, 1.04f, .045f, .11f);
                g.Bubble(s * .99f, 1.15f, .043f, .052f);
            }

            // The bubble leans out over the marquee. Set the face on its curved surface.
            g.Enamel(0, 1.69f, .074f, .48f, .26f, .125f, .12f, Aqua);
            g.surface = Surface.Mascot;
            g.Dome(0, 1.985f, .008f, .335f, 0x43dad0);
            g.surface = Surface.Cabinet;

            g.Dome(.29f, 2.26f, .17f, .094f, Aqua);
            g.Dome(.405f, 2.356f, .22f, .043f, Ice);
            for (int s = -1; s <= 1; s += 2)
                g.Enamel(.153f * s, 1.665f, -.013f, .146f, .125f, .062f, .060f, Ice);

            // A single speaker grille below the judgment, clear of the playfield.
            for (int i = -6; i <= 6; ++i)
            {
                float h = .19f - .016f * Math.Abs(i);
                g.Vent(.076f * i, -1.76f, h);
            }
            return g;
        }

        void Vent(float x, float y, float h)
        {
            Panel(x, y - .009f, .065f, .05f, h, Steel, .025f);
            Panel(x, y, .060f, .046f, h, Ink, .023f);
        }

        public static BoothGeometry Room()
        {
            var g = new BoothGeometry();
            for (int side = 0; side < 4; side++)
            {
                g.wall = side;
                g.surface = Surface.TileWall;
                g.Panel(0, 0, 1.32f, 2.65f, 3.12f, 0x427b76);
                g.surface = Surface.Interior;
                g.Panel(0, -1.41f, 1.28f, 2.62f, .28f, Ink, depth: .042f);
                g.Panel(0, 1.10f, 1.23f, 2.64f, .20f, Teal, depth: .09f);
                g.Panel(0, 1.01f, 1.22f, 2.62f, .036f, Red);
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = .594f * s;
                    g.Panel(x, 1.10f, 1.19f, 1.13f, .13f, Ink, .04f, .05f);
                    g.Enamel(x, 1.10f, 1.15f, 1.06f, .066f, .033f, .032f, Cream, side * .25f + .1f * s + .1f);
                    g.Panel(1.21f * s, -.14f, 1.20f, .06f, 2.38f, Teal, .025f, .12f);
                }
                if (side % 2 == 0)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float x = .875f * s;
                        g.Panel(x, -.34f, 1.165f, .648f, 1.96f, Ink, .04f, .15f);
                        g.Panel(x, -1.06f, 1.15f, .63f, .47f, Teal, .018f);
                        for (int i = 0; i < 5; ++i)
                            g.Panel(x, -1.05f + .034f * i, 1.14f, .41f, .013f, Ink);
                        g.Washer(x, .26f, s < 0 ? Red : Aqua);
                        g.Washer(x, -.46f, s < 0 ? Aqua : Red);
                    }
                }
                if (side != 0) g.Shelf(side == 2 ? .48f : .90f);
            }
            g.surface = Surface.Interior;
            g.wall = 0;
            // Checker tiles underfoot and an inset luminous ceiling.
            for (int i = -5; i < 5; i++)
                for (int j = -5; j < 5; j++)
                    g.Tile(i * .264f, j * .264f, -1.55f, .264f, (i + j) % 2 == 0 ? 0x44716a : 0xbec9b8);
            g.Tile(-1.32f, -1.32f, 1.33f, 2.64f, Teal);
            g.Tile(-.98f, -.98f, 1.32f, 1.96f, Ink);
            g.Tile(-.92f, -.92f, 1.31f, 1.84f, Cream);
            g.Tile(-.85f, -.85f, 1.30f, 1.70f, 0x53867d);
            return g;
        }

        void Washer(float x, float y, int accent)
        {
            Panel(x, y, 1.14f, .63f, .705f, 0xe0dccb, .025f, .032f);
            Panel(x, y + .285f, 1.133f, .626f, .095f, Ink, .01f);
            Panel(x - .205f, y + .285f, 1.13f, .18f, .075f, accent, .008f);
            Panel(x - .205f, y + .29f, 1.128f, .105f, .013f, Ink);
            Dot(x, y + .285f, 1.125f, .034f, Cream);
            Dot(x + .215f, y + .284f, 1.125f, .017f, accent, y + .5f);
            for (int i = 0; i < 3; i++)
                Panel(x + .078f + .024f * i, y + .284f, 1.125f, .011f, .032f, Ice);
            y -= .047f;
            Dot(x, y - .014f, 1.135f, .271f, Steel);
            Dot(x, y, 1.13f, .267f, Ink);
            Enamel(x, y, 1.076f, .51f, .51f, .255f, .043f, Steel);
            Dot(x, y, 1.073f, .22f, Ink);
            Dot(x, y, 1.069f, .201f, accent);
            drumX = x; drumY = y;
            surface = Surface.Drum;
            Enamel(x, y, 1.045f, 2 * WindowRadius, 2 * WindowRadius, WindowRadius, .018f, accent);
            surface = Surface.Interior;
            Panel(x + .239f, y, 1.031f, .049f, .145f, Ink, .018f, .05f);
            Panel(x + .239f, y, 1.028f, .029f, .107f, Cream, .012f);
        }

        void Shelf(float width)
        {
            // A folding counter, detergent bottles and neatly stacked towels.
            Panel(0, -.56f, 1.025f, width * 2, .077f, 0xce8853, .02f, .29f);
            Panel(0, -.52f, 1.019f, width * 2, .016f, 0xffd197);
            for (int i = -1; i <= 1; ++i)
            {
                float x = -.48f * width + i * .132f;
                float h = i == 0 ? .29f : .21f;
                int color = i < 0 ? Red : i == 0 ? Cream : Aqua;
                Panel(x, -.513f + h / 2, 1.13f, .11f, h, color, .036f, .105f);
                Panel(x, -.506f + h, 1.152f, .062f, .054f, Ink, .009f, .06f);
                Panel(x, -.42f, 1.128f, .11f, .07f, Teal);
                Dot(x, -.42f, 1.124f, .024f, Cream);
                Panel(width * .47f, -.401f + .078f * i, 1.10f, .35f, .077f,
                    i == 0 ? Red : Cream, .037f, .18f);
                Panel(width * .47f, -.405f + .078f * i, 1.097f, .28f, .009f, Steel);
            }
            for (int s = -1; s <= 1; s += 2)
                Panel(s * width * .8f, -1.074f, 1.12f, .065f, .95f, Ink, .016f, .12f);
        }

        void Tile(float x, float z, float y, float size, int color)
        {
            int n = positions.Count;
            Point(x, y, z, color, -1, 0, 1, 0); Point(x + size, y, z, color, -1, 0, 1, 0);
            Point(x + size, y, z + size, color, -1, 0, 1, 0); Point(x, y, z + size, color, -1, 0, 1, 0);
            Quad(n, n + 1, n + 2, n + 3);
        }

    }
}
