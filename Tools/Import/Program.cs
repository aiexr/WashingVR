using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using WashingVR.ChartImport;

if (args.Length is < 1 or > 2)
{
    Console.Error.WriteLine("Usage: dotnet run --project Tools/Import -- <folder|file.adx|file.zip|file.osz|file.osu> [destination]");
    return 2;
}

string destination = args.Length == 2 ? args[1] : OperatingSystem.IsWindows()
    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "AppData", "LocalLow", "WashingVR", "WashingVR", "Import")
    : "Import";
const int MiB = 1024 * 1024;
int imported = 0, skipped = 0, levels = 0;
long remaining = 1024L * MiB;
var files = new Dictionary<string, Func<Stream>>(StringComparer.OrdinalIgnoreCase);

void Register(string path, Func<Stream> open)
{
    if (files.Count >= 8192) throw new InvalidDataException("Too many files.");
    if (Regex.IsMatch(path, @"(?:^|/)(?:maidata\.txt|[^/]+\.(?:osu|mp3|ogg|wav))$", RegexOptions.IgnoreCase))
        if (!files.TryAdd(path, open)) throw new InvalidDataException("Duplicate file in level.");
}

static string SafeName(string name)
{
    string result = Regex.Replace(name, @"[^\p{L}\p{N} _+.-]", "").Trim(' ', '.');
    return result.Length == 0 ? "Local" : result[..Math.Min(48, result.Length)];
}

(string track, List<(string name, string body)> charts) ReadLevel(string path, string text)
{
    string folder = path[..(path.LastIndexOf('/') + 1)];
    var charts = new List<(string, string)>();
    if (path.EndsWith(".osu", StringComparison.OrdinalIgnoreCase))
    {
        if (!text.StartsWith("osu file format v", StringComparison.Ordinal))
            throw new FormatException("Invalid beatmap header.");
        var map = new OsuMap(text);
        if (map.Audio.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
            !Regex.IsMatch(map.Audio, @"\.(ogg|mp3|wav)\z", RegexOptions.IgnoreCase) ||
            !files.ContainsKey(folder + map.Audio))
            throw new FormatException("Missing sibling audio file.");
        charts.Add(($"{SafeName(map.Title)} [{SafeName(map.Difficulty)}]", text));
        return (folder + map.Audio, charts);
    }
    var fields = AstroLevel.Fields(text);
    string title = SafeName(fields.GetValueOrDefault("title", folder.TrimEnd('/').Split('/').Last()));
    string? audio = new[] { "ogg", "mp3", "wav" }.Select(ext => folder + "track." + ext).FirstOrDefault(files.ContainsKey);
    if (audio == null) throw new InvalidDataException("Missing track.ogg, track.mp3 or track.wav.");
    foreach (var field in fields)
    {
        if (!Regex.IsMatch(field.Key, @"^inote_[1-9]$", RegexOptions.IgnoreCase) || field.Value.Length == 0) continue;
        string body = "&first=" + fields.GetValueOrDefault("first", "0") + "\n&" + field.Key + "=" + field.Value;
        charts.Add(($"{title} [{field.Key[^1]}]", body));
    }
    if (charts.Count == 0) throw new InvalidDataException("Missing chart data.");
    return (audio, charts);
}

void Import()
{
    foreach (string chart in files.Keys.Where(k => k.EndsWith("maidata.txt", StringComparison.OrdinalIgnoreCase)
        || k.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)))
    {
        if (++levels > 512 || remaining <= 0) throw new InvalidDataException("Import limit reached.");
        try
        {
            using var input = files[chart]();
            using var data = new MemoryStream();
            CopyLimited(input, data, MiB);
            var (source, charts) = ReadLevel(chart, new UTF8Encoding(false, true).GetString(data.ToArray()).TrimStart('\uFEFF'));
            var work = Directory.CreateTempSubdirectory("WashingVR-");
            try
            {
                string audio = Path.Combine(work.FullName, "audio.wav");
                using (var track = files[source]())
                    Decode(track, Path.GetExtension(source)[1..].ToLowerInvariant(), audio);
                long bytes = new FileInfo(audio).Length;
                foreach (var (name, body) in charts)
                {
                    string target = Path.Combine(destination, name);
                    if (Directory.Exists(target)) { Skip(name + " already exists."); continue; }
                    try
                    {
                        if (Encoding.UTF8.GetByteCount(body) > 131072) throw new FormatException("Chart too large.");
                        using var pcm = File.OpenRead(audio);
                        var song = new LocalSong(body, pcm);
                        if (bytes > remaining) throw new InvalidDataException("Import size limit reached.");
                        remaining -= bytes;
                        Directory.CreateDirectory(destination);
                        string stage = Path.Combine(destination, ".import-" + Guid.NewGuid().ToString("N"));
                        Directory.CreateDirectory(stage);
                        try
                        {
                            File.WriteAllText(Path.Combine(stage, "chart.txt"), body);
                            File.Copy(audio, Path.Combine(stage, "audio.wav"));
                            Directory.Move(stage, target);
                        }
                        finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
                        Console.WriteLine($"Added {name} ({song.Notes.Length} notes)");
                        imported++;
                    }
                    catch (Exception e) when (e is FormatException or ArgumentException or IOException)
                    {
                        Skip(name + " — " + e.Message);
                    }
                }
            }
            finally { work.Delete(true); }
        }
        catch (Exception e) when (e is FormatException or InvalidDataException or IOException or ArgumentException)
        {
            Skip($"Level {levels} — " + e.Message);
        }
    }
}

