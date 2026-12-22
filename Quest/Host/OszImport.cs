using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using WashingVR.ChartImport;

namespace WashingVR.Quest;

static class OszImport
{
    const int MiB = 1024*1024;

    // Only generated names reach the filesystem. Resolve AudioFilename against the
    // archive index, and share one copy of each compressed track across its charts.
    public static void ConvertSet(string path, SongLibrary library, CancellationToken stop)
    {
        SongLibrary.CheckFile(path,512L*MiB);
        using var source = File.OpenRead(path);
        string id = Convert.ToHexString(SHA256.HashData(source));
        string target = Path.Combine(library.Converted,id);
        if (Directory.Exists(target)) { ++library.Existing; return; }
        source.Position = 0;
        using var zip = new ZipArchive(source,ZipArchiveMode.Read);
        if (zip.Entries.Count > 8192) throw new InvalidDataException();
        var files = new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in zip.Entries)
        {
            string name = entry.FullName.Replace('\\','/');
            if (name.StartsWith('/') || name.Contains(':') || name.Split('/').Contains(".."))
                throw new InvalidDataException("Unsafe archive path.");
            if (name.StartsWith("__MACOSX/") || name.EndsWith('/')) continue;
            if (!files.TryAdd(name,entry)) throw new InvalidDataException("Duplicate entry.");
        }
        var charts = files.Keys.Where(n=>n.EndsWith(".osu",StringComparison.OrdinalIgnoreCase)).ToArray();
        if (charts.Length is 0 or > 128) throw new InvalidDataException("Invalid chart count.");
        string stage = Path.Combine(library.Converted,".import-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        int count = 0, remaining = 256*MiB;
        var tracks = new Dictionary<ZipArchiveEntry,string>();
        try
        {
            foreach (string name in charts)
            {
                stop.ThrowIfCancellationRequested();
                string body;
                ZipArchiveEntry audio;
                try
                {
                    using var data = new MemoryStream();
                    Copy(files[name],data,MiB,stop);
                    body = new UTF8Encoding(false,true).GetString(data.ToArray()).TrimStart('\uFEFF');
                    if (!body.StartsWith("osu file format v",StringComparison.Ordinal)) throw new FormatException();
                    var map = new OsuMap(body);
                    string key = name[..(name.LastIndexOf('/')+1)] + map.Audio;
                    if (map.Audio.IndexOfAny(['/', '\\', ':']) >= 0 ||
                        Path.GetExtension(map.Audio).ToLowerInvariant() is not (".mp3" or ".ogg" or ".wav") ||
                        !files.TryGetValue(key,out audio)) throw new FormatException();
                }
                catch (Exception e) when (SongLibrary.BadFile(e)) { ++library.Failed; continue; }
                if (!tracks.TryGetValue(audio,out string folder))
                {
                    folder = Directory.CreateDirectory(Path.Combine(stage,tracks.Count.ToString())).FullName;
                    string ext = Path.GetExtension(audio.Name).ToLowerInvariant();
                    using var output = File.Create(Path.Combine(folder,"track"+ext));
                    Copy(audio,output,Math.Min(remaining,64*MiB),stop);
                    remaining -= (int)output.Length;
                    tracks.Add(audio,folder);
                }
                File.WriteAllText(Path.Combine(folder,$"{count:D3}.osu"),body);
                ++count;
            }
            if (count == 0) return;
            stop.ThrowIfCancellationRequested();
            Directory.Move(stage,target);
            library.Added += count;
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage,true); }
    }

    static void Copy(ZipArchiveEntry entry, Stream output, int limit, CancellationToken stop)
    {
        if (entry.Length <= 0 || entry.Length > limit) throw new InvalidDataException();
        using var input = entry.Open();
        byte[] buffer = new byte[65536];
        int n;
        while ((n = input.Read(buffer)) > 0)
        {
            stop.ThrowIfCancellationRequested();
            if ((limit -= n)<0) throw new InvalidDataException();
            output.Write(buffer,0,n);
        }
        if (output.Length != entry.Length) throw new InvalidDataException();
    }
}
