using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WashingVR.Quest;
using WashingVR.Core;
using WashingVR.ChartImport;
using WashingVR.UI;

namespace WashingVR.Quest
{
    // Packed game-space values shared with the C++ vertex stream.
    public struct Vector2(float x, float y)
    {
        public float x = x, y = y;
        public readonly float sqrMagnitude => x * x + y * y;
    }

    public struct Vector3(float x, float y, float z)
    {
        public float x = x, y = y, z = z;
        public static readonly Vector3 one = new(1, 1, 1), zero = default;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x+b.x, a.y+b.y, a.z+b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x-b.x, a.y-b.y, a.z-b.z);
        public static Vector3 operator *(Vector3 a, float s) => new(a.x*s, a.y*s, a.z*s);
    }

    public struct Color32(byte r, byte g, byte b, byte a)
    {
        public byte r = r, g = g, b = b, a = a;
    }

    public struct Color(float r, float g, float b, float a)
    {
        public float r = r, g = g, b = b, a = a;
        public static implicit operator Color(Color32 c) => new(c.r/255f,c.g/255f,c.b/255f,c.a/255f);
        static byte Pack(float f) => (byte)Math.Clamp(f * 255 + .5f, 0, 255);
        public static implicit operator Color32(Color c) => new(Pack(c.r),Pack(c.g),Pack(c.b),Pack(c.a));
        public static Color Lerp(Color x, Color y, float t) => new(
            x.r+(y.r-x.r)*t, x.g+(y.g-x.g)*t, x.b+(y.b-x.b)*t, x.a+(y.a-x.a)*t);
    }

    static class Mathf
    {
        public const float PI = MathF.PI, Deg2Rad = PI/180;
        public static float Sin(float f) => MathF.Sin(f);
        public static float Cos(float f) => MathF.Cos(f);
        public static float Min(float a, float b) => Math.Min(a,b);
        public static int Max(int a,int b) => Math.Max(a,b);
        public static float Abs(float f) => Math.Abs(f);
        public static float Max(float a, float b) => Math.Max(a,b);
        public static float Clamp(float f, float min, float max) => Math.Clamp(f,min,max);
        public static int Clamp(int f, int min, int max) => Math.Clamp(f,min,max);
        public static float Clamp01(float f) => Math.Clamp(f,0,1);
        public static float Repeat(float f, float period) => f - MathF.Floor(f/period)*period;
    }

    struct Vertex(Vector3 point, Color32 ink, Vector3 normal, Vector2 uv)
    {
        public Vector3 point = point;
        public Color32 ink = ink;
        public Vector3 normal = normal;
        public Vector2 uv = uv;
    }

    unsafe struct SceneState
    {
        public Vector3 board;
        public float scale, moving, phase, travel;
        public fixed float press[8];
        public int handModel;
    }

    sealed class Text
    {
        public string text;
        public Color color;
        public int fontSize;
        public byte[] font;
        public Vector2 anchoredPosition, sizeDelta;
        public Vector3 localScale = Vector3.one;
        public Text rectTransform => this;

        // FontAtlas.java packs 16 columns, 96 px cells, 68 px em, baseline at 69 px.
        public void Draw(List<Vertex> vertices, List<int> indices, bool small, TitleGlyphs glyphs)
        {
            if (string.IsNullOrEmpty(text) || color.a <= 0) return;
            float width = 0;
            foreach (var c in text) width += glyphs.Lookup(c,font,small).advance;
            const float unit = CabinetSize.MenuRadius / 500;
            float scale = Math.Min(fontSize * localScale.x / 68, sizeDelta.x / Math.Max(1,width)) * unit;
            float left = anchoredPosition.x * unit - (width / 2 + 8) * scale;
            float top = anchoredPosition.y * unit + 44 * scale;
            foreach (var c in text)
            {
                var (glyph,advance) = glyphs.Lookup(c,font,small);
                if (c != ' ')
                {
                    int n = vertices.Count;
                    // Keep filtered samples off adjacent atlas cells, especially
                    // the empty right half of each overlapping number quad.
                    bool digit = c >= '0' && c <= '9' && !small;
                    int x0 = digit ? 4 : 1, x1 = digit ? 56 : 95;
                    int y0 = digit ? 12 : 1, y1 = digit ? 78 : 95;
                    void Corner(int x,int y) => vertices.Add(new Vertex(
                        new Vector3(left+x*scale,top-y*scale,-.006f),color,default,
                        new Vector2((glyph%16+x/96f)/16f, (glyph/16+y/96f)/20f)));
                    Corner(x0,y0); Corner(x0,y1); Corner(x1,y0); Corner(x1,y1);
                    indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                    indices.Add(n+2); indices.Add(n+1); indices.Add(n+3);
                }
                left += advance * scale;
            }
        }
    }
}

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        readonly TitleGlyphs glyphs = new();
        readonly byte[] display = Platform.Font("display"), labels = Platform.Font("labels");
        Text Line(string name, float y, int size, Color color) => new()
        {
            anchoredPosition = new Vector2(0,y), sizeDelta = new Vector2(1400,120),
            font = size >= 36 ? display : labels, fontSize = size, color = color
        };

        // Index the font on the library worker before making any non-ASCII titles selectable.
        internal void PrepareTitles(SongEntry[] entries)
        {
            static bool NeedsFont(string text)
            {
                foreach (char c in text) if (c >= 128) return true;
                return false;
            }
            foreach (var entry in entries)
                if (NeedsFont(entry.Title) || NeedsFont(entry.Artist) || NeedsFont(entry.Description) || NeedsFont(entry.Collection))
                {
                    glyphs.Open();
                    return;
                }
        }

        internal void DrawLabels(List<Vertex> vertices, List<int> indices)
        {
            ++glyphs.Frame;
            void Draw(Text text) => text.Draw(vertices,indices,text.font == labels,glyphs);
            Draw(header); Draw(value); Draw(detail);
            for (int i=0; i<line; ++i) Draw(lines[i]);
        }
    }
}