void Skip(string reason)
{
    Console.Error.WriteLine("Skipped " + reason);
    skipped++;
}

static void CopyLimited(Stream source, Stream output, int limit)
{
    byte[] buffer = new byte[65536];
    int count;
    while ((count = source.Read(buffer)) > 0)
    {
        if ((limit -= count) < 0) throw new InvalidDataException("File exceeds the size limit.");
        output.Write(buffer, 0, count);
    }
}

static void Decode(Stream track, string ext, string audio)
{
    string source = audio + "." + ext;
    using (var output = File.Create(source)) CopyLimited(track, output, 64 * MiB);
    var start = new ProcessStartInfo("ffmpeg") { UseShellExecute = false };
    foreach (var arg in new[] { "-nostdin", "-v", "error", "-protocol_whitelist", "file", "-f", ext, "-i", source,
        "-vn", "-map_metadata", "-1", "-ac", "1", "-ar", "44100", "-c:a", "pcm_s16le", "-fs", "25165824", audio })
        start.ArgumentList.Add(arg);
    using var process = Process.Start(start)!;
    if (!process.WaitForExit(30000))
    {
        process.Kill(true);
        process.WaitForExit();
        throw new InvalidDataException("Audio conversion timed out.");
    }
    if (process.ExitCode != 0 || new FileInfo(audio).Length >= 24 * MiB)
        throw new InvalidDataException("Invalid or oversized audio.");
}

try
{
    string source = Path.GetFullPath(args[0]);
    if (source.EndsWith(".osu", StringComparison.OrdinalIgnoreCase) && File.Exists(source))
    {
        Register(Path.GetFileName(source), () => File.OpenRead(source));
        foreach (string sibling in Directory.EnumerateFiles(Path.GetDirectoryName(source)!))
        {
            if ((File.GetAttributes(sibling) & FileAttributes.ReparsePoint) != 0) continue;
            if (Regex.IsMatch(sibling, @"\.(ogg|mp3|wav)\z", RegexOptions.IgnoreCase))
                Register(Path.GetFileName(sibling), () => File.OpenRead(sibling));
        }
        Import();
    }
    else if (Directory.Exists(source))
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 12,
            AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (string path in Directory.EnumerateFiles(source, "*", options))
            Register(Path.GetRelativePath(source, path).Replace('\\', '/'), () => File.OpenRead(path));
        Import();
    }
    else
    {
        if (new FileInfo(source).Length > 512L * MiB) throw new InvalidDataException("Archive exceeds 512 MiB.");
        using var zip = ZipFile.OpenRead(source);
        if (zip.Entries.Count > 8192) throw new InvalidDataException("Too many archive entries.");
        foreach (var entry in zip.Entries)
        {
            string path = entry.FullName.Replace('\\', '/');
            if (path.StartsWith('/') || path.Contains(':') || path.Split('/').Contains(".."))
                throw new InvalidDataException("Unsafe archive path.");
            if (!path.StartsWith("__MACOSX/")) Register(path, entry.Open);
        }
        Import();
    }
    if (levels == 0) Skip("input with no maidata.txt or .osu files.");
    Console.WriteLine($"{imported} added, {skipped} skipped. Destination is {Path.GetFullPath(destination)}");
    return imported > 0 ? 0 : 1;
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or
    System.ComponentModel.Win32Exception or ArgumentException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
