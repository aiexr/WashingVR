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
        readonly Text header, value, detail;
        Record[] songs;
        RecordCarousel carousel;
        public SongEntry Track => songs[carousel.Selected].Track;
        readonly ControlLayout bindings;
        TapMode mode;
        bool xr, movingLights;
        float beatAt;
        readonly float[] judgmentUntil = new float[12];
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
            SetLibrary(songs);
#if !WASHING_QUEST
            var canvas = new GameObject("Display", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            panel = (RectTransform)canvas.transform;
            panel.SetParent(parent, false);
            panel.localPosition = new Vector3(0, 0, -.006f);
            panel.sizeDelta = new Vector2(1600, 1600);
            // The marquee is printed on the frame, outside the glass.
            panel.localScale = Vector3.one * (CabinetSize.MenuRadius / 500);
#endif
            const float frame = CabinetSize.FrameScale / CabinetSize.MenuRadius;
            header = Line("Title", 682 * frame, 54, Pearl);
            value = Line("Score", 34, 74, Pearl);
            detail = Line("Combo", -45, 34, Aqua);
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
            value.text = detail.text = "";
            results = null;
            error = null;
            Show(Page.Lobby);
        }

        public void AudioUnavailable(string message)
        {
            header.text = "WashingVR";
            value.text = detail.text = "";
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
            detail.text = "";
        }

        public void Update(TapSession session, double seconds, int beatsLeft)
        {
            if (seconds < 0 && session.LastJudgment == Judgment.Pending) return;
            int score = session.Score;
            bool changed = previousScore != score || previousCombo != session.Combo || previousMiss != session.MissCount;
            float now = Time.unscaledTime;
            if (previousBeat != beatsLeft) beatAt = now;
            UpdateJudgments(now);
            if (beatsLeft > 0 || previousBeat > 0)
                value.rectTransform.localScale = Vector3.one * (beatsLeft > 0 ? 1 + Mathf.Max(0, .24f - (now - beatAt) * 1.6f) : 1);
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
            var layout = displayOptions;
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
        }

        // Capture every event before the next note can overwrite the session's last grade.
        internal void Judge(System.Numerics.Vector2 point, TapSession session)
        {
            if (!displayOptions.judgments || page != Page.Playing) return;
            float distance = point.Length();
            // Inset rim feedback so the player's hands leave it visible. Keep
            // interior touches close to contact but clear of the center counter.
            float radius = System.Math.Clamp(distance * 480 - 86, 190, 394);
            var at = distance < .01f ? new Vector2(0, 145) :
                new Vector2(point.X * radius / distance, point.Y * radius / distance);
            int slot = 0;
            float now = Time.unscaledTime;
            for (int i = 0; i < judgmentUntil.Length; ++i)
            {
                if (judgmentUntil[i] < judgmentUntil[slot]) slot = i;
                var previous = lines[2 * i].rectTransform.anchoredPosition;
                if (judgmentUntil[i] > now && System.Math.Abs(at.x - previous.x) < 150 &&
                    System.Math.Abs(at.y - previous.y) < 72)
                {
                    slot = i;
                    break;
                }
            }
            judgmentUntil[slot] = now + .32f;
            var grade = lines[2 * slot];
            var timing = lines[2 * slot + 1];
            grade.rectTransform.anchoredPosition = at;
            timing.rectTransform.anchoredPosition = new Vector2(at.x, at.y + 39);
            switch (session.LastGrade)
            {
                case TimingGrade.Critical: grade.text = "PERFECT"; grade.color = Gold; break;
                case TimingGrade.Perfect: grade.text = "PERFECT"; grade.color = Pearl; break;
                case TimingGrade.Great: grade.text = "GREAT"; grade.color = Paper; break;
                case TimingGrade.Good: grade.text = "GOOD"; grade.color = Aqua; break;
                default: grade.text = "MISS"; grade.color = Coral; break;
            }
            timing.text = session.LastTiming < 0 ? "FAST" : session.LastTiming > 0 ? "LATE" :
                session.LastGrade == TimingGrade.Critical ? "CRITICAL" : "";
            timing.color = session.LastTiming < 0 ? NoteBlue : session.LastTiming > 0 ? Coral : Gold;
        }

        void UpdateJudgments(float now)
        {
            for (int i = 0; i < judgmentUntil.Length; ++i)
            {
                if (judgmentUntil[i] == 0) continue;
                var grade = lines[2 * i];
                var timing = lines[2 * i + 1];
                float left = judgmentUntil[i] - now;
                if (left <= 0)
                {
                    grade.text = timing.text = "";
                    judgmentUntil[i] = 0;
                    continue;
                }
                grade.fontSize = 44 + (int)Mathf.Max(0, (left - .24f) * 80);
                timing.fontSize = 32;
                float alpha = System.Math.Min(1, left / .11f);
                Opacity(grade, alpha);
                Opacity(timing, alpha);
            }
        }

        public void Results(TapSession session, int previous)
        {
            results = session;
            previousBest = previous;
            header.text = "WashingVR";
            value.text = detail.text = "";
            Show(Page.Results);
        }
    }
}
