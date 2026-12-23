using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WashingVR.ChartImport;
using WashingVR.Quest;

namespace WashingVR.Gameplay;

public sealed partial class PulseDirector
{
    Task filePreview;
    CancellationTokenSource previewStop;

    void CancelFilePreview()
    {
        previewStop?.Cancel();
    }

    bool StartFilePreview(SongEntry track)
    {
        // Never queue the intermediate records crossed during a fast scroll.
        if (filePreview != null && !filePreview.IsCompleted) return false;
        previewStop?.Dispose();
        previewStop = new CancellationTokenSource();
        var stop = previewStop.Token;
        string path = track is LibraryTrack local ? local.AudioPath : Path.Combine(track.Folder,"audio.wav");
        filePreview = Task.Run(() =>
        {
            try
            {
                SongLibrary.CheckFile(path,64*1024*1024);
                Platform.PlayExcerpt(path,stop);
            }
            catch (Exception e)
            {
                // A failed sample shouldn't take down the menu or block normal loading.
                Console.Error.WriteLine(e.GetType().Name);
            }
        });
        return true;
    }
}
