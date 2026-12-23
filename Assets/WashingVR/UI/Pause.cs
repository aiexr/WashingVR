using System;
using System.Globalization;
#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
#endif
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        public bool Paused => page == Page.Paused || (EditingOptions && optionsFrom == Page.Paused);
        public event Action Resume, LeaveSong;
        public enum SpeedChoice { Song, Global, UseDefault }
        public event Action<SpeedChoice, float> SaveSpeed;
        float currentApproach, draftApproach, repeatAt;
        int stickDirection;
        bool songOverride;

        public void Pause(float seconds, bool hasOverride)
        {
            currentApproach = draftApproach = seconds;
            songOverride = hasOverride;
            stickDirection = 0;
            header.text = Name(Track, 14);
            value.text = detail.text = judgment.text = "";
            Show(Page.Paused);
        }

        public void PrepareResume()
        {
            Show(Page.Playing);
            header.text = "Ready";
            // Redraw the score on return without replaying the last judgment.
            previousBeat = -1;
        }

        public void ResumePlay()
        {
            header.text = Name(Track, 14);
            value.rectTransform.localScale = Vector3.one;
            value.text = "Ready";
        }

        void PausePage()
        {
            Label("Paused", 0, 78, 60, Pearl);
            Label("Note speed", 0, 18, 32, Aqua);
            Label(draftApproach.ToString("0.00", CultureInfo.InvariantCulture) + " s", 0, -54, 60, Gold);
            bool editing = Math.Abs(draftApproach - currentApproach) > .0001f;
            if (editing)
                Button("Save for song", 188, -191, 358, () => SaveSpeed?.Invoke(SpeedChoice.Song, draftApproach), true);
            else
                Button("Resume", 0, -191, 256, Resume, true);
            Button("Slower", -260, -54, 222, () => ChangeSpeed(draftApproach + .05f));
            Button("Faster", 260, -54, 222, () => ChangeSpeed(draftApproach - .05f));
            if (editing)
            {
                Button("Save as default", -188, -191, 344, () => SaveSpeed?.Invoke(SpeedChoice.Global, draftApproach));
                Button("Cancel", 0, -318, 238, () => ChangeSpeed(currentApproach));
            }
            else
            {
                Button("Retry", -254, -191, 200, Play);
                Button("Songs", 254, -191, 200, LeaveSong);
                int side = songOverride ? 266 : 124;
                Button("Height", -side, -318, 210, OpenHeight);
                Button("Display", side, -318, 210, OpenDisplay);
                if (songOverride)
                    Button("Use default", 0, -318, 286, () => SaveSpeed?.Invoke(SpeedChoice.UseDefault, approach));
            }
        }

        void ChangeSpeed(float seconds)
        {
            float next = Math.Clamp(seconds, .45f, 2.4f);
            if (next == draftApproach) return;
            RetimePreview(draftApproach, next);
            draftApproach = next;
            int previous = focus;
            Show(Page.Paused);
            if (previous == 1 || previous == 2) focus = previous;
        }

        public void PauseAxis(float x)
        {
            if (EditingOptions) return;
            if (Math.Abs(x) < .3f) stickDirection = 0;
            if (Math.Abs(x) < .6f) return;
            int direction = Math.Sign(x);
            bool first = stickDirection != direction;
            if (!first && Time.unscaledTime < repeatAt) return;
            stickDirection = direction;
            repeatAt = Time.unscaledTime + (first ? .36f : .13f);
            ChangeSpeed(draftApproach - direction * .05f);
        }
    }
}
