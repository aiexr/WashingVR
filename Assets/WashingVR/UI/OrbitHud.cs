using UnityEngine;
using UnityEngine.UI;
using WashingVR.Core;

namespace WashingVR.UI
{
    public sealed class OrbitHud
    {
        readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        readonly RectTransform panel;
        readonly Text header, value, detail, action, hint;
        int previousScore = -1, previousCombo = -1, previousMiss = -1;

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

        public void Ready()
        {
            header.text = "WashingVR";
            value.text = title;
            detail.text = subtitle;
            action.text = "Right trigger to play   /   Left trigger to center";
            hint.text = "Left stick   Reach & height      Right stick   Size & speed";
        }

        public void Begin()
        {
            previousMiss = previousScore = previousCombo = -1;
            header.text = title;
            action.text = "Tap outward as each pulse reaches the ring";
            hint.text = "Left trigger to stop and center";
        }

        public void Update(TapSession session)
        {
            if (previousScore == session.Score && previousCombo == session.Combo &&
                previousMiss == session.MissCount) return;
            previousScore = session.Score;
            previousCombo = session.Combo;
            previousMiss = session.MissCount;
            value.text = session.Score.ToString("N0");
            detail.text = session.Combo + " chain";
        }

        public void Results(TapSession session)
        {
            header.text = title + "   /   RESULTS";
            detail.text = session.MissCount + " missed";
            action.text = session.PerfectCount + " perfect      " + session.GoodCount + " good";
            hint.text = "Right trigger to retry   /   Left trigger to center";
        }
    }
}
