using System;
using WashingVR.Quest;

namespace WashingVR.Gameplay;

public sealed partial class PulseDirector
{
    public static void CheckRefreshRate(string root)
    {
        Platform.Rates = [120,72,80,89.99f,60,80];
        var game = new PulseDirector();
        game.WaitForLibrary();
        game.Click(0,-428);
        game.Click(156,166);
        Require(game.booth.State.handModel==0,"Existing cursor view should be the default");
        game.Click(149,-340);
        Require(game.booth.State.handModel==1,"Enable hand models");
        Require(game.hud.EditingDisplay && Platform.Requested == -1,"Auto must leave the default rate alone");
        game.Click(158,-230);
        Require(Platform.Requested == 89.99f && game.settings.display.refreshHz == 90,"Use the enumerated refresh rate");
        Platform.ActiveRate = 90;
        game.CaptureMenu("refresh");
        Platform.ActiveRate = 72;
        Platform.Requested = -1;
        System.Threading.Thread.Sleep(530);
        game.Draw(default,true);
        Require(Platform.Requested == -1 && game.settings.display.refreshHz == 90,"Fought runtime throttling");
        Platform.RejectRate = true;
        game.Click(316,-230);
        Require(Platform.Requested == 120 && game.settings.display.refreshHz == 90,"Rejected rate overwrote preference");
        game.Close();

        Platform.RejectRate = false;
        Platform.Requested = -1;
        PlayerPrefs.Open(root);
        game = new PulseDirector();
        game.WaitForLibrary();
        Require(Platform.Requested == 89.99f,"Missing refresh rate on restart");
        Require(game.booth.State.handModel==1,"Missing hand preference on restart");
        game.Draw(new FrameInput { right=new HandState { flags=18 } },true);
        game.Draw(new FrameInput { menu=1 },true);
        game.Click(124,-318);
        Require(game.hud.EditingDisplay && game.hud.Paused,"Display from pause");
        game.Click(316,-230);
        Require(game.settings.display.refreshHz == 120 && !Platform.Playing,"Refresh change resumed play");
        game.Draw(default,false);
        Platform.Rates = [72,80,90];
        Platform.Requested = -1;
        game.Draw(default,true);
        Require(Platform.Requested == -1 && game.hud.Hit(316,-230)<0,"Unsupported saved rate requested");
        game.Click(-237,-230);
        Require(Platform.Requested == 0 && game.settings.display.refreshHz == 0,"Restore Auto");
        game.Draw(default,false);
        Platform.Rates = [];
        game.Draw(default,true);
        Require(game.hud.Hit(0,-230)<0,"Unavailable extension left a rate button");
        game.Click(149,-279);
        Require(game.booth.State.handModel==0 && game.hud.Paused,"Disable hands without resuming");
        game.Click(0,-400);
        Require(game.hud.Paused && !game.hud.EditingDisplay,"Return to pause");
        game.Close();
        Console.WriteLine("Quest refresh rate passed. Auto, saved rate, rejection, pause, focus loss and fallback.");
    }
}
