using System;
using System.Collections.Generic;
#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
using UnityEngine.UI;
#endif
using static WashingVR.Rendering.CabinetPalette;
using WashingVR.Core;
using WashingVR.Gameplay;
using WashingVR.Rendering;

namespace WashingVR.UI
{
    // All menu positions use the HUD's 500 units per menu radius. The same
    // rectangles drive the labels, drawn faces and pointer hit tests.
    public sealed partial class OrbitHud
    {
        enum Page { Lobby, Settings, Practice, Tutorial, Notes, Shortcuts, Controls, Capture, Reset, Approach, Display, Height, Playing, Paused, Results, Details, Library, Loading, Folders, Levels, Search }
        readonly List<Text> lines = new List<Text>();
        readonly List<(int x, int y, int width, int height, bool primary, bool sleeve, Action select)> buttons =
            new List<(int, int, int, int, bool, bool, Action)>();
        Page page;
        TapSession results;
        ControlDevice device;
        bool dots;
        string error;
        int previousBest;
        int line, focus, slot;
        float timeout, pageOpened, previewStart;
        bool revealing;
        string actionName;

        public event Action<float> ApproachChanged;
        public event Action<int> TapDistanceChanged;
        public int TapDistanceCm { get; set; }
        float approach = Storage.PlaySettings.DefaultApproach;
        public event Action Play, ChangeMode, ChangeLights;
        public event Action<ControlDevice> BindingsChanged;
        public bool Browsing => page == Page.Lobby;
        public bool ShowDots => page == Page.Playing || page == Page.Tutorial;
        public bool InMenu => page != Page.Playing && page != Page.Lobby && page != Page.Results;
        public bool Capturing => page == Page.Capture;
        public ControlDevice Target => device;
        string ModeName => mode == TapMode.Hit ? "Hit" : mode == TapMode.Trigger ? "Trigger" : "Trigger or tap";

        public void Settings(TapMode selected, bool moving)
        {
            mode = selected;
            movingLights = moving;
            if (page == Page.Controls || page == Page.Lobby) Show(page);
        }

        void Label(string caption, int x, int y, int size, Color color, int width = 1400)
        {
            if (line == lines.Count) lines.Add(Line("Menu", y, size, color));
            var text = lines[line++];
            text.rectTransform.anchoredPosition = new Vector2(x, y);
            text.font = size >= 36 ? display : labels;
            text.rectTransform.sizeDelta = new Vector2(width, Math.Max(120, size * 2));
#if !WASHING_QUEST
            text.resizeTextForBestFit = width < 1400;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = size;
#endif
            text.fontSize = size;
            text.color = color;
            text.text = caption;
        }

        void Button(string caption, int x, int y, int width, Action select, bool primary = false, int height = 86)
        {
            buttons.Add((x, y, width, height, primary, false, select));
            Label(caption, x, y, primary ? 52 : 40, Ink);
        }