namespace WashingVR.Rendering
{
    sealed partial class BoothGeometry
    {
        public void Upload(int slot)
        {
            var data = new Vertex[positions.Count];
            for (int i=0; i<data.Length; ++i)
                data[i] = new Vertex(positions[i],colors[i],normals[i],bulbs[i]);
            Platform.Upload(slot,data,CollectionsMarshal.AsSpan(triangles));
        }
    }

    sealed class ArcadeBooth
    {
        public SceneState State = new() { scale = CabinetSize.FrameScale };
        public ArcadeBooth()
        {
            BoothGeometry.Room().Upload(0);
            BoothGeometry.Cabinet().Upload(1);
        }

        public unsafe void Buttons(int down)
        {
            for (int i=0; i<8; ++i)
                State.press[i] = Mathf.Clamp01(State.press[i] +
                    Time.unscaledDeltaTime * ((down & (1<<i)) != 0 ? 60 : -10));
        }

        public void Lights(bool moving, float phase)
        {
            State.moving = moving ? 1 : 0;
            State.phase = phase;
            if (moving) State.travel = (State.travel + Time.unscaledDeltaTime / 12) % 1;
        }
    }

    public sealed partial class OrbitView
    {
        internal readonly CoverCache Covers = new();
        readonly List<(int first,int layer)> coverQuads = new(4);
        readonly List<Vertex> stream = new(16384);
        public void Submit(OrbitHud hud)
        {
            stream.Clear();
            for (int i=0; i<vertices.Count; ++i)
                stream.Add(new Vertex(vertices[i],colors[i],default,new Vector2(-1,0)));
            // HUD vertices have no lighting normal. Positive Z selects a jacket layer.
            foreach (var (first,layer) in coverQuads)
                for (int n=0; n<4; ++n)
                {
                    var corner = stream[first+n];
                    corner.normal.z = layer + 1;
                    corner.uv = new Vector2(n/2,n%2);
                    stream[first+n] = corner;
                }
            coverQuads.Clear();
            hud.DrawLabels(stream,indices);
            Platform.Upload(2,CollectionsMarshal.AsSpan(stream),CollectionsMarshal.AsSpan(indices));
        }
    }
}
