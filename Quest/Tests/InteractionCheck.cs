using System;
using WashingVR.Core;
using WashingVR.Quest;

namespace WashingVR.Gameplay
{
    public sealed partial class PulseDirector
    {
        public static void CheckInteractions()
        {
            var game = new PulseDirector();
            game.WaitForLibrary();
            Require(game.settings.approachSeconds==.75f,"Default note travel");
            game.excerptAt = 0;
            game.Draw(default,true);
            Require(Platform.Playing,"Bundled preview");
            game.Draw(default,false);
            Require(!Platform.Playing,"Preview leaked on focus loss");

            game.Draw(default,true);
            int plain = Platform.MenuVertices;
            var pointer = new HandState {flags=16,position=game.booth.State.board+new Vector3(0,.2f,-.1f)};
            game.Draw(new FrameInput {right=pointer},true);
            Require(Platform.MenuVertices>plain,"Controller lost its menu cursor");
            void Palm(int x,int y,float depth)
            {
                const float unit = CabinetSize.MenuRadius/500;
                var hand = new HandState {flags=32};
                hand.joints[0] = new Joint {position=game.booth.State.board+new Vector3(x*unit,y*unit,depth),radius=.014f};
                // Another joint over empty glass should not block the palm.
                hand.joints[25] = new Joint {position=game.booth.State.board+new Vector3(.27f,0,depth+.008f),radius=.014f};
                game.Draw(new FrameInput {right=hand},true);
            }
            Palm(128,-428,-.045f);
            Require(game.hud.Browsing,"Hover selected a menu item");
            Require(Platform.MenuVertices==plain,"Bare hand drew a menu cursor");
            Palm(128,-428,-.016f);
            Require(!game.hud.Browsing,"Missed edge of Settings");
            Palm(0,-305,.01f);
            Require(!game.hud.Browsing,"Held finger selected Back");
            Palm(0,-305,-.045f);
            Palm(0,-305,0);
            Require(game.hud.Browsing,"Second tap after withdrawal");

            var grip = new HandState {flags=18};
            game.Draw(new FrameInput {right=grip},true);
            var run = game.playback.Input.Session;
            Require(run!=null,"Right grip in lobby");
            game.Draw(default,true);
            Platform.Seconds=1.23;
            game.Draw(new FrameInput {right=grip},true);
            game.Draw(new FrameInput {left=grip},true);
            Require(game.playback.Active && game.playback.Input.Session==run && Platform.Seconds==1.23,
                "Grip interrupted gameplay");
            game.hud.CheckCombo();
            game.Close();
            Console.WriteLine("Quest menu contacts, previews, grip protection and center combo passed.");
        }
    }
}

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        internal void CheckCombo()
        {
            var score = displayOptions.score;
            var combo = displayOptions.combo;
            displayOptions.score = ReadoutPosition.Top;
            displayOptions.combo = ReadoutPosition.Center;
            var run = new TapSession(new[] {new TapNote(0,1),new TapNote(24,2,NoteKind.Touch),
                new TapNote(2,3,NoteKind.Slide,1,5,.5)},.045,.11);
            run.Hit(0,1);
            Begin();
            Update(run,1,0);
            if (value.text!="1" || value.rectTransform.anchoredPosition.y!=0 || header.text.Contains("combo"))
                throw new Exception("Combo displaced on chart with touches and slides");
            displayOptions.score = score;
            displayOptions.combo = combo;
        }
    }
}
