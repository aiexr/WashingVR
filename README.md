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

The script writes `Builds/WashingVR.apk`. With one authorized Quest connected, run `python3 Tools/install_quest.py` and open **WashingVR** under **Unknown Sources**.

### Update on Quest

**Leave WashingVR installed.** Connect the headset by USB and run this from the updated project folder to build and install the new version.

```sh
./Quest/build-apk.sh && python3 Tools/install_quest.py
```

Already have the new APK? Run `adb install -r WashingVR.apk` from the folder containing it. Both methods update in place and keep your songs, scores, favorites, bindings and settings.

Use the same package ID and signing key as your installed build. If Android reports a signature mismatch, get a build signed with the original key. Uninstalling or clearing app data can erase your library and progress.

### Desktop and PC VR

1. Install [Unity Hub](https://unity.com/download) and [Unity 6000.3.31f1](https://unity.com/releases/editor/whats-new/6000.3.31f1). For Windows PC VR, include Windows Build Support.
2. In Unity Hub, add the folder containing `Assets`, `Packages` and `ProjectSettings`. Open it and let Unity finish importing. The editor sets up rendering and OpenXR on first import.
3. Open [Pulse.unity](Assets/WashingVR/Gameplay/Pulse.unity) in the editor and press **Play**. Click the Game view for keyboard input.

Choose a record with the mouse or **Page Up / Page Down**. Press **Space** to play or retry. Keys **1–8** run clockwise from the upper right. Click and drag for screen notes, holds and sliders. **R** returns to song select and recenters the board. Use the arrow keys there to adjust reach and height.

## Song select

Pause on a record to hear a preview. WashingVR remembers your last song, difficulty and folder when you quit.

Open [All songs](Docs/folders.png) to browse by folder or jump to **Favorites**. Tap the heart to save a song with all its difficulties.

Choose a [difficulty below the title](Docs/quest-song-select.png). On Quest, move the right stick sideways to browse songs and click the left or right stick to switch difficulties. On a keyboard, use `[` and `]` to switch difficulties.

Choose **Settings → Height** or **Pause → Height** to raise or lower the cabinet in 2 cm steps. The game saves the new height automatically.

## Note speed and practice

Set the global note speed in [Settings → Controls → Note speed](Docs/note-speed.png). Notes take 0.75 seconds to reach the dots by default. A shorter time makes them move faster without changing the music.

During a song, press **Menu** on the left controller or **Esc** to [pause](Docs/pause.png). Move the left stick sideways or use the arrow keys to preview a speed. Choose **Save for song** or **Save as default**. Other songs keep their custom speeds.

Open [Display](Docs/display.png) from Settings or the pause menu to move or hide the score and combo, or turn off judgments. On Quest, choose a [refresh rate](Docs/quest-refresh.png) or leave it on **Auto** to use the headset default.

Choose a song, then open **Settings → [Practice](Docs/practice.png)**. Drag the timeline with a trigger or mouse to hear the song at that point. Set the speed from 50% to 150% and press **Start**. Pitch changes with speed. **Retry** repeats your settings. Practice scores stay out of your personal bests.

## Playing in VR

**Quest hand tracking is experimental.** Set the controllers down and tap a record with your hand. Fingers, knuckles, palms and the heel of your hand can hit the glass or bezel buttons. Lift between taps. For slides, swipe across the glass and let contact roll from one finger to another. Turn on **Settings → Display → Hand model** to see [gloves](Docs/quest-gloves.png) with either hands or controllers.

**With controllers**, line up either cursor with a record and squeeze the trigger. In song select, the right grip starts the song and the left grip recenters the ring. During play, use **Menu → Retry** to restart. Use the left stick in song select for reach and height and move the right stick up or down for note speed. In **Settings**, **Tutorial** shows your current bindings and **Controls** lets you change them, choose a hit mode and switch between moving and steady lights. Steady lights also pause the washer drums and mascot.

| Mode | When the circle reaches the dot |
| --- | --- |
| Hit (default) | Tap the dot or its button. Pull back before another tap. |
| Trigger | Line up the cursor and squeeze the trigger. You can keep your hands close to you. |
| Trigger + hit | Touch the dot or its button with the trigger squeezed on that hand. |

Tap red rings as they reach the dots. For a [long ring](Docs/holds.gif), keep pressing until its tail reaches the dot. Orange rings are breaks worth five taps. Hit yellow pairs together.

Touch the glass where the blue triangles meet. If a timer surrounds them, stay there until it empties.

For a slide, tap the star and wait one beat. Follow it along the arrows with the same hand. Keep the trigger down in either trigger mode.

![Two sliders with different travel times](Docs/sliders.gif)

## Import songs

On **Quest**, launch the game once, then open `Android/data/dev.washingvr.rhythm/files/` on the headset.

- **AstroDX** — Copy your AstroDX folder or just `levels` into `Songs`. Keep `bg.png` beside `maidata.txt` for cover art. Restart WashingVR or choose **Settings → Library → Rescan**.
- **osu!** — Copy `.osz` sets into `Converts` and choose **Settings → Library → Convert OSZ**. Your originals stay in place.

The [desktop importer](Docs/Playing.md#import-songs) accepts AstroDX folders, `.adx` and `.zip` packs, plus osu!standard and osu!mania maps in `.osu` and `.osz` files. On Windows, install .NET SDK 10 and FFmpeg, then drop a folder or file onto [Import-Songs.cmd](Tools/Import-Songs.cmd). Restart the game to see the new records. Conversion is experimental and supports a subset of chart patterns.

Windows PC VR is experimental. [Roadmap](ROADMAP.md)

[Build and play](Docs/Playing.md) · [Contributing](CONTRIBUTING.md) · [MIT license](LICENSE) · [Asset credits](ASSET_PROVENANCE.md) · [Third-party licenses](THIRD_PARTY_NOTICES.md)

## LLM disclosure

6.3 Astra was used to generate code for WashingVR.
