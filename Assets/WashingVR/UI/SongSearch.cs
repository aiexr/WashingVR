using System;
using System.Collections.Generic;
using WashingVR.ChartImport;
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        static readonly string[] Letters = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
        static readonly string[] Symbols = { "!@#$%^&*()", "-_=+[]{}|~", ":;\"'?,./\\", "<>`!@#&" };
        string query = "", draft = "";
        bool symbols;
        Record[] resultsList;
        int resultIndex, activeSearchButton;
        internal bool Searching => page == Page.Search;

        // Like USC VR, require every term on the same chart before grouping its
        // song. A difficulty in the query should open that specific chart.
        static Record[] Match(Record[] source, string text)
        {
            var terms = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (terms.Length == 0) return source;
            bool Matches(SongEntry chart)
            {
                foreach (string term in terms)
                    if (chart.Title.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0 &&
                        chart.SearchAliases.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0 &&
                        chart.DifficultyLabel.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0)
                        return false;
                return true;
            }

            var matches = new List<Record>();
            Predicate<SongEntry> predicate = Matches;
            foreach (var record in source)
            {
                if (Array.TrueForAll(record.Charts, predicate))
                {
                    matches.Add(record);
                    continue;
                }
                if (record.Charts.Length == 1) continue;
                var charts = Array.FindAll(record.Charts, predicate);
                if (charts.Length == 0) continue;
                matches.Add(new Record {
                    Cover = record.Cover, Charts = charts, Difficulty = Math.Max(0, Array.IndexOf(charts, record.Track))
                });
            }
            return matches.ToArray();
        }

        void OpenSearch()
        {
            symbols = false;
            draft = query;
            UpdateMatches();
            Show(Page.Search);
        }

        void UpdateMatches()
        {
            resultsList = Match(FolderSongs(filter), draft);
            resultIndex = Math.Max(0, Array.FindIndex(resultsList, r => r.Cover == songs[carousel.Selected].Cover));
        }

        void TypeKey(string key)
        {
            if (key == "Clear") draft = "";
            else if (key == "Delete")
            {
                if (draft.Length > 0) draft = draft.Substring(0, draft.Length - 1);
            }
            else if (draft.Length < 48) draft += key;
            UpdateMatches();
            Show(Page.Search);
        }

        void ApplySearch()
        {
            if (resultsList.Length == 0) return;
            query = draft.Trim();
            Filter(filter, resultsList[resultIndex].Track);
            RememberSelection();
            Show(Page.Lobby);
        }

        void SearchPage()
        {
            Label("Search", 0, 473, 62, Pearl);
            string visible = draft.Length > 23 ? "…" + draft.Substring(draft.Length - 22) : draft;
            Label(draft.Length == 0 ? "Title, artist or difficulty" : visible + "|", -98, 359, 44, Aqua, 570);
            Button("Clear", 304, 359, 174, () => TypeKey("Clear"));
            int count = resultsList.Length;
            if (count == 0) Label("No matching songs", 0, 225, 46, Gold);
            else
            {
                var chart = resultsList[resultIndex].Track;
                Label(Name(chart, 24), 0, 230, 48, Pearl, 710);
                if (count > 1)
                {
                    void Move(int step)
                    {
                        resultIndex = (resultIndex + count + step) % count;
                        Show(Page.Search);
                    }
                    Button("<", -427, 219, 102, () => Move(-1));
                    Button(">", 427, 219, 102, () => Move(1));
                }
            }
            string position = count == 0 ? "" : (resultIndex + 1) + " / " + count + "    ";
            string artist = count == 0 ? "" : resultsList[resultIndex].Track.Artist;
            Label(position + (artist.Length == 0 ? ShortPath(filter, 22) : artist), 0, 159, 32, Aqua, 720);
            var rows = symbols ? Symbols : Letters;
            for (int row = 0; row < rows.Length; row++)
            {
                var keys = rows[row];
                for (int i = 0; i < keys.Length; i++)
                {
                    string key = keys[i].ToString();
                    Button(key, (2 * i - keys.Length + 1) * 49, 53 - row * 100, 86, () => TypeKey(key), height: 84);
                }
            }
            Button(symbols ? "ABC" : "#+=", -292, -348, 163, () => { symbols = !symbols; Show(Page.Search); });
            Button("Space", 0, -348, 376, () => TypeKey(" "));
            Button("Delete", 292, -348, 163, () => TypeKey("Delete"));
            Button("Back", -133, -459, 228, Back);
            if (count > 0) Button("Done", 133, -459, 228, ApplySearch, true);
        }
    }
}
