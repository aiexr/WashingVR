#nullable enable
using System;
using System.Collections.Generic;
using System.IO;

namespace WashingVR.ChartImport
{
    public class SongEntry
    {
        public readonly string Title;
        public readonly int Bpm;
        public readonly string? Folder;
        // The song identifies a record across rescans. Chart keys distinguish its difficulties.
        public readonly string SongId, Collection, ChartKey;
        public virtual string Description => ChartKey.Length == 0 ? "Local" : ChartKey;
        public virtual string DifficultyLabel => Description;
        public virtual string Artist => "";
        public virtual string SearchAliases => "";
        public bool Local => Folder != null;

        protected SongEntry(string title, int bpm, string? folder = null, string? songId = null,
            string collection = "Originals", string chartKey = "")
        {
            Title = title;
            Bpm = bpm;
            Folder = folder;
            SongId = songId ?? "BuiltIn/" + title;
            Collection = collection;
            ChartKey = chartKey;
        }

        public static SongEntry[] Discover(string root)
        {
            var songs = new List<SongEntry>
            {
                new SongEntry("Pulse", 120), new SongEntry("Drift", 100), new SongEntry("Redline", 150)
            };
            // Include incomplete pairs so Play can report an import failure.
            // Defer parsing and PCM allocation until the player chooses a track.
            void Visit(string path, string relative, string collection, int depth)
            {
                try
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
                    if (File.Exists(Path.Combine(path, "chart.txt")) || File.Exists(Path.Combine(path, "audio.wav")))
                    {
                        // The desktop importer names sibling charts "Title [difficulty]".
                        string title = depth == 0 ? "Local" : Path.GetFileName(path);
                        int split = title.LastIndexOf(" [", StringComparison.Ordinal);
                        if (split > 0 && split + 3 < title.Length && title.EndsWith("]", StringComparison.Ordinal))
                        {
                            string level = title.Substring(split + 2, title.Length - split - 3);
                            title = title.Substring(0, split);
                            songs.Add(new SongEntry(title, 0, path, "Set/" + collection + "/" + title, collection, level));
                        }
                        else songs.Add(new SongEntry(title, 0, path, "Import/" + relative, collection));
                    }
                    if (depth == 16) return;
                    var folders = Directory.GetDirectories(path);
                    Array.Sort(folders, StringComparer.Ordinal);
                    foreach (var child in folders)
                    {
                        string name = Path.GetFileName(child);
                        if (name.StartsWith(".", StringComparison.Ordinal)) continue;
                        Visit(child, depth == 0 ? name : relative + "/" + name,
                            depth == 0 ? "Imports" : "Imports/" + relative, depth + 1);
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // Keep the rest of the library playable if a folder is inaccessible.
                }
            }
            if (Directory.Exists(root)) Visit(root, "", "Imports", 0);
            return songs.ToArray();
        }
    }
}
