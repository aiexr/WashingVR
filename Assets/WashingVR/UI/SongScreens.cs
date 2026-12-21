using System;
using System.Globalization;
using UnityEngine;
using WashingVR.ChartImport;
using WashingVR.Core;
using WashingVR.Rendering;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        static readonly Color Pink = new Color32(255, 133, 180, 255);
        static readonly Color Blue = new Color32(125, 205, 255, 255);
        static readonly Color32 Violet = new Color32(92, 57, 174, 255);
        static readonly Color32 Navy = new Color32(24, 32, 69, 255);

        static string Number(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
        static string Percent(double n) => n.ToString("0.00", CultureInfo.InvariantCulture) + "%";
        static string Name(SongEntry song, int limit)
        {
            string name = song.Title.Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
            return name.Length <= limit ? name : name.Substring(0, limit - 5) + "…" + name.Substring(name.Length - 4);
        }

        int Index(int offset) => (selected + offset + songs.Length) % songs.Length;

        public void Browse(int step)
        {
            selected = Index(step);
            error = null;
            Show(Page.Lobby);
        }

        void SongSelect()
        {
            Label("Song Select", 0, 400, 68, Color.white);
            Label(Name(Track, 16), 0, -86, Track.Local ? 40 : 70, Color.white);
            string info = Track.Local ? "Local" : Track.Bpm + " BPM";
            Label(error ?? (info + "     /     " + (selected + 1) + " of " + songs.Length), 0, -159, 34, error == null ? Mint : Pink);
            Button("Play", 0, -295, 218, Play, true, 106);
            Button("Tutorial", -248, -295, 222, Tutorial);
            Button("Controls", 248, -295, 222, Controls);
            for (int i = -1; i <= 1; i++)
            {
                int side = i;
                int size = side == 0 ? 316 : 216;
                buttons.Add((side * 334, 145, size, size, false, true, side == 0 ? Play : () => Browse(side)));
                if (side == 0) continue;
                Label(Name(songs[Index(side)], 9), side * 334, -8, 30, Color.white);
                Button(side < 0 ? "<" : ">", side * 501, 145, 86, () => Browse(side), height: 80);
            }
        }

        void DrawSelection(OrbitView view, float scale)
        {
            for (int i = 0; i < buttons.Count; ++i)
            {
                var b = buttons[i];
                if (!b.sleeve) continue;
                int index = Index(Math.Sign(b.x));
                view.Sleeve(scale, b.x, b.y, b.width, index, songs[index].Bpm, i == focus, b.x == 0);
            }
        }

        void Scorecard()
        {
            Label("RESULTS", 0, 405, 68, Color.white);
            Label(Name(Track, 18), 0, 313, 46, Gold);
            Label(Track.Local ? "Local" : Track.Bpm + " BPM", -327, -52, 31, Color.white);
            Label(results.Rank, 0, 120, results.Rank.Length == 3 ? 112 : 130, Gold);
            Label(Percent(Math.Floor(results.Score / 100.0) / 100), 0, 14, 36, Color.white);
            void Stat(string title, int count, int y, Color color)
            {
                Label(title, 270, y, 36, color);
                Label(count.ToString(), 406, y, count >= 1000 ? 30 : 42, Color.white);
            }
            Stat("Perfect", results.PerfectCount, 186, Gold);
            Stat("Good", results.GoodCount, 122, Mint);
            Stat("Miss", results.MissCount, 58, Pink);
            Label(results.MissCount == 0 ? "Full combo" : "Max combo", 334, -12, 34, Blue);
            Label(results.MaxCombo + " / " + results.NoteCount, 334, -61, 36, Color.white);

            Label("SCORE", -235, -171, 40, Mint);
            Label(Number(results.Score), 70, -171, 86, Color.white);
            int delta = results.Score - previousBest;
            string best = "Best   " + Number(Math.Max(previousBest, results.Score));
            if (previousBest >= 0 && delta != 0)
                best = (delta > 0 ? "New best   " + Number(results.Score) + "    +" : best + "    ") + Number(delta);
            Label(best, 0, -246, 34, delta > 0 ? Gold : Blue);
            Button("Next", 0, -377, 202, () => Ready(xr), true, 98);
            Button("Retry", -228, -377, 198, Play);
            Button("Details", 228, -377, 198, () => Show(Page.Details));
        }

        void DrawScorecard(OrbitView view, float scale)
        {
            view.Band(scale, 405, 642, 90, Violet, new Color32(16, 104, 152, 255));
            view.Band(scale, 67, 958, 340, new Color32(134, 42, 104, 255), Navy);
            view.Sleeve(scale, -327, 105, 210, selected, Track.Bpm, false, true);
            view.Medal(scale, 90, results.Score / 1000000f);
            view.Band(scale, -171, 820, 106, Navy, Violet);
        }

        static readonly string[] Kinds = { "Tap", "Hold", "Slide", "Touch", "Touch hold", "Break" };

        void Breakdown()
        {
            Label("Details", 0, 430, 66, Color.white);
            Label("FAST    " + results.Fast, -166, 332, 42, Blue);
            Label("LATE    " + results.Late, 166, 332, 42, Pink);
            Label("Critical", -225, 239, 30, Gold);
            Label("Perfect", -98, 239, 30, Color.white);
            Label("Great", 29, 239, 30, Pink);
            Label("Good", 149, 239, 30, Mint);
            Label("Miss", 259, 239, 30, Blue);
            Label("Lost", 393, 239, 30, Color.white);
            for (int i = 0; i < Kinds.Length; i++)
            {
                var row = results.Row((NoteKind)i);
                int y = 166 - i * 66;
                Label(Kinds[i], -380, y, 31, Color.white);
                Label(row.Critical.ToString(), -225, y, 38, Gold);
                Label(row.Perfect.ToString(), -98, y, 38, Color.white);
                Label(row.Great.ToString(), 29, y, 38, Pink);
                Label(row.Good.ToString(), 149, y, 38, Mint);
                Label(row.Miss.ToString(), 259, y, 38, Blue);
                Label(Percent(row.LostPercent(results.NoteCount)), 393, y, 29, Color.white);
            }
            Label("Max combo    " + results.MaxCombo + " / " + results.NoteCount, 0, -264, 38, Mint);
            Button("Back", 0, -381, 262, Back, true, 98);
        }

        void DrawTable(OrbitView view, float scale)
        {
            view.Band(scale, 239, 966, 76, Violet, Navy);
            for (int i = 0; i < Kinds.Length; ++i)
                view.Band(scale, 166 - i * 66, 966, 64, i % 2 == 0 ? Navy : new Color32(42, 56, 103, 255), Navy);
        }
    }
}
