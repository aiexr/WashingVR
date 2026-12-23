using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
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
            UseTrack(track,data);
            return true;
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            if (!track.Local) throw;
            return false;
        }
    }

    void UseTrack(SongEntry track, LocalSong data)
    {
        // Stable across APK upgrades, Android mount points and import root changes.
        string location = track is LibraryTrack ? Path.GetRelativePath(Path.GetDirectoryName(Platform.Import),track.Folder)
                        : track.Local ? "Import/" + Path.GetRelativePath(Platform.Import,track.Folder)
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
    }

    readonly CancellationTokenSource shutdown = new();
    Task<SongLibrary> scan;
    Task<LocalSong> loading;
    bool converting, practice, wasFocused;
    float repeatAt;
    int direction;

    void ScanLibrary(bool convert)
    {
        if (scan != null) return;
        converting = convert;
        hud.Scanning(convert);
        var library = new SongLibrary(Path.GetDirectoryName(Platform.Import));
        scan = Task.Run(() =>
        {
            library.Scan(convert,shutdown.Token);
            shutdown.Token.ThrowIfCancellationRequested();
            hud.PrepareTitles(library.Tracks);
            return library;
        });
    }

    bool StartLoading(bool forPractice)
    {
        if (hud.Track == loaded || hud.Track is not LibraryTrack track) return false;
        practice = forPractice;
        hud.Loading();
        loading = Task.Run(() => track.Load(shutdown.Token));
        return true;
    }

    void UpdateLibrary()
    {
        // Never replace the selection during practice, a run or its scorecard.
        if (scan?.IsCompleted == true && (hud.Browsing || hud.LibraryOpen || hud.ChoosingFolder || hud.Searching))
        {
#if ANDROID
            string message = scan.IsCompletedSuccessfully
                ? $"Library: {scan.Result.Sources} sources, {scan.Result.Tracks.Length} charts including built-ins, {scan.Result.Skipped} skipped, {scan.Result.Unreadable} inaccessible"
                : $"Library scan failed: {scan.Exception?.GetBaseException().GetType().Name}";
            Android.Util.Log.Info("WashingVR",message);
#endif
            view.Covers.Clear();
            hud.Refresh(scan.IsCompletedSuccessfully ? scan.Result : null,converting);
            scan = null;
        }
        if (loading?.IsCompleted == true)
        {
            var task = loading;
            loading = null;
            if (task.IsCompletedSuccessfully)
            {
                UseTrack(hud.Track,task.Result);
                if (practice) OpenPractice(); else Begin();
            }
            else
            {
                if (task.IsFaulted) Console.Error.WriteLine(task.Exception.GetBaseException().GetType().Name);
                hud.AudioUnavailable("Check chart and audio");
            }
        }

        if (hud.Browsing && (hands[0].Pressed(64) || hands[1].Pressed(64)))
        {
            hud.ChangeDifficulty(hands[0].Pressed(64) ? -1 : 1);
            return;
        }
        float axis = hands[1].Stick.x;
        int step = hud.Browsing && Math.Abs(axis) > .65f ? Math.Sign(axis) : 0;
        if (step != 0 && (step != direction || Time.unscaledTime >= repeatAt))
        {
            hud.Browse(step);
            repeatAt = Time.unscaledTime + (step == direction ? .10f : .35f);
        }
        direction = step;
    }

    internal SceneState Draw(FrameInput input, bool focused)
    {
        Time.Tick();
        controls.Update(focused ? input : default);
        if (focused && !wasFocused) hud.RestoreRefreshRate();
        wasFocused = focused;
        if (focused && hud.EditingDisplay) hud.UpdateActiveRate();
        if (focused) UpdateLibrary();
        if (!focused) hud.SaveSelection(true);
        if (!focused || song.Failed)
        {
            if (playback.Active && !hud.Paused) Pause();
            if (previewing) { song.Stop(); previewing = false; }
            previewPending = false;
        }
        if (!playback.Active) view.Covers.BeginFrame();
        LateUpdate();
        booth.State.handModel = focused && settings.display.handModel ? 1 : 0;
        return booth.State;
    }

    internal void Close()
    {
        StopBrowseAudio();
        shutdown.Cancel();
        hud.SaveSelection(true);
        song?.Dispose();
        settings.Save();
    }
}
