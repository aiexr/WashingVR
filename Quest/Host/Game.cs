using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using WashingVR.Core;
using WashingVR.ChartImport;
using WashingVR.Quest;

namespace WashingVR.Gameplay;

public sealed partial class PulseDirector
{
    bool LoadTrack(SongEntry track)
    {
        if (track == loaded) return true;
        try
        {
            LocalSong data;
            if (track.Local)
            {
                data = LocalSong.Load(track.Folder);
                if (data == null) return false;
            }
            else
            {
                using var audio = new MemoryStream(Platform.Asset(track.Title + ".wav"));
                data = new LocalSong(Encoding.UTF8.GetString(Platform.Asset(track.Title + "Chart.txt")), audio);
            }
            // Stable across APK upgrades, Android mount points and import root changes.
            string location = track.Local ? "Import/" + Path.GetRelativePath(Platform.Import,track.Folder)
                                          : "BuiltIn/" + track.Title;
            string id = location + "\n" + data.ChartBody;
            static string Key(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
            speedKey = "WashingVR.approach." + Key(id);
            if (Array.Exists(data.Notes, n => n.Kind == NoteKind.Break)) id += "\nbreak-weight-5";
            bestKey = "WashingVR.best." + Key(id);
            song?.Dispose();
            song = new SongClock(data);
            playback = new PulsePlayback(data.Notes,song.Duration,!track.Local,track.Bpm);
            loaded = track;
            return true;
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            if (!track.Local) throw;
            return false;
        }
    }

    internal SceneState Draw(FrameInput input, bool focused)
    {
        Time.Tick();
        controls.Update(focused ? input : default);
        if (!focused || song.Failed)
        {
            if (playback.Active && !hud.Paused) Pause();
            if (previewing) { song.Stop(); previewing = false; }
            previewPending = false;
        }
        LateUpdate();
        return booth.State;
    }

    internal void Close()
    {
        song?.Dispose();
        settings.Save();
    }
}
