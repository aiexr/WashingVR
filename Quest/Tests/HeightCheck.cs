using System;
using WashingVR.Quest;
using WashingVR.Storage;

namespace WashingVR.Gameplay;

public sealed partial class PulseDirector
{
    public static void CheckHeight(string root)
    {
        var game = new PulseDirector();
        game.WaitForLibrary();
        System.Threading.Thread.Sleep(20);
        game.Draw(new FrameInput { left=new HandState { flags=16,stick=new Vector2(.8f,0) } },true);
        game.Draw(default,true);
        var saved = new PlaySettings();
        PlayerPrefs.Open(root);
        saved.Load();
        Require(saved.reach>.59f && saved.reach==game.settings.reach,"Placement must save before closing or playing");
        Require(game.hud.Hit(-248,-295)<0 && game.hud.Hit(248,-295)>=0,"Unrated library should show Practice without Level");
        game.Click(0,-428);
        game.CaptureMenu("settings");
        game.Click(-156,166);
        Require(game.hud.TapDistanceCm == 0,"Default tap distance");
        game.Click(-216,-438);
        for (int i=0;i<17;i++) game.Click(216,-438);
        Require(game.hud.TapDistanceCm == PlaySettings.MaxTapDistanceCm,"Tap distance upper limit");
        game.Click(-216,-438);
        var originalMode = game.mode;
        for (int i=0;i<3 && game.mode!=TapMode.TriggerOrHit;i++) game.Click(-150,252);
        Require(game.mode == TapMode.TriggerOrHit, "Cannot select Trigger or tap");
        game.CaptureMenu("controls");
        for (int i=0;i<3 && game.mode!=originalMode;i++) game.Click(-150,252);
        PlayerPrefs.Open(root);
        saved.Load();
        Require(saved.tapDistanceCm == 14,
            "Controller tap distance was not applied and saved");
        game.Click(-244,-333);
        game.Click(-156,32);
        game.CaptureMenu("height");
        game.Click(0,172);
        Require(Math.Abs(game.booth.State.board.y - (PlaySettings.DefaultHeight + .02f)) < .0001f,
            "Raise did not move the cabinet");
        game.Click(134,-302);
        game.Click(0,-305);
        Require(game.hud.Browsing,"Height did not return to song select");
        game.Close();

        PlayerPrefs.Open(root);
        game = new PulseDirector();
        game.WaitForLibrary();
        Require(Math.Abs(game.booth.State.board.y - (PlaySettings.DefaultHeight + .02f)) < .0001f,
            "Cabinet height was lost on restart");
        Require(game.hud.TapDistanceCm == 14,
            "Controller tap distance was lost on restart");
        game.Draw(new FrameInput { right=new HandState { flags=18 } },true);
        Require(Math.Abs(game.playback.Input.TapDistance - .14f) < .0001f, "Tap distance missing at song start");
        game.Draw(new FrameInput { menu=1 },true);
        game.Click(-124,-318);
        Require(game.hud.Paused && game.hud.EditingOptions,"Height from pause");
        game.hud.PauseAxis(1);
        for (int i=0;i<32;i++) game.Click(0,-118);
        Require(game.booth.State.board.y == PlaySettings.MinHeight,"Lower limit");
        for (int i=0;i<40;i++) game.Click(0,172);
        Require(game.booth.State.board.y == PlaySettings.MaxHeight,"Upper limit");
        game.Click(-134,-302);
        Require(game.booth.State.board.y == PlaySettings.DefaultHeight,"Restore cabinet height");
        game.Draw(new FrameInput { menu=1 },true);
        Require(game.hud.Paused && !game.hud.EditingOptions && !Platform.Playing,"Height resumed play");
        game.Close();
        Console.WriteLine("Quest height passed. Placement, persistence, limits, reset and pause.");
    }
}
