using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using WashingVR.Quest;
using WashingVR.ChartImport;
using WashingVR.Gameplay;
using WashingVR.Core;

// Exercise the actual Quest director on desktop. Stand in only for Android,
// OpenXR and the audio callback. The build supplies the packed songs and fonts.
if (Marshal.SizeOf<FrameInput>() != 884 || Marshal.OffsetOf<FrameInput>("menu").ToInt32() != 880 || Marshal.SizeOf<SceneState>() != 64 ||
    Marshal.SizeOf<Vertex>() != 36) throw new Exception("Native ABI mismatch");
var root = Directory.CreateTempSubdirectory();
try
{
    Platform.Import = Directory.CreateDirectory(Path.Join(root.FullName,"Import")).FullName;
    PlayerPrefs.Open(root.FullName);
    PlayerPrefs.SetInt("WashingVR.tapMode",1);
    var game = new PulseDirector();
    game.Draw(default,true);
    System.Threading.Thread.Sleep(220);
    var state = game.Draw(default,true);
    Platform.Capture("lobby");
    foreach (string name in new[]{"Pulse","Drift","Redline"})
    {
        using var wav = new MemoryStream(Platform.Asset(name+".wav"));
        var song = new LocalSong(System.Text.Encoding.UTF8.GetString(Platform.Asset(name+"Chart.txt")),wav);
        if (song.Notes.Length == 0) throw new Exception(name);
    }
    var input = new FrameInput();
    input.right.flags = 18;
    game.Draw(input,true);
    if (Platform.Seconds != -1) throw new Exception("Start failed");
    input.right.flags = 16;
    game.Draw(input,true);
    var chart = SimaiChart.Parse(File.ReadAllText("Quest/build/assets/PulseChart.txt"));
    foreach (var group in chart.GroupBy(n => n.Seconds))
    {
        Platform.Seconds = group.Key - .12;
        game.Draw(default,true);
        input = default;
        int i = 0;
        foreach (var note in group)
        {
            float angle = CabinetSize.LaneDegrees(note.Zone) * MathF.PI/180;
            float radius = i == 0 ? CabinetSize.ButtonRadius : CabinetSize.DotRadius;
            var hand = new HandState { flags=17, position=state.board +
                new Vector3(MathF.Sin(angle)*radius, MathF.Cos(angle)*radius,-.18f) };
            if (i++ == 0) input.left = hand; else input.right = hand;
        }
        Platform.Seconds = group.Key;
        game.Draw(input,true);
        Platform.Seconds += .02;
        game.Draw(input,true);
        if (group.Key==5) Platform.Capture("playing");
    }
    Platform.Seconds = 21;
    game.Draw(default,true);
    game.Close();
    PlayerPrefs.Open(root.FullName);
    if (!File.ReadAllText(Path.Combine(root.FullName,"player.json")).Contains("1000000"))
        throw new Exception("Pulse best missing after restart");
    if (Platform.Pulses != 40) throw new Exception($"Expected 40 haptics, got {Platform.Pulses}");
    game = new PulseDirector();
    input = new FrameInput { right = new HandState { flags = 18 } };
    game.Draw(input,true);
    game.Draw(new FrameInput { menu=1, left=new HandState {stick=new Vector2(0,.7f)} },true);
    if (Platform.Playing) throw new Exception("Menu did not pause");
    game.Close();
    game = new PulseDirector();
    game.Draw(input,true);
    game.Draw(default,false);
    if (Platform.Playing) throw new Exception("Focus loss did not pause");
    game.Close();
    PulseDirector.CheckHeight(root.FullName);
    PulseDirector.CheckRefreshRate(root.FullName);
    PulseDirector.CheckInteractions();
    PulseDirector.CheckLibrary(root.FullName);
    WashingVR.Rendering.OrbitView.CheckImpactColors();
    WashingVR.Rendering.OrbitView.CheckNotes();
    Console.WriteLine("Quest host passed. Three charts, 40 perfect hits, both rings, haptics, save reload and focus loss.");
}
finally { root.Delete(true); }

