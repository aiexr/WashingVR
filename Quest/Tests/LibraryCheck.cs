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
        string cover = Path.Join(level,"BG.PNG");
        File.WriteAllText(cover,"broken");
        string chart = Path.Join(level,"maidata.txt");
        string text = $"&title={title}\n&first=0.25\n&lv_1=3+\n&inote_1=(120){{4}}1,2,3,E\n" +
            "&inote_2=\n&lv_3=7\n&inote_3=(120){4}1b,2,3,E\n&inote_4=(120)1?,E";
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
        Require(library.Tracks.Length==5 && library.Sources==2 && library.Skipped==2 &&
            library.Unreadable==0 && !Directory.Exists(library.Converted),"Discovery");
        var track = (LibraryTrack)library.Tracks[3];
        Require(track.Title==title && track.Description.Contains("3+") && track.Load(default).Notes[0].Seconds==.25,
            "Lost title, level or offset");
        Require(((LibraryTrack)library.Tracks[4]).Load(default).Notes[0].Kind==NoteKind.Break,"Wrong difficulty");

        var game = new PulseDirector();
        game.WaitForLibrary();
        game.Click(0,-428);
        game.Click(156,-102);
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
        game.Click(0,-305);
        for (int n=0;n<3;n++) game.Click(501,145);
        Require(game.hud.Track.Collection=="AstroDX/テスト","Copied wrapper folder is visible");
        game.Click(245,408);
        game.CaptureMenu("japanese");
        game.excerptAt = 0;
        game.Draw(default,true);
        Require(SpinWait.SpinUntil(()=>Platform.Excerpt,1000),"Local preview did not start");
        int samples = Platform.Samples;
        Require(game.hud.Track.Title==title && Platform.GlyphCount>=title.Distinct().Count(),"Missing Japanese glyphs");
        for (int i=0; i<15; ++i) { Thread.Sleep(4); game.Draw(default,true); }
        Require(Platform.CoverDecodes>0 && Platform.CoverUploads==0 && Platform.CoverCorners==0,"Invalid cover fallback");
        int attempts = Platform.CoverDecodes;
        File.WriteAllText(cover,"valid");
        game.Click(135,-177);
        Require(game.hud.Track.ChartKey=="3","Difficulty tab");
        game.Draw(new FrameInput {left=new HandState {flags=16|64}},true);
        Require(game.hud.Track.ChartKey=="1","Left stick click");
        game.Draw(new FrameInput {right=new HandState {flags=16|64}},true);
        Require(game.hud.Track.ChartKey=="3","Right stick click");
        Require(Platform.CoverDecodes==attempts,"Retried bad art on difficulty change");
        game.Draw(default,true);
        game.Click(0,408);
        Require(SpinWait.SpinUntil(()=>!Platform.Excerpt,1000),"Preview leaked into folders");
        Require(Platform.Samples==samples,"Changing difficulty restarted the song");
        game.CaptureMenu("folders");
        game.Click(0,58);
        Require(game.hud.Track.Collection=="AstroDX/テスト" && game.hud.Hit(501,145)<0,"Filter by subfolder");
        game.Click(0,408);
        game.Click(197,307);
        game.CaptureMenu("favorites");
        Require(game.hud.Track.ChartKey=="3" && game.hud.Hit(501,145)<0,"Favorite groups difficulties");
        game.Click(0,-428);
        game.Click(156,-102);
        game.Click(0,67);
        game.WaitForLibrary();
        game.Click(0,-363);
        game.Click(0,-305);
        Require(game.hud.Track.ChartKey=="3" && game.hud.Hit(501,145)<0,"Lost filter or difficulty on rescan");
        for (int i=0; i<100 && Platform.CoverCorners==0; ++i) { Thread.Sleep(4); game.Draw(default,true); }
        Require(Platform.CoverUploads==1 && Platform.CoverCorners==4,"Missing replacement jacket after rescan");
        game.Click(0,-428);
        game.Click(-156,-102);
        game.WaitForLibrary();
        Require(game.hud.ChoosingPractice && Platform.Playing,"Practice preview");
        game.CaptureMenu("jp-practice");
        game.Click(0,-283);
        Require(game.playback.Active && game.loaded.Title==title,"Play from practice");
        Require(game.playback.Notes[0].Kind==NoteKind.Break,"Practice loaded wrong chart");
        Platform.Seconds=-.5;
        game.Draw(default,true);
        Platform.Capture("jp-play");
        Platform.Seconds=21;
        game.Draw(default,true);
        game.CaptureMenu("jp-results");
        Require(Platform.CoverCorners==4 && Platform.CoverUploads==1,"Results lost the song jacket");
        Require(!game.playback.Active,"Results");
        game.Close();
        PlayerPrefs.Open(root);
        game = new PulseDirector();
        game.WaitForLibrary();
        Require(game.hud.Track.Title==title && game.hud.Track.ChartKey=="3" && game.hud.Hit(501,145)<0,
            "Lost song, chart or favorites filter on relaunch");
        game.Click(0,408);
        game.Click(197,307);
        Require(game.hud.Track.Title==title && game.hud.Hit(501,145)<0,"Lost favorite on restart");
        game.Click(245,408);
        Require(game.hud.Track.Title==title && game.hud.Hit(501,145)>=0,"Removing final favorite");
        game.Click(0,408);
        game.Click(197,307);
        Require(game.hud.ChoosingFolder,"Empty favorites");
        game.Click(0,-54);
        Require(game.hud.Track.Title=="青い空" && game.hud.Hit(501,145)<0,"Grouped converted set");
        game.Click(135,-177);
        Require(game.hud.Track.Description=="Hard","Converted difficulty");
        game.Click(245,408);
        game.Click(0,408);
        game.Click(-197,307);
        game.Click(-501,145);
        game.Click(245,408);
        game.Click(0,408);
        game.Click(197,307);
        game.Click(245,408);
        Require(game.hud.Track.Description=="Hard" && game.hud.Hit(501,145)<0,"Retain next favorite and difficulty");
        game.Click(245,408);
        game.Close();
        Require(File.ReadAllText(Path.Join(root,"player.json")).Contains("1000000"),"Favorites overwrote Pulse score");

        // Sibling difficulties group within a pack, never across packs with the same title.
        foreach (string pack in new[]{"Else","Pack"})
            for (int i=1;i<=(pack=="Else" ? 1 : 6);++i)
            {
                string path = Directory.CreateDirectory(Path.Join(root,"Import",pack,$"Title [{i}]")).FullName;
                File.WriteAllText(Path.Join(path,"chart.txt"),"(120){4}1,2,3,E");
            }
        game = new PulseDirector();
        game.WaitForLibrary();
        game.Click(0,408);
        game.Click(227,-350);
        game.Click(0,58);
        Require(game.hud.Track.Collection=="Imports/Pack" && game.hud.Hit(501,145)<0,"Nested folder on page two");
        game.Click(-416,-177);
        Require(game.hud.Track.ChartKey=="6","Last difficulty past five visible tabs");
        game.Click(416,-177);
        Require(game.hud.Track.ChartKey=="1","Wrap difficulty");
        game.Click(0,408);
        game.Click(-227,-350);
        game.Click(0,-166);
        game.Click(501,145);
        Require(game.hud.Track.Collection=="Imports/Else","Parent folder or duplicate title");
        game.Click(0,408);
        game.Click(-197,307);
        game.Click(-317,-300);
        game.CaptureMenu("levels");
        game.Click(0,306);
        Require(game.hud.Track.Title=="Title" && game.hud.Track.ChartKey=="1","Low first skips unrated charts");
        game.Click(-317,-300);
        game.Click(0,92);
        Require(game.hud.Track.DifficultyLabel=="3","Whole levels precede plus ratings");
        game.Click(501,145);
        Require(game.hud.Track.Title==title && game.hud.Track.ChartKey=="1","Plus rating");
        game.Click(0,408);
        game.Click(0,170);
        game.Click(501,145);
        Require(game.hud.Track.Title==title && game.hud.Track.ChartKey=="3","Both rated difficulties in wheel");
        game.Click(-135,-177);
        Require(game.hud.Track.ChartKey=="1","Moving between levels with tabs");
        game.Click(-317,-300);
        game.Click(282,306);
        Require(game.hud.Track.ChartKey=="3","High first");
        game.CaptureMenu("ranked");
        game.Click(-317,-300);
        game.Click(-82,92);
        Require(game.hud.Track.ChartKey=="1","Jump to plus rating");
        game.Close();
        PlayerPrefs.Open(root);
        game = new PulseDirector();
        game.WaitForLibrary();
        Require(game.hud.Track.Title==title && game.hud.Track.ChartKey=="1","Remember sorted chart");
        game.Click(-501,145);
        Require(game.hud.Track.Title==title && game.hud.Track.ChartKey=="3","Remember descending order");
        game.Click(-317,-300);
        game.Click(-282,306);
        Require(game.hud.Track.Title==title && game.hud.Track.ChartKey=="3","Return to grouped library");
        game.Click(317,-300);
        game.WaitForLibrary();
        Require(game.hud.ChoosingPractice,"Direct practice");
        game.Close();
        // Exercise the actual cabinet hit rectangles and search for a non-default difficulty.
        var tokyo = Directory.CreateDirectory(Path.Join(library.Songs,"Tokyo")).FullName;
        File.WriteAllText(Path.Join(tokyo,"maidata.txt"),text.Replace(title,"東京ライン").Replace("&first","&artist=Daybreak\n&first"));
        File.WriteAllBytes(Path.Join(tokyo,"track.wav"),wav);
        var romaji = new Romaji();
        string aliases = romaji.Index("東京","ハッピー");
        Require(aliases.Contains("tokyo") && aliases.Contains("toukyou") && aliases.Contains("happi"),"Romaji aliases");
        game = new PulseDirector();
        game.WaitForLibrary();
        game.Click(0,408);
        game.Click(-197,307);
        game.CaptureMenu("search-entry");
        void Type(string input)
        {
            string[] rows = {"1234567890","QWERTYUIOP","ASDFGHJKL","ZXCVBNM"};
            foreach (char key in input)
            {
                if (key==' ') { game.Click(0,-348); continue; }
                int row = Array.FindIndex(rows,r => r.Contains(key));
                game.Click((2*rows[row].IndexOf(key)-rows[row].Length+1)*49,53-100*row);
            }
        }
        game.Click(-247,408);
        Require(game.hud.Searching,"Search toolbar");
        game.CaptureMenu("search-keyboard");
        game.Click(-292,-348);
        game.Click(-147,-47); // +
        game.Click(133,-459);
        Require(game.hud.Track.DifficultyLabel=="Lv. 3+","Search symbols");
        game.Click(-247,408);
        game.Click(304,359);
        // Aim from a different location than the tip. Holding a trigger or pinch
        // for two frames should enter one character, and hovering should enter none.
        void PointKey(int x, int flags, bool capture = false)
        {
            const float unit = CabinetSize.MenuRadius/500;
            var origin = new Vector3(.04f,-.08f,-.30f);
            var target = new Vector3(x*unit,-47*unit,0);
            var hand = new HandState { flags=flags, aimOrigin=game.booth.State.board+origin,
                position=game.booth.State.board+origin, aimDirection=(target-origin)*(1/.30f) };
            game.Draw(new FrameInput { right=hand },true);
            if (capture) Platform.Capture("search-pointer");
        }
        Thread.Sleep(250);
        PointKey(-49,16);
        PointKey(-49,17);
        PointKey(-49,17);
        game.Draw(default,true);
        PointKey(343,32,true);
        PointKey(343,32|128);
        PointKey(343,32|128);
        game.Draw(default,true);
        Type("KYO");
        game.CaptureMenu("search-romaji");
        Type("X");
        Require(game.hud.Hit(133,-459)<0,"No results must not open an unrelated song");
        game.CaptureMenu("search-none");
        game.Click(292,-348);
        game.Click(133,-459);
        Require(game.hud.Track.Title=="東京ライン" && game.hud.Hit(501,145)<0,"Japanese query");
        game.CaptureMenu("search-results");
        game.Click(-317,-300);
        game.Click(282,306);
        Require(game.hud.Track.Title=="東京ライン" && game.hud.Track.ChartKey=="3","Level sorting within search");
        game.Click(-317,-300);
        game.Click(-282,306);
        game.Click(-247,408);
        Type(" DAY 7");
        game.Click(133,-459);
        Require(game.hud.Track.ChartKey=="3" && game.hud.Hit(-135,-177)<0,"Filter difficulty before grouping");
        game.Close();
        PlayerPrefs.Open(root);
        game = new PulseDirector();
        game.WaitForLibrary();
        Require(game.hud.Track.ChartKey=="3" && game.hud.Hit(501,145)<0,"Persist filtered view");
        game.Click(-247,408);
        game.Click(304,359);
        Type("SKY HARD");
        game.Click(133,-459);
        Require(game.hud.Track.Title=="青い空" && game.hud.Track.Description=="Hard","Converted title alias and difficulty");
        game.Click(-247,408);
        game.Click(304,359);
        game.Click(-133,-459);
        Require(game.hud.Hit(501,145)<0,"Back cancels draft");
        game.Click(-247,408);
        game.Click(304,359);
        game.Click(133,-459);
        Require(game.hud.Track.Description=="Hard" && game.hud.Hit(501,145)>=0,"Clear keeps selection");
        game.Close();
        Console.WriteLine("Search passed. Romaji, artist, difficulty, aliases, empty results, cancel, clear and restart.");
        Console.WriteLine("Folders, favorites, restart and difficulty choices passed.");
        Console.WriteLine("Library passed. Nested levels, shared audio, OSZ conversion, rescan, Japanese titles and practice.");
    }
}