        void Show(Page next)
        {
            if (next == Page.Lobby || next == Page.Controls || next == Page.Tutorial)
            {
                Practicing = false;
                PracticeStart = 0;
            }
            if (next != page || lines.Count == 0)
            {
                pageOpened = previewStart = Time.unscaledTime;
                revealing = true;
                carousel.Settle();
            }
            page = next;
            foreach (var text in lines) text.text = "";
            buttons.Clear();
            selectedButton = -1;
            line = 0;
            focus = -1;
            switch (page)
            {
                case Page.Playing:
                    // Reuse the menu text pool for independent judgments on simultaneous notes.
                    for (int i = 0; i < judgmentUntil.Length; ++i)
                    {
                        judgmentUntil[i] = 0;
                        Label("", 0, 0, 44, Pearl);
                        Label("", 0, 0, 36, Pearl);
                    }
                    break;
                case Page.Search:
                    SearchPage();
                    break;
                case Page.Levels:
                    LevelMenu();
                    break;
                case Page.Folders:
                    FolderPage();
                    break;
                case Page.Lobby:
                    SongSelect();
                    break;
                case Page.Settings:
                    Label("Settings", 0, 336, 64, Pearl);
                    Button("Controls", -156, 166, 284, Controls);
                    Button("Display", 156, 166, 284, OpenDisplay);
                    Button("Height", -156, 32, 284, OpenHeight);
                    Button("Tutorial", 156, 32, 284, Tutorial);
#if WASHING_QUEST
                    Button("Practice", -156, -102, 284, OpenPractice);
                    Button("Library", 156, -102, 284, () => Show(Page.Library));
#else
                    Button("Practice", 0, -102, 284, OpenPractice);
#endif
                    Button("Back", 0, -305, 252, Back, true);
                    break;
#if WASHING_QUEST
                case Page.Library:
                    LibraryPage();
                    break;
                case Page.Loading:
                    Label("Loading", 0, 60, 58, Pearl);
                    Label(Name(Track, 18), 0, -40, 40, Aqua);
                    break;
#endif
                case Page.Display:
                    DisplayPage();
                    break;
                case Page.Height:
                    HeightPage();
                    break;
                case Page.Paused:
                    PausePage();
                    break;
                case Page.Practice:
                    PracticePage();
                    break;
                case Page.Results:
                    Scorecard();
                    break;
                case Page.Details:
                    Breakdown();
                    break;
                case Page.Tutorial:
                    TutorialPage();
                    break;
                case Page.Notes:
                    Label("Notes", 0, 411, 64, Pearl);
                    Label("Tap / Hold", 0, 304, 44, Vermilion);
                    Label("Tap a ring. Hold a long ring until its tail arrives.", 0, 246, 32, Pearl);
                    Label("Touch / Slide", 0, 147, 44, NoteBlue);
                    Label("Touch when the triangles meet. For slides,", 0, 89, 32, Pearl);
                    Label("tap the star, wait a beat, then trace the arrows.", 0, 45, 32, Pearl);
                    Label("Pair", 0, -47, 44, Gold);
                    Label("Hit both yellow notes together.", 0, -102, 32, Pearl);
                    Label("Break", 0, -194, 44, BreakOrange);
                    Label("An orange ring is worth five taps.", 0, -249, 32, Pearl);
                    Button("Back", 0, -370, 220, Tutorial);
                    break;
                case Page.Shortcuts:
                    Shortcuts();
                    break;
                case Page.Controls:
                    EditPage();
                    break;
                case Page.Approach:
                    Label("Global note speed", 0, 62, 60, Pearl);
                    Label(approach.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s", 0, -34, 62, Gold);
                    Button("Slower", -260, -34, 222, () => SetApproach(approach + .05f));
                    Button("Faster", 260, -34, 222, () => SetApproach(approach - .05f));
                    Label("Time from first sight to the dot", 0, -144, 34, Paper);
                    Button("Default", -132, -280, 232, () => SetApproach(Storage.PlaySettings.DefaultApproach));
                    Button("Done", 132, -280, 232, Back, true);
                    break;
                case Page.Capture:
                    Label(actionName, 0, 155, 62, Pearl);
                    Label(device == ControlDevice.Keyboard ? "Press a letter, number or Space" :
                        "Press a button on the " + (device == ControlDevice.Left ? "left" : "right") + " hand",
                        0, 50, 34, Aqua);
                    Label("Assigned buttons swap actions", 0, -20, 32, Gold);
                    Button("Cancel", 0, -172, 268, Back);
                    break;
                case Page.Reset:
                    Label("Restore defaults?", 0, 106, 56, Pearl);
                    Label(device == ControlDevice.Keyboard ? "All keyboard shortcuts and dots" :
                        device + " controller only", 0, 20, 34, Aqua);
                    Button("Cancel", -150, -125, 270, Back);
                    Button("Reset", 150, -125, 270, () => { bindings.Reset(device); Save(); });
                    break;
            }
        }

        public void Tutorial() => Show(Page.Tutorial);

        public void Controls()
        {
            device = xr ? ControlDevice.Right : ControlDevice.Keyboard;
            dots = false;
            Show(Page.Controls);
        }

        public void Back() => Show(EditingOptions ? optionsFrom :
            page == Page.Capture || page == Page.Reset || page == Page.Approach ? Page.Controls :
            page == Page.Controls || page == Page.Tutorial || page == Page.Library ? Page.Settings :
            page == Page.Details ? Page.Results : page == Page.Notes ? Page.Tutorial : Page.Lobby);

        void TutorialPage()
        {
            Label(xr ? ModeName : "Tap the beat", 0, 225, 66, Pearl);
            Label("Tap when the circle lines up with the dot", 0, 120, 42, Gold);
            if (xr)
            {
                if (mode == TapMode.Hit)
                    Label("Tap the dot or its button, then pull back", 0, 28, 34, Aqua);
                else
                {
                    Label(Hands(ControlLayout.HandTap), 0, 32, 38, Aqua);
                    Label(mode == TapMode.Trigger ? "Aim from any distance and press" :
                        "Press remotely or tap the dot or button", 0, -32, 34, Pearl);
                }
                Label(mode == TapMode.Trigger ? "Keep holding to slide" : "Swipe across dots or buttons", 0, -105, 34, Pearl);
            }
            else
            {
                Label("Clockwise from the top right", 0, 20, 34, Pearl);
                var keys = new string[8];
                for (int i = 0; i < 8; ++i) keys[i] = Key(ControlLayout.FirstDot + i);
                Label(string.Join("  ", keys), 0, -68, 42, Aqua);
            }
            Button("Back", -235, -240, 180, Back);
            Button("Notes", -28, -240, 200, () => Show(Page.Notes));
            Button("Shortcuts", 213, -240, 246, () => Show(Page.Shortcuts));
        }

        string Key(int index) => bindings.Label(ControlDevice.Keyboard, index);
        string Hands(int index) => "L  " + bindings.Label(ControlDevice.Left, index) +
            "     R  " + bindings.Label(ControlDevice.Right, index);

        void Shortcuts()
        {
            Label("Shortcuts", 0, 310, 58, Pearl);
            void Row(int y, string name, string binding)
            {
                Label(name, -166, y, 36, Pearl);
                Label(binding, 150, y, 34, Aqua);
            }
            Row(202, xr ? "Play" : "Play / retry", xr ? "Right " + bindings.Label(ControlDevice.Right, ControlLayout.HandShortcut) : Key(ControlLayout.Play));
            Row(130, "Center", xr ? "Left " + bindings.Label(ControlDevice.Left, ControlLayout.HandShortcut) : Key(ControlLayout.Center));
            Row(58, "Mode", xr ? Hands(ControlLayout.HandMode) : Key(ControlLayout.Mode));
            Row(-14, "Lights", xr ? Hands(ControlLayout.HandLights) : Key(ControlLayout.Lights));
            Row(-86, "Reach / height", xr ? "Left stick" : "Arrow keys");
            if (xr) Row(-158, "Note speed", "Right stick");
            Row(xr ? -230 : -158, "Pause", xr ? "Left Menu" : "Esc");
            Button("Done", -127, -339, 216, Back);
            Button("Edit", 127, -339, 216, Controls);
        }

        void EditPage()
        {
            Label("Controls", -124, 357, 54, Pearl);
            Button("Display", 137, 357, 226, OpenDisplay, height: 76);
            Button(ModeName, -150, 252, 298, ChangeMode);
            Button(movingLights ? "Moving lights" : "Steady lights", 160, 252, 280, ChangeLights);
            string tab = xr ? device + " hand" : dots ? "Dots" : "Keyboard";
            Button("<   " + tab + "   >", 0, 142, 484, () =>
            {
                if (xr) device = device == ControlDevice.Left ? ControlDevice.Right : ControlDevice.Left;
                else dots = !dots;
                Show(Page.Controls);
            });
            string[] actions = xr ? new[] { device == ControlDevice.Left ? "Center" : "Play", "Mode", "Lights", "Tap" }
                : new[] { "Play / retry", "Center", "Mode", "Lights" };
            for (int i = 0; i < (dots ? 8 : 4); i++)
            {
                int id = dots ? ControlLayout.FirstDot + i : i;
                int y = 38 - (i % 4) * 87;
                string name = dots ? "Dot " + (i + 1) : actions[i];
                int x = dots ? (i < 4 ? -167 : 167) : 0;
                if (!dots) Label(name, -156, y, 38, Pearl);
                string caption = (dots ? name + "    " : "") + bindings.Label(device, id);
                Button(caption, dots ? x : 154, y, 298, () =>
                {
                    actionName = name;
                    slot = id;
                    timeout = 10;
                    Show(Page.Capture);
                }, height: 74);
            }
            Button("Done", -244, -333, 172, Back);
            Button("Note speed", 0, -333, 278, () => Show(Page.Approach));
            Button("Reset", 244, -333, 172, () => Show(Page.Reset));
            if (!xr) return;

            void AdjustDistance(int step)
            {
                int previous = focus;
                TapDistanceCm = Math.Clamp(TapDistanceCm + step, 0, Storage.PlaySettings.MaxTapDistanceCm);
                TapDistanceChanged?.Invoke(TapDistanceCm);
                Show(Page.Controls);
                focus = previous;
            }
            Button("-", -216, -438, 90, () => AdjustDistance(-1), height: 78);
            Label($"Tap distance   {TapDistanceCm} cm", 0, -438, 32, Pearl, 326);
            Button("+", 216, -438, 90, () => AdjustDistance(1), height: 78);
        }

        // Keep preview notes in place while their travel time changes.
        void RetimePreview(float from, float to)
        {
            float phase = Mathf.Repeat(Time.unscaledTime - previewStart, from + .26f);
            previewStart = Time.unscaledTime - (phase < from ? phase * to / from : to + (phase - from));
        }

        public void SetApproach(float seconds)
        {
            float previousSeconds = approach;
            approach = Math.Clamp(seconds, .45f, 2.4f);
            if (page != Page.Approach) return;
            RetimePreview(previousSeconds, approach);
            int previous = focus;
            ApproachChanged?.Invoke(approach);
            Show(Page.Approach);
            focus = previous;
        }

        public void Capture(string control, float elapsed)
        {
            if (!Capturing) return;
            if (control != null && bindings.Assign(device, slot, control)) Save();
            else if ((timeout -= elapsed) <= 0) Back();
        }

        void Save()
        {
            BindingsChanged?.Invoke(device);
            Show(Page.Controls);
        }

        public int Hit(float x, float y, bool hand = false)
        {
            float padding = hand ? 20 : 0;
            int nearest = -1;
            float best = padding * padding;
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                if (b.sleeve)
                {
                    // A palm can brush the center cover while reaching for its neighbors.
                    if (hand && b.x == 0) continue;
                    if (SleeveHit(i, x, y)) return i;
                    continue;
                }
                float dx = Math.Max(0, Math.Abs(x - b.x) - b.width / 2);
                float dy = Math.Max(0, Math.Abs(y - b.y) - b.height / 2);
                if (dx == 0 && dy == 0) return i;
                float distance = dx * dx + dy * dy;
                if (distance >= best) continue;
                nearest = i;
                best = distance;
            }
            return nearest;
        }

