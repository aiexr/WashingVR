using System;
using WashingVR.Core;
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        readonly PlayDisplay displayOptions;
        Page displayFrom;
        public bool EditingDisplay => page == Page.Display;
        public event Action DisplayChanged;

        void OpenDisplay()
        {
            displayFrom = page;
            Show(Page.Display);
        }

        void DisplayPage()
        {
            Label("Display", 0, 345, 64, Pearl);
            Label("Score", 0, 239, 42, Pearl);
            Positions(155, displayOptions.score, position => displayOptions.score = position);
            Label("Combo", 0, 49, 42, Pearl);
            Positions(-35, displayOptions.combo, position => displayOptions.combo = position);
            Label("Judgments", -127, -172, 40, Pearl);
            Button(displayOptions.judgments ? "On" : "Off", 149, -172, 206, () =>
            {
                displayOptions.judgments = !displayOptions.judgments;
                SaveDisplay();
            });
            Button("Done", 0, -314, 234, Back);
        }

        void Positions(int y, ReadoutPosition current, Action<ReadoutPosition> assign)
        {
            void Option(int x, ReadoutPosition position) =>
                Button(position.ToString(), x, y, 200, () =>
                {
                    if (current == position) return;
                    assign(position);
                    SaveDisplay();
                }, current == position);
            Option(-228, ReadoutPosition.Center);
            Option(0, ReadoutPosition.Top);
            Option(228, ReadoutPosition.Off);
        }

        void SaveDisplay()
        {
            int previous = focus;
            DisplayChanged?.Invoke();
            Show(Page.Display);
            focus = previous;
        }
    }
}
