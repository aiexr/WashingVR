using UnityEngine;
using UnityEngine.UI;
using WashingVR.Core;

namespace WashingVR.UI
{
    public sealed class OrbitHud
    {
        readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        readonly RectTransform panel;
        readonly Text header, value, detail, action, hint, lighting;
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
            header = Line("Title", 674, 42, mint);
            value = Line("Score", 34, 56, Color.white);
            detail = Line("Combo", -45, 31, mint);
            action = Line("Action", -677, 37, Color.white);
            hint = Line("Adjust", -734, 26, mint);
            lighting = Line("Lights", -858, 30, Color.white);
        }

        Text Line(string name, int y, int size, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(panel, false);
            text.rectTransform.anchoredPosition = new Vector2(0, y);
            text.rectTransform.sizeDelta = new Vector2(1400, 90);
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        public void Scale(float radius) => panel.localScale = Vector3.one * (radius / 500);

        public void Lights(bool moving) =>
            lighting.text = (moving ? "Moving" : "Steady") + " lights    A / X / L";

        public void Ready()
        {
            header.text = "WashingVR";
            value.text = title;
            detail.text = subtitle;
            action.text = "Right trigger to play   /   Left trigger to center";
            hint.text = "Left stick   Reach & height      Right stick   Size & speed";
        }

        public void AudioUnavailable()
        {
            Ready();
            detail.text = "Audio not ready";
            action.text = "Check the audio clip and press the right trigger to retry";
        }

        public void Begin()
        {
            previousBeat = previousMiss = previousScore = previousCombo = -1;
            header.text = title;
            value.text = "Ready";
            detail.text = "Pull hands back";
            action.text = "Tap outward as each pulse reaches the ring";
            hint.text = "Right trigger to retry   /   Left trigger to center";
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
            value.text = score.ToString("N0");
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
            header.text = title + "   /   RESULTS";
            value.text = session.Score.ToString("N0");
            detail.text = session.MissCount + " missed";
            action.text = session.PerfectCount + " perfect      " + session.GoodCount + " good";
            hint.text = "Right trigger to retry   /   Left trigger to center";
        }
    }
}
