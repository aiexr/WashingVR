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
        public virtual string Description => "Local";
        public bool Local => Folder != null;

        protected SongEntry(string title, int bpm, string? folder = null)
        {
            Title = title;
            Bpm = bpm;
            Folder = folder;
        }

        public static SongEntry[] Discover(string root)
        {
            var songs = new List<SongEntry>
            {
                new SongEntry("Pulse", 120), new SongEntry("Drift", 100), new SongEntry("Redline", 150)
            };
            if (!Directory.Exists(root)) return songs.ToArray();

            // Include incomplete pairs so Play can report an import failure.
            // Defer parsing and PCM allocation until the player chooses a track.
            void AddFolder(string path, string title)
            {
                if (File.Exists(Path.Combine(path, "chart.txt")) || File.Exists(Path.Combine(path, "audio.wav")))
                    songs.Add(new SongEntry(title, 0, path));
            }
            AddFolder(root, "Local");
            try
            {
                var folders = Directory.GetDirectories(root);
                Array.Sort(folders, StringComparer.Ordinal);
                foreach (var path in folders)
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
                    AddFolder(path, Path.GetFileName(path));
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The built-in songs remain playable if storage is inaccessible.
            }
            return songs.ToArray();
        }
    }
}
