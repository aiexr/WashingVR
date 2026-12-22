using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using WashingVR.ChartImport;

namespace WashingVR.Quest;

// Keep paths and difficulty slots only. All difficulties share the original audio.
sealed class LibraryTrack(string title, string chart, string audio, int slot, string difficulty)
    : SongEntry(title,0,Path.GetDirectoryName(chart))
{
    public override string Description => difficulty.Length > 18 ? difficulty[..17] + "…" : difficulty;
    public readonly string Chart = chart;
    public readonly int Slot = slot;

    public LocalSong Load(CancellationToken stop)
    {
        string text = SongLibrary.ReadText(Chart);
        string body = Slot == 0 ? text : AstroLevel.Difficulties(AstroLevel.Fields(text))
            .FirstOrDefault(d => d.slot == Slot).body;
        if (body == null) throw new FormatException("Difficulty removed.");
        SongLibrary.CheckFile(audio,64*1024*1024);
        return Platform.Decode(body,audio,stop);
    }
}

sealed class SongLibrary(string root)
{
    public readonly string Songs = Path.Combine(root,"Songs");
    public readonly string Converts = Path.Combine(root,"Converts");
    public readonly string Converted = Path.Combine(root,"Converted");
    public int Skipped, Added, Existing, Failed;
    public SongEntry[] Tracks;
    static readonly UTF8Encoding Utf8 = new(false,true);
    static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = true, MaxRecursionDepth = 16,
        AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden
    };

    internal static bool BadFile(Exception e) => e is IOException or InvalidDataException or
        UnauthorizedAccessException or FormatException or ArgumentException or OverflowException
        or IndexOutOfRangeException or NotSupportedException;

    public static void CheckFile(string path, long limit)
    {
        var info = new FileInfo(path);
        if (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.Length <= 0 || info.Length > limit)
            throw new InvalidDataException("Invalid source file.");
    }

    public static string ReadText(string path)
    {
        CheckFile(path,1024*1024);
        return Utf8.GetString(File.ReadAllBytes(path)).TrimStart('\uFEFF');
    }

    static string Title(string text) => new string(text.Normalize().Where(c => !char.IsControl(c)).Take(180).ToArray()).Trim();

    static string Audio(string folder)
    {
        var files = Directory.EnumerateFiles(folder)
            .Where(p => Path.GetFileName(p).StartsWith("track.",StringComparison.OrdinalIgnoreCase))
            .ToDictionary(Path.GetFileName,StringComparer.OrdinalIgnoreCase);
        foreach (var name in new[]{"track.ogg","track.mp3","track.wav"})
            if (files.TryGetValue(name,out string audio))
            {
                CheckFile(audio,64*1024*1024);
                return audio;
            }
        throw new InvalidDataException("Missing track.");
    }

    void AddLevel(List<LibraryTrack> tracks, string path, CancellationToken stop)
    {
        string folder = Path.GetDirectoryName(path);
        string audio = Audio(folder);
        string text = ReadText(path);
        if (path.EndsWith(".osu",StringComparison.OrdinalIgnoreCase))
        {
            var map = new OsuMap(text);
            tracks.Add(new LibraryTrack(Title(map.Title),path,audio,0,Title(map.Difficulty)));
            return;
        }

        var fields = AstroLevel.Fields(text);
        string title = Title(fields.GetValueOrDefault("title",""));
        if (title.Length == 0) title = Path.GetFileName(folder);
        bool found = false;
        foreach (var (slot,body) in AstroLevel.Difficulties(fields))
        {
            stop.ThrowIfCancellationRequested();
            found = true;
            try
            {
                // Unsupported patterns in one slot must not hide playable siblings.
                AstroLevel.ReadChart(body);
                string level = fields.GetValueOrDefault("lv_"+slot,"");
                string label = "Chart " + slot + (level.Length > 0 ? "   Lv. " + Title(level) : "");
                tracks.Add(new LibraryTrack(title,path,audio,slot,label));
            }
            catch (Exception e) when (BadFile(e)) { ++Skipped; }
        }
        if (!found) ++Skipped;
    }

    public SongLibrary Scan(bool convert, CancellationToken stop)
    {
        Added = Skipped = Existing = Failed = 0;
        Directory.CreateDirectory(Songs);
        Directory.CreateDirectory(Converts);
        if (convert)
        {
            if (Directory.CreateDirectory(Converted).Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Expected a local output directory.");
            foreach (string path in Files(Converts,".osz"))
            {
                stop.ThrowIfCancellationRequested();
                try { OszImport.ConvertSet(path,this,stop); }
                catch (Exception e) when (BadFile(e)) { ++Failed; }
            }
        }
        var tracks = new List<LibraryTrack>();
        foreach (string path in Files(Songs,"maidata.txt").Concat(Files(Converted,".osu")))
        {
            stop.ThrowIfCancellationRequested();
            try { AddLevel(tracks,path,stop); }
            catch (Exception e) when (BadFile(e)) { ++Skipped; }
        }
        Tracks = SongEntry.Discover(Path.Combine(root,"Import"))
            .Concat(tracks.OrderBy(t=>t.Title,StringComparer.OrdinalIgnoreCase).ThenBy(t=>t.Chart,StringComparer.Ordinal)
            .ThenBy(t=>t.Slot)).ToArray();
        return this;
    }

    static IEnumerable<string> Files(string directory,string suffix)
    {
        if (!Directory.Exists(directory) || File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            yield break;
        foreach (string path in Directory.EnumerateFiles(directory,"*",Options))
            if (suffix.StartsWith('.') ? path.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)
                : Path.GetFileName(path).Equals(suffix,StringComparison.OrdinalIgnoreCase))
                yield return path;
    }
}
