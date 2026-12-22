using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using WashingVR.Core;
using WashingVR.Quest;

namespace WashingVR.Gameplay;

public sealed partial class PulseDirector
{
    static void Require(bool condition, string issue)
    {
        if (!condition) throw new Exception(issue);
    }

    void WaitForLibrary()
    {
        for (int i=0;i<500 && (scan!=null || loading!=null);++i)
        {
            Thread.Sleep(5);
            Draw(default,true);
        }
        Require(scan==null && loading==null,"Library worker did not finish");
    }

    void Click(int x,int y)
    {
        const float unit = CabinetSize.MenuRadius/500;
        var hand = new HandState { flags=17, position=booth.State.board + new Vector3(x*unit,y*unit,-.12f) };
        Draw(new FrameInput {right=hand},true);
        Draw(default,true);
    }

    void CaptureMenu(string name)
    {
        Thread.Sleep(280);
        Draw(default,true);
        Platform.Capture(name);
    }

    public static void CheckLibrary(string root)
    {
        const string title = "洗濯機のリズム";
        var library = new SongLibrary(root);
        Require(Directory.Exists(library.Songs) && Directory.Exists(library.Converts),"Missing inboxes");
        var level = Directory.CreateDirectory(Path.Join(library.Songs,"AstroDX","levels","テスト",title)).FullName;
        string chart = Path.Join(level,"maidata.txt");
        string text = $"&title={title}\n&first=0.25\n&lv_1=3+\n&inote_1=(120){{4}}1,2,3,E\n" +
            "&inote_2=\n&inote_3=(120){4}1b,2,3,E\n&inote_4=(120)1?,E";
        File.WriteAllText(chart,text,System.Text.Encoding.UTF8);
        byte[] wav = Platform.Asset("Pulse.wav");
        File.WriteAllBytes(Path.Join(level,"TRACK.WAV"),wav);
        string missing = Directory.CreateDirectory(Path.Join(library.Songs,"Missing")).FullName;
        File.WriteAllText(Path.Join(missing,"maidata.txt"),text);
        string archive = Path.Join(library.Converts,"テスト.osz");
        using (var zip = ZipFile.Open(archive,ZipArchiveMode.Create))
        {
            using (var file = zip.CreateEntry("set/song.wav").Open()) file.Write(wav);
            void Map(string name, string audio)
            {
                using var writer = new StreamWriter(zip.CreateEntry("set/"+name+".osu").Open());
                writer.Write($"osu file format v14\n[General]\nAudioFilename: {audio}\nMode:0\n" +
                    $"[Metadata]\nTitle:Sky\nTitleUnicode:青い空\nVersion:{name}\n[HitObjects]\n230,100,1000,1,0");
            }
            Map("Easy","Song.wav");
            Map("Hard","Song.wav");
            Map("Unsafe","../song.wav");
        }
        using (var zip = ZipFile.Open(Path.Join(library.Converts,"unsafe.osz"),ZipArchiveMode.Create))
            zip.CreateEntry("../outside.osu");
        File.WriteAllText(Path.Join(library.Converts,"broken.osz"),"invalid");
        var sourceBytes = File.ReadAllBytes(archive);
        library.Scan(false,default);
        Require(library.Tracks.Length==5 && library.Skipped==2 && !Directory.Exists(library.Converted),"Discovery");
        var track = (LibraryTrack)library.Tracks[3];
        Require(track.Title==title && track.Description.Contains("3+") && track.Load(default).Notes[0].Seconds==.25,
            "Lost title, level or offset");
        Require(((LibraryTrack)library.Tracks[4]).Load(default).Notes[0].Kind==NoteKind.Break,"Wrong difficulty");

        var game = new PulseDirector();
        game.WaitForLibrary();
        game.Click(132,-410);
        Require(game.hud.LibraryOpen,"Library button");
        game.Click(0,-143);
        game.WaitForLibrary();
        game.CaptureMenu("library");
        Require(Directory.GetFiles(library.Converted,"*.wav",SearchOption.AllDirectories).Length==1,"Audio sharing");
        Require(File.ReadAllBytes(archive).SequenceEqual(sourceBytes) && File.ReadAllText(chart)==text,"Source changed");
        Require(!File.Exists(Path.Join(root,"outside.osu")),"Archive escaped");
        var again = new SongLibrary(root).Scan(true,default);
        Require(again.Tracks.Length==7 && again.Added==0 && again.Existing==1 && again.Failed==2,"Duplicate set");
        var converted = again.Tracks.OfType<LibraryTrack>().First(t=>t.Slot==0);
        Require(converted.Title=="青い空" && converted.Load(default).Notes.Length==1,"Unicode osu! title");
        game.Click(0,67);
        game.WaitForLibrary();
        game.Click(0,-363);
        for (int n=0;n<3;n++) game.Click(501,145);
        game.CaptureMenu("japanese");
        Require(game.hud.Track.Title==title && Platform.GlyphCount>=title.Distinct().Count(),"Missing Japanese glyphs");
        game.Click(-132,-410);
        game.WaitForLibrary();
        Require(game.hud.ChoosingPractice && Platform.Playing,"Practice preview");
        game.CaptureMenu("jp-practice");
        game.Click(0,-283);
        Require(game.playback.Active && game.loaded.Title==title,"Play from practice");
        Platform.Seconds=-.5;
        game.Draw(default,true);
        Platform.Capture("jp-play");
        Platform.Seconds=21;
        game.Draw(default,true);
        game.CaptureMenu("jp-results");
        Require(!game.playback.Active,"Results");
        game.Close();
        Console.WriteLine("Library passed. Nested levels, shared audio, OSZ conversion, rescan, Japanese titles and practice.");
    }
}
