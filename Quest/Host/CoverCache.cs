using System;
using System.IO;
using System.Threading.Tasks;

namespace WashingVR.Quest;

// Four sleeves can be visible in a transition. Decode one at a time off the XR thread.
sealed class CoverCache
{
    public const int Size = 256, Capacity = 8;
    readonly (string folder, long used, bool valid)[] slots = new (string, long, bool)[Capacity];
    Task<int[]> pending;
    string requested;
    long clock;

    public void Clear()
    {
        Array.Clear(slots);
        requested = null; // Discard any result from the old library.
    }

    public int Lookup(string folder)
    {
        if (string.IsNullOrEmpty(folder)) return -1;
        for (int i=0; i<slots.Length; ++i)
        {
            if (slots[i].folder != folder) continue;
            slots[i].used = ++clock;
            return slots[i].valid ? i : -1;
        }
        if (pending == null)
        {
            requested = folder;
            pending = Task.Run(() => Read(folder));
        }
        return -1;
    }

    // Replace a texture only between frames, before any quads reference its layer.
    public void BeginFrame()
    {
        if (pending?.IsCompleted != true) return;
        var task = pending;
        pending = null;
        if (task.IsFaulted) Console.Error.WriteLine(task.Exception.GetBaseException().GetType().Name);
        if (requested == null) return;
        int oldest = 0;
        for (int i=1; i<slots.Length; ++i)
            if (slots[i].used < slots[oldest].used) oldest = i;
        int[] pixels = task.IsCompletedSuccessfully ? task.Result : null;
        bool valid = pixels?.Length == Size*Size;
        if (valid) Platform.Cover(oldest,pixels);
        slots[oldest] = (requested,++clock,valid);
    }

    static int[] Read(string folder)
    {
        try
        {
            if (File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint)) return null;
            foreach (string path in Directory.EnumerateFiles(folder))
            {
                if (!Path.GetFileName(path).Equals("bg.png",StringComparison.OrdinalIgnoreCase)) continue;
                SongLibrary.CheckFile(path,12*1024*1024);
                return Platform.DecodeCover(path);
            }
        }
        catch (Exception e) when (SongLibrary.BadFile(e)) { }
        return null;
    }
}
