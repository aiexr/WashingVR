using System;
using WashingVR.Core;
using WashingVR.Storage;
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        readonly PlayDisplay displayOptions;
        Page optionsFrom;
        float cabinetHeight;
        public bool EditingDisplay => page == Page.Display;
        public bool EditingOptions => EditingDisplay || page == Page.Height;
        public event Action DisplayChanged;
        public event Action<float> HeightChanged;

        public void SetHeight(float meters) => cabinetHeight = meters;

        void OpenHeight()
        {
            optionsFrom = page;
            Show(Page.Height);
        }

        void HeightPage()
        {
            void Change(float meters)
            {
                int previous = focus;
                HeightChanged?.Invoke(Math.Clamp(meters, PlaySettings.MinHeight, PlaySettings.MaxHeight));
                Show(Page.Height);
                focus = previous;
            }

            int cm = (int)Math.Round((cabinetHeight - PlaySettings.DefaultHeight) * 100);
            Label("Cabinet height", 0, 328, 60, Pearl);
            Button("Raise", 0, 172, 300, () => Change(cabinetHeight + .02f), height: 106);
            Label(cm.ToString("+0;-0;0") + " cm", 0, 26, 76, Gold);
            Button("Lower", 0, -118, 300, () => Change(cabinetHeight - .02f), height: 106);
            Button("Default", -134, -302, 248, () => Change(PlaySettings.DefaultHeight));
            Button("Done", 134, -302, 248, Back, true);
        }

        void OpenDisplay()
        {
            optionsFrom = page;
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
            int handsY = rates ? -340 : -279;
            Label("Hand model", -127, handsY, 40, Pearl);
            Button(displayOptions.handModel ? "On" : "Off", 149, handsY, 206, () =>
            {
                displayOptions.handModel = !displayOptions.handModel;
                SaveDisplay();
            });
            Button("Done", 0, rates ? -448 : -400, 234, Back);
#else
            Button("Done", 0, rates ? -370 : -314, 234, Back);
#endif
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
