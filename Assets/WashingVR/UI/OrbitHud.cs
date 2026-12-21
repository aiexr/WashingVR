using UnityEngine;
using UnityEngine.UI;
using WashingVR.Core;
using WashingVR.ChartImport;
using WashingVR.Gameplay;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        readonly Font display = Resources.Load<Font>("WashingVR/LilitaOne-Regular");
        readonly Font labels = Resources.Load<Font>("WashingVR/VarelaRound-Regular");
        readonly RectTransform panel;
        readonly Text header, value, detail, judgment;
        readonly SongEntry[] songs;
        int selected;
        public SongEntry Track => songs[selected];
        readonly ControlLayout bindings;
        static readonly Color Mint = new Color32(110, 254, 225, 255);
        static readonly Color Gold = new Color32(255, 231, 166, 255);
        TapMode mode;
        bool xr, movingLights;
        int previousBeat, previousScore, previousCombo, previousMiss;

        public OrbitHud(Transform parent, Camera camera, SongEntry[] songs, ControlLayout layout)
        {
            bindings = layout;
            this.songs = songs;
            var canvas = new GameObject("Display", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            panel = (RectTransform)canvas.transform;
            panel.SetParent(parent, false);
            panel.localPosition = new Vector3(0, 0, -.006f);
            panel.sizeDelta = new Vector2(1600, 1600);
            header = Line("Title", 682, 54, Gold);
            value = Line("Score", 34, 74, Color.white);
            detail = Line("Combo", -45, 34, Mint);
            judgment = Line("Judgment", -696, 62, Color.white);
        }

        Text Line(string name, int y, int size, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(panel, false);
            text.rectTransform.anchoredPosition = new Vector2(0, y);
            text.rectTransform.sizeDelta = new Vector2(1400, 120);
            text.font = size >= 36 ? display : labels;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }

        public void Scale(float radius) => panel.localScale = Vector3.one * (radius / 500);

        public void Ready(bool inVR)
        {
            xr = inVR;
            header.text = "WashingVR";
            value.text = detail.text = judgment.text = "";
            results = null;
            error = null;
            Show(Page.Lobby);
        }

        public void AudioUnavailable(string message)
        {
            header.text = "WashingVR";
            value.text = detail.text = judgment.text = "";
            error = message;
            Show(Page.Lobby);
        }

        public void Begin()
        {
            Show(Page.Playing);
            previousBeat = previousMiss = previousScore = previousCombo = -1;
            header.text = Name(Track, 14);
            value.text = "Ready";
            detail.text = judgment.text = "";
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
                detail.text = "";
                return;
            }
            string points = score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            if (session.UsesCenter)
            {
                header.text = points + "     " + session.Combo + " chain";
                value.text = detail.text = "";
            }
            else
            {
                value.text = points;
                detail.text = session.Combo + " chain";
            }
            switch (session.LastJudgment)
            {
                case Judgment.Perfect: judgment.text = "PERFECT"; break;
                case Judgment.Good: judgment.text = "GOOD"; break;
                case Judgment.Miss: judgment.text = "MISS"; break;
            }
        }

        public void Results(TapSession session, int previous)
        {
            results = session;
            previousBest = previous;
            header.text = "WashingVR";
            value.text = detail.text = judgment.text = "";
            Show(Page.Results);
        }
    }
}
