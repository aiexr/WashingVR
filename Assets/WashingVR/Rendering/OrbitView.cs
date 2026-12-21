using System;
using System.Collections.Generic;
using UnityEngine;
using WashingVR.Core;
using WashingVR.Gameplay;

namespace WashingVR.Rendering
{
    // The ring, approach markers and fingertips share one reusable triangle
    // stream. Dot centers and the strike detector share the same clockwise layout.
    public sealed partial class OrbitView : IDisposable
    {
        static readonly Color32 Mint = new Color32(26, 245, 173, 255);
        static readonly Color32 Amber = new Color32(255, 125, 29, 255);
        static readonly Color32 Pearl = new Color32(231, 255, 247, 255);
        static readonly Color32 Rail = new Color32(9, 34, 55, 255);
        static readonly Color32 Ink = new Color32(3, 9, 22, 255);
        readonly List<Vector3> vertices = new List<Vector3>(8192);
        readonly List<Color32> colors = new List<Color32>(8192);
        readonly List<int> indices = new List<int>(12288);
        readonly float[] impacts = new float[8];
        readonly Color32[] feedback = new Color32[8];
        readonly Mesh mesh = new Mesh { name = "Orbit stream" };
        readonly Material material;
        public Transform Root { get; }

        public OrbitView(Transform root)
        {
            Root = root;
            mesh.MarkDynamic();
            material = Resources.Load<Material>("WashingVR/OrbitInk");
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(mesh);
        }

        static Vector3 Radial(float angle) =>
            new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0);

        void Arc(Vector3 center, float r, float thickness, float start, float span, int steps, Color32 tint,
            Color32? edge = null)
        {
            for (int i = 0; i <= steps; ++i)
            {
                Vector3 axis = Radial(start + span * i / steps);
                int next = vertices.Count;
                Vector3 inner = center + axis * (r - thickness), outer = center + axis * r;
                vertices.Add(inner);
                vertices.Add(outer);
                colors.Add(tint);
                colors.Add(edge ?? tint);
                if (i == 0) continue;
                indices.Add(next - 2); indices.Add(next - 1); indices.Add(next);
                indices.Add(next); indices.Add(next - 1); indices.Add(next + 1);
            }
        }

        public void ClearFeedback() => Array.Clear(impacts, 0, impacts.Length);

        public void Flash(int zone, Judgment result)
        {
            impacts[zone] = 1;
            feedback[zone] = result == Judgment.Perfect ? Mint : Amber;
        }

        public void Begin(float r, bool playing, bool showDots = true)
        {
            vertices.Clear();
            indices.Clear();
            colors.Clear();
            // Sink the glass behind the targets. Markers stay on the hit plane.
            Vector3 glass = new Vector3(0, 0, r * .056f);
            Arc(glass, r * 1.22f, r * 1.22f, 0, 360, 96, Ink, edge: new Color32(18, 22, 50, 255));
            Arc(glass, r * 1.22f, r * .008f, 0, 360, 96, Rail);
            if (!showDots)
            {
                for (int i = 0; i < 24; ++i)
                    Arc(glass, r * 1.168f, r * .013f, i * 15 + 1, 13, 6, i % 3 == 0 ? Cyan : Purple);
                return;
            }
            if (playing) Arc(glass, r * .37f, r * .009f, 0, 360, 64, Rail);
            Arc(glass, r * 1.005f, r * .01f, 0, 360, 128, new Color32(55, 83, 121, 255));
            for (int i = 0; i < 8; ++i)
            {
                float a = ZoneCrossing.CenterDegrees(i);
                float flash = impacts[i];
                impacts[i] = Mathf.Max(0, flash - Time.unscaledDeltaTime * 5);
                Color32 accent = i % 2 == 0 ? Mint : Amber;
                Vector3 target = Radial(a) * r;
                Color32 glow = Color.Lerp(accent, feedback[i], flash);
                Arc(target, r * .145f, r * .145f, 0, 360, 32,
                    new Color32(glow.r, glow.g, glow.b, 110), new Color32(glow.r, glow.g, glow.b, 0));
                Arc(target, r * .063f, r * .063f, 0, 360, 32, Pearl, glow);
                if (flash > 0)
                    Arc(target, r * (.245f - flash * .16f), r * .015f, 0, 360, 32,
                        new Color32(glow.r, glow.g, glow.b, (byte)(flash * 255)));
            }
        }

        // Menu faces share the playfield mesh and sit just behind the HUD text.
        public void MenuButton(float scale, int x, int y, int width, int height, bool primary, bool focused)
        {
            Vector3 center = new Vector3(x * scale, y * scale, 0);
            float r = height * scale / 2, half = width * scale / 2 - r;
            void Face(float radius, Color32 color)
            {
                Vector3 left = center + new Vector3(-half, 0, 0);
                Vector3 right = center + new Vector3(half, 0, 0);
                Vector3 up = new Vector3(0, radius, 0);
                Vector3 down = new Vector3(0, -radius, 0);
                int first = vertices.Count;
                vertices.Add(left + up); vertices.Add(right + up);
                vertices.Add(left + down); vertices.Add(right + down);
                for (int j = 0; j < 4; ++j) colors.Add(color);
                indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
                indices.Add(first + 2); indices.Add(first + 1); indices.Add(first + 3);
                Arc(left, radius, radius, 180, 180, 20, color);
                Arc(right, radius, radius, 0, 180, 20, color);
            }
            if (focused) Face(r + 6 * scale, Pearl);
            Face(r, primary ? Mint : focused ? new Color32(34, 109, 132, 255) : new Color32(39, 59, 94, 255));
        }

        public void Note(int zone, float r, float progress)
        {
            if (vertices.Count > 53000) return;
            float a = ZoneCrossing.CenterDegrees(zone);
            float distance = r * (.38f + .62f * progress);
            Color32 accent = zone % 2 == 0 ? Mint : Amber;
            float halfWidth = 3 + 5 * progress;
            Arc(Vector3.zero, distance + r * .075f, r * .15f, a - halfWidth,
                halfWidth * 2, 8, new Color32(accent.r, accent.g, accent.b, 62));
            Arc(Vector3.zero, distance + r * .044f, r * .088f, a - halfWidth, halfWidth * 2, 8, accent);
            Arc(Vector3.zero, distance + r * .014f, r * .028f, a - halfWidth, halfWidth * 2, 8, Pearl);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 end = Radial(a + side * halfWidth) * distance;
                Arc(end, r * .044f, r * .044f, a + (side < 0 ? 180 : 0), 180, 12, accent);
                Arc(end, r * .014f, r * .014f, a + (side < 0 ? 180 : 0), 180, 8, Pearl);
            }
        }

        public void Hand(int hand, Vector3 tip, bool projected)
        {
            Color32 color = hand == 0 ? Mint : Amber;
            if (projected) tip.z = 0;
            Arc(tip, .025f, .006f, 0, 360, 24, color);
            Arc(tip, .008f, .008f, 0, 360, 16, Pearl);
            if (projected) return;
            // The thin projected shadow closes around the cursor on contact.
            tip.z = 0;
            Arc(tip, .03f, .002f, 0, 360, 24, color);
        }

        public void Submit()
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }
    }
}
