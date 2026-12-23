using System;
using WashingVR.Quest;
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.UI;

public sealed partial class OrbitHud
{
    public event Action<bool> ScanLibrary;
    internal bool LibraryOpen => page == Page.Library;
    string status, conversion;
    bool scanning;

    internal void Loading() => Show(Page.Loading);

    internal void Scanning(bool convert)
    {
        scanning = true;
        status = convert ? "Converting OSZ files..." : "Scanning songs...";
        conversion = null;
        if (LibraryOpen) Show(Page.Library);
    }

    internal void Refresh(SongLibrary result, bool convert)
    {
        scanning = false;
        if (result == null) status = "Could not read library";
        else
        {
            SetLibrary(result.Tracks);
            if (Searching) UpdateMatches();
            int count = 0;
            foreach (var track in result.Tracks) if (track.Local) ++count;
            status = result.Unreadable > 0 ? $"{count} local charts   /   {result.Unreadable} unreadable" :
                result.Sources == 0 ? "No chart files found" : $"{count} local charts   /   {result.Skipped} skipped";
            if (convert)
                conversion = result.Added+result.Existing+result.Failed == 0 ? "No OSZ files found" :
                    $"{result.Added} added   {result.Existing} existing sets   {result.Failed} skipped";
        }
        if (LibraryOpen || Browsing || ChoosingFolder || Searching) Show(page);
    }

    void LibraryPage()
    {
        Label("Library",0,375,64,Pearl);
        Label(status,0,273,34,Aqua);
        Label("Copy AstroDX folders into Songs",0,151,34,Pearl);
        if (!scanning) Button("Rescan",0,67,294,()=>ScanLibrary(false));
        Label("Put .osz files in Converts",0,-59,34,Pearl);
        if (!scanning) Button("Convert OSZ",0,-143,344,()=>ScanLibrary(true));
        if (conversion != null) Label(conversion,0,-238,30,Gold);
        Button("Back",0,-363,226,Back);
    }
}
