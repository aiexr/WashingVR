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
            Require(game.hud.Hit(0,145,true)<0 && game.hud.Hit(0,145)>=0 && game.hud.Hit(0,-300,true)>=0,
                "A palm crossing the jacket must not launch the chart");
            var original = game.hud.Track;
            Palm(501,145,-.045f);
            Palm(501,145,-.016f);
            var next = game.hud.Track;
            Palm(501,145,-.016f);
            Require(next!=original && game.hud.Track==next,"Single arrow tap");
            game.browseAgain = 0;
            Palm(501,145,-.016f);
            Require(game.hud.Track!=next,"Holding an arrow should repeat");
            game.browseAgain = 0;
            Palm(501,145,-.045f);
            Require(game.repeatHand<0,"Release did not stop scrolling");
            game.hud.Browse(-2);
            game.Draw(default,true);
            plain = Platform.MenuVertices;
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
            game.hud.CheckJudgments();
            game.Close();
            Console.WriteLine("Quest menu contacts, previews, grip protection and center combo passed.");
        }
    }
}

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        internal void CheckJudgments()
        {
            Begin();
            var run = new TapSession(new[] {new TapNote(7,1), new TapNote(0,1), new TapNote(2,2),
                new TapNote(4,3), new TapNote(6,4), new TapNote(24,5,NoteKind.TouchHold,1)},.04,.10);
            run.Feedback += (note,progress,result,hand,pair) =>
            {
                if (result!=Judgment.Pending) Judge(note.Point(progress),run);
            };
            run.Hit(7,1);
            run.Hit(0,1.03);
            Update(run,1.03,0);
            if (lines[0].text!="PERFECT" || lines[1].text!="CRITICAL" || lines[2].text!="PERFECT" ||
                lines[3].text!="LATE" || lines[0].anchoredPosition.x>=0 || lines[2].anchoredPosition.x<=0)
                throw new Exception("Both judgments must appear beside their targets");
            run.Hit(2,1.94);
            run.Hit(4,3.09);
            run.Advance(4.2);
            if (lines[4].text!="GREAT" || lines[5].text!="FAST" || lines[6].text!="GOOD" ||
                lines[7].text!="LATE" || lines[8].text!="MISS" || lines[9].text!="")
                throw new Exception("Timing detail diverged from results");
            run.Hit(24,5,0);
            if (lines[10].text!="") throw new Exception("Hold head awarded a grade");
            UpdateJudgments(Time.unscaledTime+1);
            if (lines[0].text!="" || lines[8].text!="") throw new Exception("Stale judgment");
            displayOptions.judgments=false;
            Judge(new TapNote(1,0).Point(0),run);
            if (lines[0].text!="") throw new Exception("Disabled judgment appeared");
            displayOptions.judgments=true;
            Judge(new TapNote(1,0,NoteKind.Slide,1,5,.5).Point(1),run);
            if (lines[0].anchoredPosition.x>=0 || lines[0].anchoredPosition.y>=0)
                throw new Exception("Slide feedback missing at endpoint");
            Pause(.75f,false);
            PrepareResume();
            Update(run,5,0);
            if (lines[0].text!="") throw new Exception("Replayed judgment after pause");
        }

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
