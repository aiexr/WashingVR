using System;
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        const int SeekHalfWidth = 320, SeekY = 112;
        double lastStart;
        int speedPercent;
        public bool Practicing { get; private set; }
        public bool ChoosingPractice => page == Page.Practice;
        public double PracticeStart { get; private set; }
        public float Speed => Practicing ? speedPercent / 100f : 1;
        public event Action OpenPractice, Preview;

        public void Practice(double lastNote)
        {
            if (!Practicing)
            {
                PracticeStart = 0;
                speedPercent = 100;
            }
            lastStart = lastNote;
            Practicing = true;
            Show(Page.Practice);
            Preview?.Invoke();
        }

        static string Timestamp(double seconds)
        {
            int ticks = (int)Math.Floor(seconds * 10 + .00001);
            return $"{ticks / 600}:{ticks / 10 % 60:00}.{ticks % 10}";
        }

        void PracticePage()
        {
            Button("Start", 0, -283, 230, Play, true, 100);
            Label("Practice", 0, 397, 68, Pearl);
            string title = Name(Track, 18);
            if (songs[carousel.Selected].Charts.Length > 1) title += "   /   " + SelectedLevel();
            Label(title, 0, 313, 40, Paper, 736);
            Label("Start at   " + Timestamp(PracticeStart), 0, 211, 48, Aqua);
            Button("-1s", -304, 211, 138, () => Nudge(-1, 0), height: 74);
            Button("+1s", 304, 211, 138, () => Nudge(1, 0), height: 74);
            Label("Speed", 0, -4, 38, Paper);
            Label(speedPercent + "%", 0, -94, 70, Pearl);
            Button("-5%", -239, -90, 154, () => Nudge(0, -5));
            Button("+5%", 239, -90, 154, () => Nudge(0, 5));
            Button("Back", -256, -283, 194, Back);
            Button("Listen", 256, -283, 194, () => Preview?.Invoke());
        }

        public void Nudge(double seconds, int percent) =>
            SetPractice(PracticeStart + seconds, speedPercent + percent);

        void SetPractice(double start, int speed)
        {
            start = Math.Clamp(start, 0, lastStart);
            speed = Math.Clamp(speed, 50, 150);
            if (start == PracticeStart && speed == speedPercent) return;
            int previous = focus;
            PracticeStart = start;
            speedPercent = speed;
            Show(Page.Practice);
            focus = previous;
            Preview?.Invoke();
        }

        public bool Seek(float x, float y, bool dragging)
        {
            if (!ChoosingPractice || (!dragging && (Math.Abs(y - SeekY) > 46 || Math.Abs(x) > SeekHalfWidth + 34)))
                return false;
            double fraction = Math.Clamp((x / SeekHalfWidth + 1) * .5, 0, 1);
            double target = fraction == 1 ? lastStart : Math.Round(fraction * lastStart, 1);
            SetPractice(target, speedPercent);
            return true;
        }
    }
}