namespace WashingVR.Quest
{
    static class Platform
    {
        public static string Import;
        public static int Pulses;
        public static volatile bool Excerpt;
        public static int Samples;
        public static void PlayExcerpt(string path, System.Threading.CancellationToken stop)
        {
            ++Samples;
            Excerpt = true;
            stop.WaitHandle.WaitOne();
            Excerpt = false;
        }
        public static double Seconds;
        public static bool Playing;
        public static float[] Rates = [];
        public static float Requested = -1, ActiveRate = 72;
        public static bool RejectRate;
        public static float[] RefreshRates() => Rates;
        public static float CurrentRate() => ActiveRate;
        public static bool RequestRate(float rate)
        {
            Requested = rate;
            return !RejectRate && (rate == 0 || Rates.Contains(rate));
        }
        public static byte[] Asset(string name) => File.ReadAllBytes("Quest/build/assets/"+name);
        public static int CoverDecodes, CoverUploads, CoverCorners;
        public static int[] DecodeCover(string path)
        {
            System.Threading.Interlocked.Increment(ref CoverDecodes);
            if (File.ReadAllText(path) != "valid") throw new InvalidDataException();
            return new int[CoverCache.Size*CoverCache.Size];
        }
        public static void Cover(int slot,int[] pixels)
        {
            if ((uint)slot >= CoverCache.Capacity) throw new Exception("Invalid jacket slot");
            ++CoverUploads;
        }
        public static int GlyphCount, MenuVertices;
        static readonly Dictionary<int,byte[]> glyphs = new();
        public static void Glyph(int slot, byte[] pixels)
        {
            if (pixels.Length != 96*96 || pixels.Max()==0) throw new Exception("Blank title glyph");
            ++GlyphCount;
            if (output!=null) glyphs[slot]=(byte[])pixels.Clone();
        }
        public static byte[] Font(string name) => Asset(name+".bin")[..96];
        public static void Center() {}
        public static void Pulse(int hand,float strength,float duration) { if (duration>0) ++Pulses; }
        public static LocalSong Decode(string text,string path,System.Threading.CancellationToken stop)
        {
            using var stream = File.OpenRead(path);
            var wav = new LocalSong(text,stream);
            if (wav.Channels != 1) throw new Exception("Expected mono fixture");
            return new LocalSong(text,wav.Samples,wav.Rate);
        }
        public static nint Audio(LocalSong data) => 1;
        public static double music_time(nint stream) => Seconds;
        public static void music_destroy(nint stream) {}
        public static void music_stop(nint stream) => Playing=false;
        public static void music_seek(nint stream,double start,float rate,double elapsed,int preview)
        {
            Seconds=elapsed;
            Playing=true;
        }
        static readonly string output = Environment.GetEnvironmentVariable("WASHING_MESH_DIR");
        public static void Upload(int slot,Span<Vertex> data,Span<int> indices)
        {
            if (slot == 2)
            {
                MenuVertices = data.Length;
                CoverCorners = 0;
                foreach (var v in data)
                {
                    if (v.normal.z <= 0) continue;
                    if (v.uv.x != CoverCorners%4/2 || v.uv.y != CoverCorners%2)
                        throw new Exception("Flipped cover");
                    ++CoverCorners;
                }
            }
            if (indices.IsEmpty || indices.Length%3!=0) throw new Exception("Invalid triangles");
            foreach (var index in indices)
                if ((uint)index>=data.Length) throw new Exception("Index outside vertex data");
            if (output==null) return;
            File.WriteAllBytes(Path.Join(output, slot+".v"),MemoryMarshal.AsBytes(data));
            File.WriteAllBytes(Path.Join(output, slot+".i"),MemoryMarshal.AsBytes(indices));
        }
        public static void Capture(string name)
        {
            if (output==null) return;
            // Atlas slots can be reused after a restart or when browsing a large library.
            foreach (var (slot,pixels) in glyphs)
                File.WriteAllBytes(Path.Join(output,name+"-glyph"+slot+".bin"),pixels);
            foreach (var suffix in new[]{".v",".i"})
                File.Copy(Path.Join(output,"2"+suffix),Path.Join(output,name+suffix),true);
        }
    }
}
