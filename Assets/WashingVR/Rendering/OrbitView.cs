using System;
using System.Collections.Generic;
using UnityEngine;
using WashingVR.Core;

namespace WashingVR.Rendering
{
    // The ring, approach markers and fingertips share one reusable triangle
    // stream. Pad zero is at twelve o'clock, with increasing zones clockwise.
    public sealed class OrbitView : IDisposable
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

        void Arc(Vector3 center, float r, float thickness, float start, float span, int steps, Color32 tint)
        {
            for (int i = 0; i <= steps; ++i)
            {
                Vector3 axis = Radial(start + span * i / steps);
                int next = vertices.Count;
                vertices.Add(center + axis * (r - thickness));
                vertices.Add(center + axis * r);
                colors.Add(tint);
                colors.Add(tint);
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

        public void Begin(float r)
        {
            vertices.Clear();
            indices.Clear();
            colors.Clear();
            Vector3 c = Vector3.zero;
            Arc(c, r * 1.22f, r * 1.22f, 0, 360, 96, Ink);
            Arc(c, r * 1.22f, r * .008f, 0, 360, 96, Rail);
            Arc(c, r * .37f, r * .009f, 0, 360, 64, Rail);
            for (int i = 0; i < 8; ++i)
            {
                float a = i * 45;
                float flash = impacts[i];
                impacts[i] = Mathf.Max(0, flash - Time.unscaledDeltaTime * 5);
                Arc(c, r * 1.16f, r * .32f, a - 20, 40, 12,
                    Color.Lerp(Rail, feedback[i], flash * .85f));
                Arc(c, r * 1.015f, r * .03f, a - 16, 32, 12, i % 2 == 0 ? Mint : Amber);
                Arc(c, r * 1.14f, r * .04f, a - 1, 2, 1, Pearl);
                Arc(c, r * .80f, r * .39f, a - .35f, .7f, 1, Rail);
                if (flash > 0)
                    Arc(c, r * (1.35f - flash * .27f), r * .018f, a - 17, 34, 12,
                        new Color32(220, 255, 244, (byte)(flash * 255)));
            }
        }

        public void Note(int zone, float r, float progress)
        {
            float a = zone * 45;
            float distance = r * (.38f + .62f * progress);
            Color32 accent = zone % 2 == 0 ? Mint : Amber;
            float halfWidth = 3 + 9 * progress;
            Arc(Vector3.zero, distance + r * .075f, r * .15f, a - halfWidth,
                halfWidth * 2, 8, new Color32(accent.r, accent.g, accent.b, 62));
            Arc(Vector3.zero, distance + r * .044f, r * .088f, a - halfWidth, halfWidth * 2, 8, accent);
            Arc(Vector3.zero, distance + r * .014f, r * .028f, a - halfWidth, halfWidth * 2, 8, Pearl);
        }

        public void Hand(int hand, Vector3 tip)
        {
            Color32 color = hand == 0 ? Mint : Amber;
            Arc(tip, .025f, .006f, 0, 360, 24, color);
            Arc(tip, .008f, .008f, 0, 360, 16, Pearl);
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
