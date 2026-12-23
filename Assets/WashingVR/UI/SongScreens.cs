using System;
using System.Globalization;
#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
#endif
using static WashingVR.Rendering.CabinetPalette;
using WashingVR.ChartImport;
using WashingVR.Core;
using WashingVR.Rendering;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        static string Number(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
        static string Percent(double n) => n.ToString("0.00", CultureInfo.InvariantCulture) + "%";
        static string Name(SongEntry song, int limit)
        {
            string name = song.Title.Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
            return name.Length <= limit ? name : name.Substring(0, limit - 5) + "…" + name.Substring(name.Length - 4);
        }

        int titleLine, infoLine, leftLine, rightLine, countLine;
        int firstSleeve, firstArrow, displayed;

        internal int ArrowStep(int hit)
        {
            if (!Browsing || songs.Length < 2) return 0;
            return hit == firstArrow ? -1 : hit == firstArrow + 1 ? 1 : 0;
        }

        public void Browse(int step)
        {
            if (songs.Length < 2) return;
            bool hadChoices = songs[carousel.Selected].Charts.Length > 1;
            carousel.Browse(step, Time.unscaledTime);
            RememberDifficulty();
            RememberSelection();
            if (error != null) displayed = -1;
            error = null;
            focus = -1;
            if (!Browsing || hadChoices || songs[carousel.Selected].Charts.Length > 1) Show(Page.Lobby);
        }

        static int TitleY(bool choices, string info) => !choices ? -86 : string.IsNullOrEmpty(info) ? -75 : -54;

        string SelectedLevel()
        {
            var record = songs[carousel.Selected];
            return record.Charts.Length > 1 ? record.TabName(record.Difficulty) : record.Info();
        }

        string SideCaption(int index)
        {
            var track = songs[index].Track;
            if (order == SongOrder.Library || !Rating(track).HasValue) return Name(track, 9);
            string level = track.DifficultyLabel;
            return level.StartsWith("Lv.", StringComparison.OrdinalIgnoreCase) ? level : "Lv. " + level;
        }

        void SongSelect()
        {
            countLine = line;
            Label((carousel.Selected + 1) + " / " + songs.Length, 0, 515, 34, Paper);
            displayed = carousel.Selected;
            titleLine = line;
            bool choices = songs[displayed].Charts.Length > 1;
            string info = error ?? songs[displayed].Info();
            Label(Name(Track, 16), 0, TitleY(choices, info), Track.Local ? 48 : 70, Pearl);
            infoLine = line;
            Label(info, 0, choices ? -106 : -168, choices ? 30 : 36, error == null ? Aqua : Coral, 640);
            Button("Play", 0, -300, 354, Play, true, 108);
            Button("Settings", 0, -428, 240, () => Show(Page.Settings), height: 78);
            if (levelGroups.Length > 0)
            {
                Button(order == SongOrder.Library ? "Level" : order == SongOrder.LowFirst ? "Low first" : "High first",
                    -317, -300, 232, () => { levelPage = 0; Show(Page.Levels); });
            }
            Button("Practice", 317, -300, 232, () => OpenPractice?.Invoke());
            RecordButtons();
            firstSleeve = buttons.Count;
            for (int i = -1; i <= 1; i++)
            {
                if (songs.Length == 1 && i != 0) continue;
                int side = i;
                var pose = RecordCarousel.Pose(side);
                buttons.Add(((int)pose.x, (int)pose.y, (int)pose.size, (int)pose.size, false, true,
                    side == 0 ? Play : () => Browse(side)));
            }
            if (songs.Length == 1) return;
            firstArrow = buttons.Count;
            for (int side = -1; side <= 1; side += 2)
            {
                int step = side;
                if (side < 0) leftLine = line;
                else rightLine = line;
                Label(SideCaption(carousel.Index(side)), side * 334, -8, 30, Pearl);
                Button(side < 0 ? "<" : ">", side * 501, 145, 86, () => Browse(step), height: 80);
            }
        }

        bool SleeveHit(int button, float x, float y)
        {
            int side = songs.Length == 1 ? 0 : button - firstSleeve - 1;
            float offset = carousel.Offset(Time.unscaledTime);
            // A second tap on the same side must never launch the incoming track.
            if (side == 0 && Math.Abs(offset) > .08f) return false;
            var pose = RecordCarousel.Pose(side + offset);
            return pose.size > 0 && Math.Abs(x - pose.x) <= pose.size / 2 && Math.Abs(y - pose.y) <= pose.size / 2;
        }

        void DrawSelection(OrbitView view, float scale, float reveal)
        {
            float offset = carousel.Offset(Time.unscaledTime);
            if (songs.Length == 1)
            {
                view.Sleeve(scale, 0, 145, 316, songs[0].Cover, Track.Bpm, Track.Folder, focus == firstSleeve, 1);
                return;
            }
            int left = (int)Math.Floor(-offset) - 1;
            for (int side = left; side < left + 4; ++side)
            {
                float slot = side + offset;
                var pose = RecordCarousel.Pose(slot);
                if (pose.size <= 0) continue;
                int index = carousel.Index(side);
                bool focused = Math.Abs(side) <= 1 && focus == firstSleeve + side + 1;
                view.Sleeve(scale, pose.x, pose.y, pose.size, songs[index].Cover, songs[index].Track.Bpm, songs[index].Track.Folder,
                    focused, pose.emphasis, slot * 48);
            }
            // Keep captions with the nearest record until it moves out of focus.
            int nearest = (int)Math.Round(-offset);
            int current = carousel.Index(nearest);
            if (current != displayed)
            {
                displayed = current;
                var track = songs[current].Track;
                lines[countLine].text = (current + 1) + " / " + songs.Length;
                lines[titleLine].text = Name(track, 16);
                lines[titleLine].fontSize = track.Local ? 48 : 70;
                lines[infoLine].text = songs[current].Info();
                lines[infoLine].color = Aqua;
                lines[leftLine].text = SideCaption(carousel.Index(nearest - 1));
                lines[rightLine].text = SideCaption(carousel.Index(nearest + 1));
            }
            float shift = offset + nearest;
            float fade = 1 - Math.Abs(shift) * 2;
            bool choices = songs[carousel.Selected].Charts.Length > 1;
            lines[titleLine].rectTransform.anchoredPosition = new Vector2(110 * shift, TitleY(choices, lines[infoLine].text));
            lines[infoLine].rectTransform.anchoredPosition = new Vector2(60 * shift, choices ? -106 : -168);
            Opacity(lines[titleLine], reveal * fade);
            Opacity(lines[infoLine], reveal * fade);
            Opacity(lines[leftLine], reveal * fade);
            Opacity(lines[rightLine], reveal * fade);
        }

        void Scorecard()
        {
            Label(Practicing ? "PRACTICE" : "RESULTS", 0, 405, 68, Ink);
            Label(Name(Track, 18), 0, 313, 46, Pearl);
            Label(SelectedLevel(), -327, -52, 31, Pearl, 244);
            Label(results.Rank, 0, 120, results.Rank.Length == 3 ? 112 : 130, Gold);
            Label(Percent(Math.Floor(results.Score / 100.0) / 100), 0, 14, 36, Pearl);
            void Stat(string title, int count, int y, Color color)
            {
                Label(title, 270, y, 36, color);
                Label(count.ToString(), 406, y, count >= 1000 ? 30 : 42, Pearl);
            }
            Stat("Perfect", results.PerfectCount, 186, Gold);
            Stat("Good", results.GoodCount, 122, Aqua);
            Stat("Miss", results.MissCount, 58, Coral);
            Label(results.MissCount == 0 ? "Full combo" : "Max combo", 334, -12, 34, Paper);
            Label(results.MaxCombo + " / " + results.NoteCount, 334, -61, 36, Pearl);

            Label("SCORE", -235, -171, 40, Ink);
            Label(Number(results.Score), 70, -171, 86, Ink);
            if (Practicing)
            {
                Label(Timestamp(PracticeStart) + "    /    " + speedPercent + "%", 0, -246, 34, Aqua);
                Button("Adjust", 0, -377, 202, OpenPractice, true, 98);
            }
            else
            {
                int delta = results.Score - previousBest;
                string best = "Best   " + Number(Math.Max(previousBest, results.Score));
                if (previousBest >= 0 && delta != 0)
                    best = (delta > 0 ? "New best   " + Number(results.Score) + "    +" : best + "    ") + Number(delta);
                Label(best, 0, -246, 34, delta > 0 ? Gold : Paper);
                Button("Next", 0, -377, 202, () => Ready(xr), true, 98);
            }
            Button("Retry", -228, -377, 198, Play);
            Button("Details", 228, -377, 198, () => Show(Page.Details));
        }

        void DrawScorecard(OrbitView view, float scale)
        {
            view.Band(scale, 405, 642, 90, Pearl);
            view.Band(scale, 67, 958, 340, Ink);
            view.Sleeve(scale, -327, 105, 210, songs[carousel.Selected].Cover, Track.Bpm, Track.Folder, false, 1);
            view.Medal(scale, 90, results.Score / 1000000f * Reveal(.52f));
            view.Band(scale, -171, 820, 106, Pearl);
        }

        static readonly string[] Kinds = { "Tap", "Hold", "Slide", "Touch", "Touch hold", "Break" };

        void Breakdown()
        {
            Label("Details", 0, 430, 66, Pearl);
            Label("FAST    " + results.Fast, -166, 332, 42, Aqua);
            Label("LATE    " + results.Late, 166, 332, 42, Coral);
            Label("Critical", -225, 239, 30, Gold);
            Label("Perfect", -98, 239, 30, Pearl);
            Label("Great", 29, 239, 30, Paper);
            Label("Good", 149, 239, 30, Aqua);
            Label("Miss", 259, 239, 30, Coral);
            Label("Lost", 393, 239, 30, Pearl);
            for (int i = 0; i < Kinds.Length; i++)
            {
                var row = results.Row((NoteKind)i);
                int y = 166 - i * 66;
                Label(Kinds[i], -380, y, 31, Pearl);
                Label(row.Critical.ToString(), -225, y, 38, Gold);
                Label(row.Perfect.ToString(), -98, y, 38, Pearl);
                Label(row.Great.ToString(), 29, y, 38, Paper);
                Label(row.Good.ToString(), 149, y, 38, Aqua);
                Label(row.Miss.ToString(), 259, y, 38, Coral);
                Label(Percent(row.LostPercent), 393, y, 29, Pearl);
            }
            Label("Max combo    " + results.MaxCombo + " / " + results.NoteCount, 0, -264, 38, Aqua);
            Button("Back", 0, -381, 262, Back, true, 98);
        }

        void DrawTable(OrbitView view, float scale)
        {
            view.Band(scale, 239, 966, 76, Ink);
            for (int i = 0; i < Kinds.Length; ++i)
                view.Band(scale, 166 - i * 66, 966, 64, i % 2 == 0 ? Charcoal : Rail);
        }
    }
}
