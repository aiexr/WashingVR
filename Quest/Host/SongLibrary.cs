using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using WashingVR.ChartImport;

namespace WashingVR.Quest;

// Keep paths and difficulty slots only. All difficulties share the original audio.
sealed class LibraryTrack(string title, string chart, string audio, int slot, string difficulty,
    string songId, string collection, string artist, string aliases)
    : SongEntry(title,0,Path.GetDirectoryName(chart),songId,collection,slot == 0 ? Path.GetFileName(chart) : slot.ToString())
{
    public override string Description => Slot > 0 && difficulty.Length > 0
        ? "Chart " + Slot + "   " + DifficultyLabel : DifficultyLabel;
    public override string DifficultyLabel => Slot == 0 ? difficulty :
        difficulty.Length > 0 ? "Lv. " + difficulty : "Chart " + Slot;
    public override string Artist => artist;
    public override string SearchAliases => aliases;
    public readonly string Chart = chart;
    public string AudioPath => audio;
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
    public int Skipped, Added, Existing, Failed, Sources, Unreadable;
    public SongEntry[] Tracks;
    static readonly UTF8Encoding Utf8 = new(false,true);
    static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = false,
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

    static string AstroFolder(string relative)
    {
        // Skip the copy's wrapper directories and the level's own folder.
        string[] parts = relative.Split('/');
        int start = 0;
        while (start < parts.Length-1 && parts[start].ToLowerInvariant() is "astrodx" or "files" or "levels" or "songs")
            ++start;
        return start == parts.Length-1 ? "AstroDX" : "AstroDX/" + string.Join("/",parts,start,parts.Length-start-1);
    }

    void AddLevel(List<LibraryTrack> tracks, string path, Romaji readings, CancellationToken stop)
    {
        string folder = Path.GetDirectoryName(path);
        string audio = Audio(folder);
        string text = ReadText(path);
        if (path.EndsWith(".osu",StringComparison.OrdinalIgnoreCase))
        {
            var map = new OsuMap(text);
            string performer = Title(map.Artist.Length == 0 ? map.AlternateArtist : map.Artist);
            tracks.Add(new LibraryTrack(Title(map.Title),path,audio,0,Title(map.Difficulty),
                "Converted/" + Path.GetRelativePath(Converted,folder),"Converted",performer,
                readings.Index(Title(map.Title),Title(map.AlternateTitle),performer,Title(map.AlternateArtist))));
            return;
        }

        var fields = AstroLevel.Fields(text);
        string title = Title(fields.GetValueOrDefault("title",""));
        if (title.Length == 0) title = Path.GetFileName(folder);
        string relative = Path.GetRelativePath(Songs,folder);
        string collection = AstroFolder(relative);
        string Field(string key) => Title(fields.GetValueOrDefault(key,""));
        string artist = Field("artist");
        string aliases = readings.Index(title,artist,Field("title_romanized"),Field("artist_romanized"),
            Field("title_yomi"),Field("artist_yomi"),Field("title_romaji"),Field("artist_romaji"));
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
                tracks.Add(new LibraryTrack(title,path,audio,slot,Title(level),"Songs/" + relative,collection,artist,aliases));
            }
            catch (Exception e) when (BadFile(e)) { ++Skipped; }
        }
        if (!found) ++Skipped;
    }

    public SongLibrary Scan(bool convert, CancellationToken stop)
    {
        Added = Skipped = Existing = Failed = Sources = Unreadable = 0;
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
        var readings = new Romaji();
        var tracks = new List<LibraryTrack>();
        foreach (string path in Files(Songs,"maidata.txt").Concat(Files(Converted,".osu")))
        {
            stop.ThrowIfCancellationRequested();
            ++Sources;
            try { AddLevel(tracks,path,readings,stop); }
            catch (UnauthorizedAccessException) { ++Unreadable; }
            catch (Exception e) when (BadFile(e)) { ++Skipped; }
        }
        Tracks = SongEntry.Discover(Path.Combine(root,"Import"))
            .Concat(tracks.OrderBy(t=>t.Title,StringComparer.OrdinalIgnoreCase).ThenBy(t=>t.Chart,StringComparer.Ordinal)
            .ThenBy(t=>t.Slot)).ToArray();
        return this;
    }

    IEnumerable<string> Files(string directory,string suffix,int depth = 0)
    {
        // USB-created directories can be visible to adb but unreadable by the
        // app. Report them and continue scanning accessible siblings.
        FileSystemInfo[] entries;
        try
        {
            var folder = new DirectoryInfo(directory);
            if (!folder.Exists || folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) yield break;
            entries = folder.GetFileSystemInfos("*",Options);
        }
        catch (UnauthorizedAccessException) { ++Unreadable; yield break; }
        foreach (var entry in entries)
        {
            if (entry is DirectoryInfo)
            {
                if (depth < 16)
                    foreach (string file in Files(entry.FullName,suffix,depth+1)) yield return file;
            }
            else if (suffix.StartsWith('.') ? entry.Name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)
                : entry.Name.Equals(suffix,StringComparison.OrdinalIgnoreCase))
                yield return entry.FullName;
        }
    }
}
