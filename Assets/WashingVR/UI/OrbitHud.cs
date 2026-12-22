#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
using UnityEngine.UI;
#endif
using static WashingVR.Rendering.CabinetPalette;
using WashingVR.Core;
using static WashingVR.Core.ReadoutPosition;
using WashingVR.ChartImport;
using WashingVR.Gameplay;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
#if !WASHING_QUEST
        readonly Font display = Resources.Load<Font>("WashingVR/LilitaOne-Regular");
        readonly Font labels = Resources.Load<Font>("WashingVR/VarelaRound-Regular");
        readonly RectTransform panel;
#endif
        readonly Text header, value, detail, judgment;
        readonly SongEntry[] songs;
        readonly RecordCarousel carousel;
        public SongEntry Track => songs[carousel.Selected];
        readonly ControlLayout bindings;
        TapMode mode;
        bool xr, movingLights;
        float beatAt, judgedAt;
        int previousBeat, previousScore, previousCombo, previousMiss;

#if !WASHING_QUEST
        public OrbitHud(Transform parent, Camera camera, SongEntry[] songs, ControlLayout layout, PlayDisplay options)
        {
#else
        public OrbitHud(SongEntry[] songs, ControlLayout layout, PlayDisplay options)
        {
#endif
            displayOptions = options;
            bindings = layout;
            this.songs = songs;
            carousel = new RecordCarousel(songs.Length);
#if !WASHING_QUEST
            var canvas = new GameObject("Display", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            panel = (RectTransform)canvas.transform;
            panel.SetParent(parent, false);
            panel.localPosition = new Vector3(0, 0, -.006f);
            panel.sizeDelta = new Vector2(1600, 1600);
            // The marquee and judgment are printed on the frame, outside the glass.
            panel.localScale = Vector3.one * (CabinetSize.MenuRadius / 500);
#endif
            const float frame = CabinetSize.FrameScale / CabinetSize.MenuRadius;
            header = Line("Title", 682 * frame, 54, Pearl);
            value = Line("Score", 34, 74, Pearl);
            detail = Line("Combo", -45, 34, Aqua);
            judgment = Line("Judgment", -696 * frame, 62, Ink);
        }

#if !WASHING_QUEST
        Text Line(string name, float y, int size, Color color)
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
#endif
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
            value.rectTransform.localScale = Vector3.one;
            value.fontSize = 74;
            value.rectTransform.anchoredPosition = new Vector2(0, 0);
            value.text = "Ready";
            detail.text = judgment.text = "";
        }

        public void Update(TapSession session, double seconds, int beatsLeft)
        {
            if (seconds < 0 && session.LastJudgment == Judgment.Pending) return;
            int score = session.Score;
            bool changed = previousScore != score || previousCombo != session.Combo || previousMiss != session.MissCount;
            float now = Time.unscaledTime;
            if (previousBeat != beatsLeft) beatAt = now;
            if (changed && session.LastJudgment != Judgment.Pending) judgedAt = now;
            if (beatsLeft > 0 || previousBeat > 0)
                value.rectTransform.localScale = Vector3.one * (beatsLeft > 0 ? 1 + Mathf.Max(0, .24f - (now - beatAt) * 1.6f) : 1);
            if (changed || judgment.text.Length > 0)
            {
                float age = now - judgedAt;
                judgment.rectTransform.localScale = Vector3.one * (1 + Mathf.Max(0, .18f - age * 1.8f));
                Opacity(judgment, System.Math.Clamp((.42f - age) / .16f, 0, 1));
                if (age >= .42f) judgment.text = "";
            }
            if (!changed && previousBeat == beatsLeft) return;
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
            var layout = displayOptions.Layout(session.UsesCenter);
            string points = layout.score == Off ? "" : Number(score);
            string combo = layout.combo == Off ? "" : session.Combo + " combo";
            if (layout.score == Top)
                header.text = layout.combo == Top ? points + "    " + combo : points;
            else if (layout.combo == Top) header.text = combo;

            bool stacked = layout.score == Center && layout.combo == Center;
            value.rectTransform.anchoredPosition = new Vector2(0, stacked ? 26 : 0);
            value.fontSize = layout.score == Center ? 44 : 62;
            value.text = layout.score == Center ? points : layout.combo == Center ? session.Combo.ToString() : "";
            detail.text = stacked ? combo : "";
            if (!changed || !displayOptions.judgments) return;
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
