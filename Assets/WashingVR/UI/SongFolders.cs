using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
#endif
using WashingVR.ChartImport;
using WashingVR.Core;
using WashingVR.Rendering;
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.UI
{
    public sealed partial class OrbitHud
    {
        sealed class Record
        {
            public SongEntry[] Charts;
            public int Cover, Difficulty;
            public SongEntry Track => Charts[Difficulty];
            public string FavoriteKey => "WashingVR.favorite." + Track.SongId;
            public bool Favorite;
            public int TabCount => Math.Min(5, Charts.Length);
            public int TabWidth => Math.Min(270, 720 / TabCount);

            string ShortLabel(SongEntry chart)
            {
                string name = chart.DifficultyLabel;
                int limit = TabWidth / 19;
                return name.Length > limit ? name.Substring(0, limit - 1) + "…" : name;
            }

            public string TabName(int index)
            {
                var chart = Charts[index];
                string label = ShortLabel(chart);
                return Array.Exists(Charts, other => other != chart && ShortLabel(other) == label)
                    ? "#" + (index + 1) : label;
            }

            public string Info()
            {
                if (!Track.Local) return Track.Bpm + " BPM";
                // Only repeat a level under the title if the tabs alone are ambiguous.
                if (Charts.Length > 1 && TabName(Difficulty) == Track.DifficultyLabel) return "";
                string text = Track.Description;
                return text.Length > 26 ? text.Substring(0, 25) + "…" : text;
            }
        }

        enum SongOrder { Library, LowFirst, HighFirst }
        SongOrder order;
        int[] levelGroups;
        int levelPage;
        const int LevelsPerPage = 20;

        // Read only explicit numeric ratings. Chart slot numbers and named
        // difficulties such as "Hard" do not imply a level.
        static decimal? Rating(SongEntry track)
        {
            string label = track.DifficultyLabel.Trim();
            if (label.StartsWith("Lv.", StringComparison.OrdinalIgnoreCase)) label = label.Substring(3).Trim();
            bool plus = label.EndsWith("+", StringComparison.Ordinal);
            if (plus) label = label.Substring(0, label.Length - 1);
            if (!decimal.TryParse(label, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)
                || n <= 0 || n >= 1000) return null;
            return plus ? decimal.Floor(n) + .7m : n;
        }

        const string All = "All songs", Favorites = "Favorites";
        const int Rows = 4;
        Record[] library;
        (string name, int count)[] folders;
        string filter = All;
        int folderPage, favoriteCount, selectedButton;
        float heartAt = -1;
        bool emptyFavorites;
        internal bool ChoosingFolder => page == Page.Folders;

        const string Selection = "WashingVR.selection.";
        bool restoring = true, selectionDirty;
        float saveAt;

        void RememberSelection()
        {
            restoring = false;
            PlayerPrefs.SetInt(Selection + "order", (int)order);
            PlayerPrefs.SetString(Selection + "folder", filter);
            PlayerPrefs.SetString(Selection + "query", query);
            PlayerPrefs.SetString(Selection + "song", Track.SongId);
            PlayerPrefs.SetString(Selection + "chart", Track.ChartKey);
            selectionDirty = true;
            saveAt = Time.unscaledTime + .4f;
        }

        internal void SaveSelection(bool flush)
        {
            if (!selectionDirty || (!flush && Time.unscaledTime < saveAt)) return;
            PlayerPrefs.Save();
            selectionDirty = false;
        }

        void SetLibrary(SongEntry[] entries)
        {
            var previous = songs == null ? null : Track;
            var choices = library?.ToDictionary(r => r.Track.SongId, r => r.Track.ChartKey);
            library = entries.GroupBy(t => t.SongId).Select((group, index) =>
            {
                var record = new Record { Charts = group.ToArray(), Cover = index };
                record.Favorite = PlayerPrefs.HasKey(record.FavoriteKey);
                if (choices != null && choices.TryGetValue(group.Key, out string key))
                    record.Difficulty = Math.Max(0, Array.FindIndex(record.Charts, t => t.ChartKey == key));
                return record;
            }).ToArray();

            // Count each record once in its folder and once in each ancestor.
            var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var record in library)
            {
                string folder = record.Track.Collection;
                while (true)
                {
                    counts.TryGetValue(folder, out int count);
                    counts[folder] = count + 1;
                    int split = folder.LastIndexOf('/');
                    if (split < 0) break;
                    folder = folder.Substring(0, split);
                }
            }
            folders = counts.Select(pair => (pair.Key, pair.Value)).ToArray();
            folderPage = Math.Min(folderPage, (folders.Length - 1) / Rows);
            favoriteCount = library.Count(record => record.Favorite);
            if (favoriteCount > 0) emptyFavorites = false;
            // Quest starts with the bundled songs. Wait for the full scan unless
            // the player already moved the carousel while it was running.
#if WASHING_QUEST
            if (previous != null && restoring)
#else
            if (restoring)
#endif
            {
                restoring = false;
                if (PlayerPrefs.HasKey(Selection + "song"))
                {
                    string id = PlayerPrefs.GetString(Selection + "song");
                    var record = Array.Find(library, r => r.Track.SongId == id);
                    if (record != null)
                    {
                        string chart = PlayerPrefs.GetString(Selection + "chart");
                        record.Difficulty = Math.Max(0, Array.FindIndex(record.Charts, t => t.ChartKey == chart));
                        previous = record.Track;
                        order = (SongOrder)Math.Clamp(PlayerPrefs.GetInt(Selection + "order", 0), 0, 2);
                        filter = PlayerPrefs.GetString(Selection + "folder") ?? All;
                        query = PlayerPrefs.GetString(Selection + "query") ?? "";
                        folderPage = Math.Max(0, Array.FindIndex(folders, f => f.name == filter)) / Rows;
                    }
                }
            }
            Filter(filter, previous);
        }

        Record[] FolderSongs(string folder)
        {
            string prefix = folder + "/";
            return folder == All ? library : Array.FindAll(library, r => folder == Favorites ? r.Favorite :
                r.Track.Collection == folder || r.Track.Collection.StartsWith(prefix, StringComparison.Ordinal));
        }

        void Filter(string folder, SongEntry previous, int? jump = null)
        {
            songs = FolderSongs(folder);
            if (songs.Length == 0)
            {
                folder = All;
                songs = library;
            }
            filter = folder;
            if (query.Length > 0)
            {
                var matches = Match(songs, query);
                if (matches.Length > 0) songs = matches;
                else query = ""; // A rescan or folder change removed the last match.
            }
            // A song can have charts at several levels. Only the sorted wheel
            // expands them. The folder, favorite and cover still refer to one record.
            var charts = songs.SelectMany(r => r.Charts.Select((chart, i) =>
                (record: r, index: i, rating: Rating(chart)))).ToArray();
            levelGroups = charts.Where(c => c.rating.HasValue).Select(c => (int)c.rating.Value)
                .Distinct().OrderBy(n => n).ToArray();
            if (levelGroups.Length == 0) order = SongOrder.Library;
            if (order != SongOrder.Library)
            {
                songs = charts.OrderBy(c => !c.rating.HasValue)
                    .ThenBy(c => order == SongOrder.LowFirst ? c.rating : -c.rating)
                    .ThenBy(c => c.record.Track.Title, StringComparer.OrdinalIgnoreCase)
                    .Select(c => new Record { Charts = c.record.Charts, Cover = c.record.Cover, Difficulty = c.index })
                    .ToArray();
            }
            int selected = jump.HasValue ? Array.FindIndex(songs, r => (int?)Rating(r.Track) == jump) :
                previous == null ? 0 : Array.FindIndex(songs, r => r.Track.SongId == previous.SongId &&
                    (order == SongOrder.Library || r.Track.ChartKey == previous.ChartKey));
            carousel = new RecordCarousel(songs.Length);
            JumpTo(Math.Max(0, selected));
            error = null;
        }

        void JumpTo(int index)
        {
            carousel.Browse(index - carousel.Selected, Time.unscaledTime);
            carousel.Settle();
            RememberDifficulty();
        }

        void RememberDifficulty()
        {
            var record = songs[carousel.Selected];
            var original = library[record.Cover];
            original.Difficulty = original.Charts == record.Charts ? record.Difficulty :
                Array.IndexOf(original.Charts, record.Track);
        }

        void ChooseOrder(SongOrder next, int? jump = null)
        {
            order = next;
            Filter(filter, next == SongOrder.Library ? Track : null, jump);
            RememberSelection();
            Show(Page.Lobby);
        }

        void LevelMenu()
        {
            Label("Sort by level", 0, 434, 58, Pearl);
            void SortButton(string label, int x, SongOrder choice)
            {
                if (choice == order) selectedButton = buttons.Count;
                Button(label, x, 306, 264, () => ChooseOrder(choice));
            }
            SortButton("Library", -282, SongOrder.Library);
            SortButton("Low first", 0, SongOrder.LowFirst);
            SortButton("High first", 282, SongOrder.HighFirst);
            Label("Jump to level", 0, 191, 38, Aqua);
            int first = levelPage * LevelsPerPage;
            int count = Math.Min(LevelsPerPage, levelGroups.Length - first);
            for (int i = 0; i < count; ++i)
            {
                int level = levelGroups[first + i];
                int columns = Math.Min(5, count - i / 5 * 5);
                int x = (2 * (i % 5) + 1 - columns) * 82;
                Button(level.ToString(), x, 92 - 104 * (i / 5), 148, () =>
                    ChooseOrder(order == SongOrder.HighFirst ? order : SongOrder.LowFirst, level));
            }
            int pages = (levelGroups.Length + LevelsPerPage - 1) / LevelsPerPage;
            if (pages > 1)
            {
                void Turn(int step)
                {
                    levelPage = (levelPage + pages + step) % pages;
                    Show(Page.Levels);
                }
                Button("<", -230, -365, 126, () => Turn(-1));
                Button(">", 230, -365, 126, () => Turn(1));
            }
            Button("Back", 0, -365, 250, Back);
        }

        void ChooseFolder(string folder)
        {
            if (folder == Favorites && favoriteCount == 0)
            {
                emptyFavorites = true;
                Show(Page.Folders);
                return;
            }
            Filter(folder, Track);
            RememberSelection();
            Show(Page.Lobby);
        }

        void ToggleFavorite()
        {
            carousel.Settle();
            var record = library[songs[carousel.Selected].Cover];
            record.Favorite = !record.Favorite;
            if (record.Favorite) PlayerPrefs.SetInt(record.FavoriteKey, 1);
            else PlayerPrefs.DeleteKey(record.FavoriteKey);
            PlayerPrefs.Save();
            favoriteCount += record.Favorite ? 1 : -1;
            if (filter == Favorites)
            {
                // Advance to the next favorite, or keep this song in All if it was the last one.
                int step = 1;
                while (step < songs.Length && songs[carousel.Index(step)].Cover == record.Cover) ++step;
                Filter(Favorites, songs[carousel.Index(step)].Track);
                RememberSelection();
                Show(Page.Lobby);
            }
            heartAt = Time.unscaledTime;
        }

        internal void ChangeDifficulty(int step)
        {
            var record = songs[carousel.Selected];
            if (record.Charts.Length < 2) return;
            carousel.Settle();
            int next = (record.Difficulty + step + record.Charts.Length) % record.Charts.Length;
            if (order == SongOrder.Library)
            {
                record.Difficulty = next;
                RememberDifficulty();
            }
            else JumpTo(Array.FindIndex(songs, r => r.Cover == record.Cover && r.Difficulty == next));
            RememberSelection();
            error = null;
            Show(Page.Lobby);
        }

        void DifficultyButtons(Record record)
        {
            int count = record.TabCount;
            int first = Math.Clamp(record.Difficulty - count / 2, 0, record.Charts.Length - count);
            int stride = record.TabWidth;
            for (int i = 0; i < count; ++i)
            {
                int chart = first + i;
                int x = (2 * i - count + 1) * stride / 2;
                if (chart == record.Difficulty) selectedButton = buttons.Count;
                Button("", x, -177, stride - 14, () => ChangeDifficulty(chart - record.Difficulty), height: 80);
                Label(record.TabName(chart), x, -177, 36, Ink, stride - 32);
            }
            if (record.Charts.Length > count)
            {
                Button("<", -416, -177, 84, () => ChangeDifficulty(-1), height: 80);
                Button(">", 416, -177, 84, () => ChangeDifficulty(1), height: 80);
            }
        }

        static string ShortPath(string path, int limit)
        {
            string name = path.Replace("/", " / ").Replace('\n', ' ').Replace('\r', ' ');
            return name.Length <= limit ? name : "…" + name.Substring(name.Length - limit + 1);
        }

        void RecordButtons()
        {
            activeSearchButton = query.Length > 0 ? buttons.Count : -1;
            Button("", -247, 408, 184, OpenSearch, height: 94);
            Label(query.Length == 0 ? "Search" : ShortPath(query, 8), -247, 408, 39, Ink, 160);
            Button("", 17, 408, 310, () => { emptyFavorites = false; Show(Page.Folders); }, height: 94);
            Label(ShortPath(filter.Substring(filter.LastIndexOf('/') + 1), 11), 21, 408, 38, Ink, 204);
            Button("", 245, 408, 110, ToggleFavorite, height: 94);
            var record = songs[carousel.Selected];
            if (record.Charts.Length > 1) DifficultyButtons(record);
        }

        void DrawRecordButtons(OrbitView view, float scale)
        {
            view.FolderIcon(scale, -102, 408, false);
            view.DropArrow(scale, 142, 408);
            float t = Math.Clamp((Time.unscaledTime - heartAt) / .25f, 0, 1);
            view.Heart(scale, 245, 408, library[songs[carousel.Selected].Cover].Favorite, 1 + .22f * Mathf.Sin(t * Mathf.PI));
        }

        int PageCount => (folders.Length + Rows - 1) / Rows;
        int VisibleRows => Math.Min(Rows, folders.Length - folderPage * Rows);
        static int RowY(int row) => 170 - row * 112;

        void FolderPage()
        {
            Label("Folders", 0, 437, 64, Pearl);
            if (filter == All) selectedButton = buttons.Count;
            Button("", -197, 307, 370, () => ChooseFolder(All));
            Label(All + "  " + library.Length, -197, 307, 38, Ink, 328);
            if (filter == Favorites) selectedButton = buttons.Count;
            Button("", 197, 307, 370, () => ChooseFolder(Favorites));
            Label(Favorites + "  " + favoriteCount, 229, 307, 38, Ink, 273);
            for (int row = 0; row < VisibleRows; ++row)
            {
                var folder = folders[folderPage * Rows + row];
                int y = RowY(row);
                if (filter == folder.name) selectedButton = buttons.Count;
                Button("", 0, y, 808, () => ChooseFolder(folder.name), height: 90);
                Label(ShortPath(folder.name, 24), -12, y, 39, Ink, 544);
                Label(folder.count.ToString(), 335, y, 33, Ink, 106);
            }
            if (emptyFavorites) Label("Tap the heart on a song to save it", 0, -247, 34, Gold);
            if (PageCount > 1)
            {
                void Turn(int step)
                {
                    folderPage = (folderPage + PageCount + step) % PageCount;
                    Show(Page.Folders);
                }
                Button("<", -227, -350, 116, () => Turn(-1));
                Button(">", 227, -350, 116, () => Turn(1));
                Label((folderPage + 1) + " / " + PageCount, 0, -450, 34, Aqua);
            }
            Button("Back", 0, -350, 242, Back);
        }

        void DrawFolders(OrbitView view, float scale)
        {
            view.Heart(scale, 55, 307, true, .72f);
            for (int row = 0; row < VisibleRows; ++row)
                view.FolderIcon(scale, -343, RowY(row), folders[folderPage * Rows + row].name == filter);
        }
    }
}