        public void Hover(int index) => focus = index;
        public void Tab() => focus = (focus + 1) % buttons.Count;
        public void Select(int index) => buttons[index].select?.Invoke();
        public void Confirm() => Select(Math.Max(0, focus));

        float Reveal(float duration)
        {
            float remaining = Math.Max(0, 1 - (Time.unscaledTime - pageOpened) / duration);
            return 1 - remaining * remaining * remaining;
        }

        static void Opacity(Text text, float alpha)
        {
            Color color = text.color;
            color.a = alpha;
            text.color = color;
        }

        public void DrawMenu(OrbitView view, float radius)
        {
            float scale = CabinetSize.MenuRadius / 500;
            float reveal = revealing ? Reveal(.20f) : 1;
            if (revealing)
            {
                for (int i = 0; i < line; i++) Opacity(lines[i], reveal);
                revealing = reveal < 1;
            }
            if (page == Page.Lobby) DrawSelection(view, scale, reveal);
            if (ChoosingPractice)
                view.Timeline(scale, SeekHalfWidth, SeekY, lastStart > 0 ? (float)(PracticeStart / lastStart) : 0);
            if (page == Page.Results) DrawScorecard(view, scale);
            if (page == Page.Details) DrawTable(view, scale);
            if (page == Page.Approach || page == Page.Paused)
            {
                float seconds = Paused ? draftApproach : approach;
                float phase = Mathf.Repeat(Time.unscaledTime - previewStart, seconds + .26f);
                for (int zone = 0; zone <= 7; zone += 7)
                {
                    view.Target(zone, radius);
                    if (phase < seconds + .08f)
                        view.Note(zone, radius, Mathf.Min(1, phase / seconds), true);
                }
            }
            if (page == Page.Tutorial)
                view.Note(0, radius, .50f + .50f * Mathf.Min(1, Mathf.Repeat(Time.unscaledTime * .65f, 1) * 1.4f));
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                if (b.sleeve) continue; // Record sleeves have their own focus border.
                view.MenuButton(scale, b.x, b.y, b.width, b.height, b.primary, i == focus,
                    i == selectedButton || (Browsing && i == activeSearchButton));
            }
            if (page == Page.Lobby) DrawRecordButtons(view, scale);
            if (page == Page.Folders) DrawFolders(view, scale);
            if (reveal < 1) view.Dim(CabinetSize.MenuRadius, 1 - reveal);
        }
    }
}
