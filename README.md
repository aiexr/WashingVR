# WashingVR

WashingVR is a VR rhythm game set in a tiny laundromat arcade. Tap a white dot or its matching bezel button, hold notes and follow sliders across the glass. Start with **Pulse**, try the touch targets in **Drift**, or take on **Redline** at 150 BPM.

![Song select in the WashingVR arcade](Docs/lobby.png)

*Software previews from the game's meshes and HUD with simulated input. [Song select](Docs/song-select.gif) · [Gameplay](Docs/pulse.png) · [Hit effects](Docs/hit-effects.gif) · [Results](Docs/results.png) · [Timing breakdown](Docs/details.png)*

## Play from source

[Download the source ZIP](https://github.com/aiexr/WashingVR/archive/refs/heads/main.zip) and extract it, or clone this repository. There is no packaged game download yet.

### Meta Quest

The standalone Quest APK runs on .NET for Android and OpenXR. Follow the [macOS setup guide](Docs/Playing.md#meta-quest), then build from the repository root.

```sh
./Quest/build-apk.sh
```

The script writes `Builds/WashingVR.apk`. With one authorized Quest connected, run `python3 Tools/install_quest.py` and open **WashingVR** under **Unknown Sources**. Keep the same signing key for updates so your scores and songs stay on the headset.

### Desktop and PC VR

1. Install [Unity Hub](https://unity.com/download) and [Unity 6000.3.31f1](https://unity.com/releases/editor/whats-new/6000.3.31f1). For Windows PC VR, include Windows Build Support.
2. In Unity Hub, add the folder containing `Assets`, `Packages` and `ProjectSettings`. Open it and let Unity finish importing. The editor sets up rendering and OpenXR on first import.
3. Open [Pulse.unity](Assets/WashingVR/Gameplay/Pulse.unity) in the editor and press **Play**. Click the Game view for keyboard input.

Choose a record with the mouse or **Page Up / Page Down**. Press **Space** to play or retry. Keys **1–8** run clockwise from the upper right. Click and drag for screen notes, holds and sliders. **R** returns to song select and recenters the board. Use the arrow keys there to adjust reach and height.

## Song select

Open [All songs](Docs/folders.png) to browse by folder or jump to **Favorites**. Tap the heart to save a song with all its difficulties.

Choose a [difficulty below the title](Docs/quest-song-select.png). On Quest, move the right stick sideways to browse songs and click the left or right stick to switch difficulties. On a keyboard, use `[` and `]` to switch difficulties.

Choose **Height** in song select or while paused to raise or lower the cabinet in 2 cm steps. The game saves the new height automatically.

## Note speed and practice

Set the global note speed in [Controls → Note speed](Docs/note-speed.png). Notes take 1.25 seconds to reach the dots by default. A shorter time makes them move faster without changing the music.

During a song, press **Menu** on the left controller or **Esc** to [pause](Docs/pause.png). Move the left stick sideways or use the arrow keys to preview a speed. Choose **Save for song** or **Save as default**. Other songs keep their custom speeds.

Open [Display](Docs/display.png) from Controls or the pause menu to move or hide the score and combo, or turn off judgments. On Quest, choose a [refresh rate](Docs/quest-refresh.png) or leave it on **Auto** to use the headset default.

Choose [Practice](Docs/practice.png) in song select. Drag the timeline with a trigger or mouse to hear the song at that point. Set the speed from 50% to 150% and press **Start**. Pitch changes with speed. **Retry** repeats your settings. Practice scores stay out of your personal bests.

## Playing in VR

**Quest hand tracking is experimental.** Set the controllers down and tap a record with either index finger. Touch the glass to play, lift between taps and keep contact through holds and slides. Bare hands always use direct touch.

**With controllers**, line up either cursor with a record and squeeze the trigger. Choose **Play** or use the right grip. The left grip recenters the ring. In song select, use the left stick for reach and height and move the right stick up or down for note speed. **Tutorial** shows your current bindings. **Controls** lets you change them, choose a hit mode and switch between moving and steady lights. Steady lights also pause the washer drums and mascot.

| Mode | When the circle reaches the dot |
| --- | --- |
| Hit (default) | Tap the dot or its button. Pull back before another tap. |
| Trigger | Line up the cursor and squeeze the trigger. You can keep your hands close to you. |
| Trigger + hit | Touch the dot or its button with the trigger squeezed on that hand. |

Red notes are taps or holds. Blue notes are touches or sliders. Start yellow notes together. An orange diamond marks a break worth five taps.

For a slider, hit the head and wait one beat. Follow the moving circle with the same hand. The arrows show how fast it will travel. Keep the trigger down in either trigger mode.

![Two sliders with different travel times](Docs/sliders.gif)

## Import songs

On **Quest**, launch the game once, then open `Android/data/dev.washingvr.rhythm/files/` on the headset.

- **AstroDX** — Copy your AstroDX folder or just `levels` into `Songs`. Restart WashingVR or choose **Library → Rescan**.
- **osu!** — Copy `.osz` sets into `Converts` and choose **Library → Convert OSZ**. Your originals stay in place.

The [desktop importer](Docs/Playing.md#import-songs) accepts AstroDX folders, `.adx` and `.zip` packs, plus osu!standard and osu!mania maps in `.osu` and `.osz` files. On Windows, install .NET SDK 10 and FFmpeg, then drop a folder or file onto [Import-Songs.cmd](Tools/Import-Songs.cmd). Restart the game to see the new records. Conversion is experimental and supports a subset of chart patterns.

The Quest build still needs headset testing. Windows PC VR is experimental. [Roadmap](ROADMAP.md)

[Build and play](Docs/Playing.md) · [Contributing](CONTRIBUTING.md) · [MIT license](LICENSE) · [Asset credits](ASSET_PROVENANCE.md) · [Third-party licenses](THIRD_PARTY_NOTICES.md)
