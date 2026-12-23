using System;
using System.Collections.Generic;
#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
#endif
using static WashingVR.Rendering.CabinetPalette;
using WashingVR.Core;
using WashingVR.Gameplay;

namespace WashingVR.Rendering
{
    // The ring, approach markers and fingertips share one reusable triangle
    // stream. Dot centers and the strike detector share the same clockwise layout.
    public sealed partial class OrbitView
#if !WASHING_QUEST
        : IDisposable
#endif
    {
        readonly List<Vector3> vertices = new List<Vector3>(8192);
        readonly List<Color32> colors = new List<Color32>(8192);
        readonly List<int> indices = new List<int>(12288);
        // A short fixed queue keeps simultaneous impacts independent, even on one dot.
        readonly (Vector3 position, Color32 color, bool heavy, Judgment result, float until)[] impacts =
            new (Vector3, Color32, bool, Judgment, float)[16];
        int nextImpact;
#if !WASHING_QUEST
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
#endif
        static Vector3 Radial(float angle) =>
            new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad), 0);

        void Arc(Vector3 center, float r, float thickness, float start, float span, int steps, Color32 tint)
        {
            for (int i = 0; i <= steps; ++i)
            {
                Vector3 axis = Radial(start + span * i / steps);
                int next = vertices.Count;
                Vector3 inner = center + axis * (r - thickness), outer = center + axis * r;
                vertices.Add(inner);
                vertices.Add(outer);
                colors.Add(tint);
                colors.Add(tint);
                if (i == 0) continue;
                indices.Add(next - 2); indices.Add(next - 1); indices.Add(next);
                indices.Add(next); indices.Add(next - 1); indices.Add(next + 1);
            }
        }

        public void ClearFeedback() => Array.Clear(impacts, 0, impacts.Length);

        const float ImpactDuration = .24f;

        public void Flash(System.Numerics.Vector2 point, NoteKind kind, Judgment result, bool paired)
        {
            impacts[nextImpact] = (Position(point, 1), NoteColor(kind, paired), kind == NoteKind.Break,
                result, Time.unscaledTime + ImpactDuration);
            nextImpact = (nextImpact + 1) % impacts.Length;
        }

        static Color32 Fade(Color32 color, float amount) =>
            new Color32(color.r, color.g, color.b, (byte)(color.a * amount));

        void DrawImpacts(float r, float now)
        {
            foreach (var hit in impacts)
            {
                if (hit.until <= now) continue;
                float life = Math.Min(1, (hit.until - now) / ImpactDuration);
                float travel = 1 - life * life;
                var p = hit.position * r;
                Color32 ink = Fade(hit.color, life);
                if (hit.result == Judgment.Miss)
                {
                    // A missed target contracts instead of lighting up as a hit.
                    for (int i = 0; i < 4; ++i)
                        Arc(p, r * (.055f + .08f * life), r * .014f, 12 + 90 * i, 66, 8, ink);
                    continue;
                }

                bool contact = hit.result == Judgment.Pending;
                float radius = r * ((contact ? .15f : .09f) + travel * (hit.heavy ? .14f : .10f));
                Arc(p, radius, r * (.008f + .028f * life), 0, 360, 40, ink);
                if (contact) continue;
                Arc(p, radius - r * .026f, r * .012f, 0, 360, 36, Fade(Pearl, life * life));
                int segments = hit.heavy ? 8 : 4;
                float step = 360f / segments;
                for (int i = 0; i < segments; ++i)
                    Arc(p, radius + r * .033f, r * .016f, step * i + 35 * travel, step * .56f * life,
                        6, ink);
            }
        }

        // Light only occupied glass sensors, underneath the targets and notes.
        void LightZones(Vector3 glass, float r, ulong zones)
        {
            Color32 tint = Tint(0x2a4145);
            float center = r * CabinetSize.CenterEdge;
            float inner = r * CabinetSize.InnerEdge;
            float outer = r * CabinetSize.OuterEdge;
            if ((zones & (1UL << 24)) != 0) Arc(glass, center, center, 0, 360, 48, tint);
            for (int lane = 0; lane < 8; lane++)
            {
                ulong bits = zones >> lane;
                float a = lane * 45;
                if ((bits & (1UL << 16)) != 0)
                {
                    Arc(glass, inner, inner - center, a, 45, 12, tint);
                    Arc(glass, outer, outer - inner, a + 11.25f, 22.5f, 6, tint);
                }
                if ((bits & (1UL << 40)) != 0)
                    Arc(glass, outer, outer - inner, a - 11.25f, 22.5f, 6, tint);
                if ((bits & (1UL << 8)) != 0)
                    Arc(glass, CabinetSize.GlassRadius, CabinetSize.GlassRadius - outer, a + 11.25f, 22.5f, 6, tint);
                if ((bits & (1UL << 32)) != 0)
                    Arc(glass, CabinetSize.GlassRadius, CabinetSize.GlassRadius - outer, a - 11.25f, 22.5f, 6, tint);
            }
        }

        public void Begin(float r, bool playing, bool showDots = true, ulong zones = 0)
        {
            vertices.Clear();
            indices.Clear();
            colors.Clear();
            // Sink the glass behind the targets. Markers stay on the hit plane.
            const float menu = CabinetSize.MenuRadius;
            const float edge = CabinetSize.GlassRadius;
            Vector3 glass = new Vector3(0, 0, r * .056f);
            Arc(glass, edge, edge, 0, 360, 96, Charcoal);
            if (zones != 0) LightZones(glass, r, zones);
            Arc(glass, edge, r * .008f, 0, 360, 96, Rail);
            if (!showDots)
            {
                // Printed scale around the glass. Eight long marks line up with the dots.
                for (int i = 0; i < 128; ++i)
                {
                    bool major = i % 16 == 8;
                    Arc(glass, menu * 1.183f, menu * (major ? .055f : .022f),
                        i * 360f / 128 - .35f, .7f, 1, major ? Vermilion : Rail);
                }
                return;
            }
            if (playing)
                for (int i = 0; i < 8; ++i)
                    Arc(glass, r * TapNote.SpawnRadius, r * .009f, ZoneCrossing.CenterDegrees(i) - 9, 18, 6, Rail);
            Arc(glass, r * 1.005f, r * .01f, 0, 360, 128, Tint(0x697376));
            for (int i = 0; i < 8; ++i) Target(i, r);
            if (playing) DrawImpacts(r, Time.unscaledTime);
        }

        public void Target(int zone, float r)
        {
            Vector3 target = Radial(ZoneCrossing.CenterDegrees(zone)) * r;
            Arc(target, r * .050f, r * .050f, 0, 360, 32, Ink);
            Arc(target, r * .040f, r * .040f, 0, 360, 32, Pearl);
        }

        // Menu faces share the playfield mesh and sit just behind the HUD text.
        public void MenuButton(float scale, int x, int y, int width, int height, bool primary, bool focused, bool selected = false)
        {
            float r = 14 * scale;
            float dx = width * scale / 2 - r, dy = height * scale / 2 - r;
            void Face(float radius, float offset, Color32 color)
            {
                var center = new Vector3(x * scale, (y + offset) * scale, 0);
                var a = center + new Vector3(-dx, dy, 0);
                var b = center + new Vector3(-dx, -dy, 0);
                var c = center + new Vector3(dx, dy, 0);
                var d = center + new Vector3(dx, -dy, 0);
                var up = new Vector3(0, radius, 0);
                var right = new Vector3(radius, 0, 0);
                Quad(a + up, b + up * -1, c + up, d + up * -1, color);
                Quad(a + right * -1, b + right * -1, a, b, color);
                Quad(c, d, c + right, d + right, color);
                Arc(a, radius, radius, 270, 90, 6, color);
                Arc(b, radius, radius, 180, 90, 6, color);
                Arc(c, radius, radius, 0, 90, 6, color);
                Arc(d, radius, radius, 90, 90, 6, color);
            }
            if (focused) Face(r + 6 * scale, -3, Aqua);
            Face(r, -6, primary ? Tint(0xa12d23) : Tint(0x92978e));
            Face(r, 0, primary ? Vermilion : selected ? Gold : Pearl);
        }

        public void Note(int zone, float r, float progress, bool paired = false)
        {
            if (vertices.Count > 53000) return;
            Vector3 center = Radial(ZoneCrossing.CenterDegrees(zone)) * (r * TapNote.ApproachRadius(progress));
            Ring(center, r * Entry(progress), NoteColor(NoteKind.Tap, paired));
        }

        void Ring(Vector3 center, float r, Color32 color)
        {
            // Leave the center clear so the white target stays visible at impact.
            Arc(center, r * .113f, r * .056f, 0, 360, 36, Ink);
            Arc(center, r * .105f, r * .040f, 0, 360, 36, color);
            Arc(center, r * .105f, r * .009f, 0, 360, 36, Pearl);
        }

#if WASHING_QUEST
        public void KeyCursor(int hand, Vector3 point)
        {
            point.z = -.003f;
            Arc(point, .014f, .005f, 0, 360, 24, Ink);
            Arc(point, .013f, .003f, 0, 360, 24, hand == 0 ? Aqua : Vermilion);
        }
#endif

        public void Hand(int hand, Vector3 tip, bool projected)
        {
            Color32 color = hand == 0 ? Aqua : Vermilion;
            if (projected) tip.z = -.015f;
            Arc(tip, .025f, .006f, 0, 360, 24, color);
            Arc(tip, .008f, .008f, 0, 360, 16, Pearl);
            if (projected) return;
            // The thin projected shadow closes around the cursor on contact.
            tip.z = 0;
            Arc(tip, .03f, .002f, 0, 360, 24, color);
        }

#if !WASHING_QUEST
        public void Submit()
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }
#endif
    }
}
