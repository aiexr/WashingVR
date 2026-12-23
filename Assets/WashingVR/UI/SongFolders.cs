using System;
using System.Collections.Generic;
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
            PlayerPrefs.SetString(Selection + "folder", filter);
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
                        filter = PlayerPrefs.GetString(Selection + "folder") ?? All;
                        folderPage = Math.Max(0, Array.FindIndex(folders, f => f.name == filter)) / Rows;
                    }
                }
            }
            Filter(filter, previous);
        }

        void Filter(string folder, SongEntry previous)
        {
            string prefix = folder + "/";
            songs = folder == All ? library : Array.FindAll(library, r => folder == Favorites ? r.Favorite :
                r.Track.Collection == folder || r.Track.Collection.StartsWith(prefix, StringComparison.Ordinal));
            if (songs.Length == 0)
            {
                folder = All;
                songs = library;
            }
            filter = folder;
            int selected = previous == null ? 0 : Array.FindIndex(songs, r => r.Track.SongId == previous.SongId);
            carousel = new RecordCarousel(songs.Length);
            carousel.Browse(Math.Max(0, selected), Time.unscaledTime);
            carousel.Settle();
            error = null;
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
            var record = songs[carousel.Selected];
            record.Favorite = !record.Favorite;
            if (record.Favorite) PlayerPrefs.SetInt(record.FavoriteKey, 1);
            else PlayerPrefs.DeleteKey(record.FavoriteKey);
            PlayerPrefs.Save();
            favoriteCount += record.Favorite ? 1 : -1;
            if (filter == Favorites)
            {
                // Advance to the next favorite, or keep this song in All if it was the last one.
                Filter(Favorites, songs[carousel.Index(1)].Track);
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
            record.Difficulty = (record.Difficulty + step + record.Charts.Length) % record.Charts.Length;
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
            Button("", -69, 408, 478, () => { emptyFavorites = false; Show(Page.Folders); }, height: 94);
            Label(ShortPath(filter.Substring(filter.LastIndexOf('/') + 1), 14), -65, 408, 42, Ink, 284);
            Button("", 245, 408, 110, ToggleFavorite, height: 94);
            var record = songs[carousel.Selected];
            if (record.Charts.Length > 1) DifficultyButtons(record);
        }

        void DrawRecordButtons(OrbitView view, float scale)
        {
            view.FolderIcon(scale, -252, 408, false);
            view.DropArrow(scale, 122, 408);
            float t = Math.Clamp((Time.unscaledTime - heartAt) / .25f, 0, 1);
            view.Heart(scale, 245, 408, songs[carousel.Selected].Favorite, 1 + .22f * Mathf.Sin(t * Mathf.PI));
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
