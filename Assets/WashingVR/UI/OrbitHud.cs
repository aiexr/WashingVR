using UnityEngine;
using UnityEngine.UI;
using WashingVR.Core;
using WashingVR.Gameplay;

namespace WashingVR.UI
{
    public sealed class OrbitHud
    {
        readonly Font display = Resources.Load<Font>("WashingVR/LilitaOne-Regular");
        readonly Font labels = Resources.Load<Font>("WashingVR/VarelaRound-Regular");
        readonly RectTransform panel;
        readonly Text header, value, detail, action, hint, lighting, modeLabel;
        TapMode mode;
        string modeName;
        bool xr, movingLights;
        string RetryHint => xr ? "Right grip to retry     Left grip to center" : "Space to retry     R to center";
        int previousBeat, previousScore, previousCombo, previousMiss;

        readonly string title, subtitle;

        public OrbitHud(Transform parent, Camera camera, bool local, bool failed)
        {
            title = local ? "LOCAL" : "PULSE";
            subtitle = failed ? "Import failed" : local ? "Custom chart" : "120 BPM";
            var canvas = new GameObject("Display", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            panel = (RectTransform)canvas.transform;
            panel.SetParent(parent, false);
            panel.localPosition = new Vector3(0, 0, -.006f);
            panel.sizeDelta = new Vector2(1600, 1600);
            Color mint = new Color32(110, 254, 225, 255);
            header = Line("Title", 682, 54, new Color32(255, 231, 166, 255));
            value = Line("Score", 34, 74, Color.white);
            detail = Line("Combo", -45, 34, mint);
            action = Line("Action", -677, 40, Color.white);
            hint = Line("Adjust", -734, 26, mint);
            modeLabel = Line("Mode", -844, 30, Color.white);
            lighting = Line("Lights", -890, 26, mint);
        }

        Text Line(string name, int y, int size, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(panel, false);
            text.rectTransform.anchoredPosition = new Vector2(0, y);
            text.rectTransform.sizeDelta = new Vector2(1400, 90);
            text.font = size >= 36 ? display : labels;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        public void Scale(float radius) => panel.localScale = Vector3.one * (radius / 500);

        public void Mode(TapMode selected)
        {
            mode = selected;
            modeName = mode == TapMode.Trigger ? "Trigger" : mode == TapMode.TriggerAndHit ? "Trigger + hit" : "Hit";
            modeLabel.text = (xr ? "B / Y" : "M") + "    Mode    " + modeName;
        }

        public void Lights(bool moving)
        {
            movingLights = moving;
            lighting.text = (xr ? "A / X" : "L") + "    Lights    " + (moving ? "Moving" : "Steady");
        }

        public void Ready(bool inVR)
        {
            xr = inVR;
            Lights(movingLights);
            Mode(mode);
            header.text = "WashingVR";
            value.text = title;
            detail.text = subtitle;
            action.text = xr ? "Right grip to play     Left grip to center" : "Space to play     R to center";
            hint.text = xr ? "Left stick   Reach & height      Right stick   Size & speed" :
                "Arrow keys adjust reach and height";
        }

        public void AudioUnavailable()
        {
            Ready(xr);
            detail.text = "Audio not ready";
            action.text = xr ? "Right grip to retry audio" : "Space to retry audio";
        }

        public void Begin()
        {
            previousBeat = previousMiss = previousScore = previousCombo = -1;
            modeLabel.text = xr ? modeName : "Keyboard";
            header.text = title;
            value.text = "Ready";
            detail.text = !xr ? "Keys 1 to 8" : mode == TapMode.Trigger ? "Aim at a dot" : "Pull hands back";
            action.text = !xr ? "1 to 8 clockwise from the upper right" :
                mode == TapMode.Trigger ? "Click as the arc reaches the dot" :
                mode == TapMode.TriggerAndHit ? "Squeeze the trigger and touch the dot" :
                "Touch the dot as the arc arrives";
            hint.text = RetryHint;
        }

        public void Update(TapSession session, double seconds, int beatsLeft)
        {
            if (seconds < 0 && session.LastJudgment == Judgment.Pending) return;
            int score = session.Score;
            if (previousBeat == beatsLeft && previousScore == score && previousCombo == session.Combo &&
                previousMiss == session.MissCount) return;
            previousBeat = beatsLeft;
            previousScore = score;
            previousCombo = session.Combo;
            previousMiss = session.MissCount;
            if (beatsLeft > 0)
            {
                value.text = beatsLeft.ToString();
                detail.text = "Count in";
                return;
            }
            value.text = score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            detail.text = session.Combo + " chain";
            switch (session.LastJudgment)
            {
                case Judgment.Perfect: action.text = "PERFECT"; break;
                case Judgment.Good: action.text = "GOOD"; break;
                case Judgment.Miss: action.text = "MISS"; break;
            }
        }

        public void Results(TapSession session)
        {
            Mode(mode);
            header.text = title + "   /   RESULTS";
            value.text = session.Score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            detail.text = session.MissCount + " missed";
            action.text = session.PerfectCount + " perfect      " + session.GoodCount + " good";
            hint.text = RetryHint;
        }
    }
}
