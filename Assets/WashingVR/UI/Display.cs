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
            bool rates = false;
#if WASHING_QUEST
            rates = refreshRates.Length > 0;
#endif
            Label("Display", 0, rates ? 398 : 345, 64, Pearl);
            Label("Score", 0, rates ? 308 : 239, 42, Pearl);
            Positions(rates ? 230 : 155, displayOptions.score, position => displayOptions.score = position);
            Label("Combo", 0, rates ? 144 : 49, 42, Pearl);
            Positions(rates ? 66 : -35, displayOptions.combo, position => displayOptions.combo = position);
            int judgmentsY = rates ? -49 : -172;
            Label("Judgments", -127, judgmentsY, 40, Pearl);
            Button(displayOptions.judgments ? "On" : "Off", 149, judgmentsY, 206, () =>
            {
                displayOptions.judgments = !displayOptions.judgments;
                SaveDisplay();
            });
#if WASHING_QUEST
            if (rates) RefreshButtons();
#endif
            Button("Done", 0, rates ? -370 : -314, 234, Back);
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
