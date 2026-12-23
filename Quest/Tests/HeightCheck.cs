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
        game.Click(0,-410);
        game.CaptureMenu("height");
        game.Click(0,172);
        Require(Math.Abs(game.booth.State.board.y - (PlaySettings.DefaultHeight + .02f)) < .0001f,
            "Raise did not move the cabinet");
        game.Click(134,-302);
        Require(game.hud.Browsing,"Height did not return to song select");
        game.Close();

        PlayerPrefs.Open(root);
        game = new PulseDirector();
        game.WaitForLibrary();
        Require(Math.Abs(game.booth.State.board.y - (PlaySettings.DefaultHeight + .02f)) < .0001f,
            "Cabinet height was lost on restart");
        game.Draw(new FrameInput { right=new HandState { flags=18 } },true);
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
