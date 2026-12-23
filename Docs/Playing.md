# Playing WashingVR

[Controls](#song-select) · [Notes](#playing-notes) · [Practice](#practice) · [Song imports](#import-songs) · [Quest build](#meta-quest) · [PC VR](#windows-pc-vr)

## Song select

Stop on a [song](quest-song-select.png) to hear a preview. Choose a difficulty below the cover, then press **Play**. The heart saves the whole song to **Favorites**. Open [All songs](folders.png) to switch folders.

On Quest, tap [**Search**](quest-search.png) to find a title, artist or difficulty in the current folder. Tap a key directly, or point and pull the trigger. With hand tracking, point and pinch. You can type Japanese names in romaji. Press **Done** to browse matches. Tap your search, then **Clear** and **Done** to show everything again.

**Level** sorts rated charts from low to high or high to low. Tap a number to jump to that level.

| Action | Quest controllers | Keyboard |
| --- | --- | --- |
| Browse songs | Right stick left or right | Page Up / Page Down |
| Change difficulty | Click left or right stick | `[` / `]` |
| Start | Right grip | Space |
| Recenter | Left grip | R |
| Adjust reach and height | Left stick | Arrow keys |
| Pause during play | Left Menu button | Esc |

Grip shortcuts only work in song select. Remap actions under **Settings → Controls**. Assigning a button twice swaps the bindings. The trigger still selects menu items.

### Hand tracking (experimental)

Enable hand tracking on Quest and put the controllers down. Tap the glass or bezel with your fingers, knuckles or palm. Swipe across touch zones or buttons to hit them in sequence. Lift to repeat a tap in place. You can switch fingers during a hold or slide.

If one hand stops responding, check whether its controller is still tracked. Each controller takes priority on its side. Turn on [Hand model](quest-gloves.png) under **Settings → Display** to see your tracked hands. Controllers keep their cursors.

### Cabinet and display

- **Height** moves the cabinet in 2 cm steps. Open it from Settings or Pause.
- **[Display](display.png)** lets you move or hide the score and combo independently and turn judgments on or off.
- **[Refresh rate](quest-refresh.png)** lists the rates your Quest supports. **Auto** uses the headset default. **Active** shows the current display rate, which can differ from the game's frame rate.

## Playing notes

Try *Pulse* for the eight ring lanes or *Drift* for touches and slides.

| Note | How to hit it |
| --- | --- |
| Red ring | Tap the white dot or matching bezel button. For a [hold](holds.gif), keep pressing until the tail arrives. |
| Blue triangles | Touch where they meet. If a timer appears, hold until it empties. |
| Blue star | Tap, wait one beat, then [swipe along the arrows](sliders.gif). If you start on the bezel, move onto the glass during the wait. |
| Yellow pair | Start both notes together, even if they’re different types. |
| Orange break | Hit it like a tap. It’s worth five taps but adds one to your combo. A yellow rim means it’s paired. |

Under **Settings → Controls**, choose **Hit** to tap with a controller tip, **Trigger** to press from a distance, or **Trigger or tap** to use either. Keep contact or hold the trigger as you slide.

**Tap distance** sets how far in front of the glass and buttons a controller tap registers, from 0 to 15 cm. At 0 cm the tip must reach the surface.

On desktop, keys **1–8** run clockwise from the upper right. Use the mouse for touches and slides. Two simultaneous paths require two tracked hands or controllers.

On the [results screen](results.png), open [Details](details.png) for timing by note type. Critical and Perfect earn full points. Great and Good earn 60%. **Fast** and **Late** count hits outside the critical window. **Lost** shows the percentage points dropped in each row.

## Pause and note speed

**Settings → Controls → [Note speed](note-speed.png)** sets how long notes take to reach the dots. The default is 0.75 seconds. Shorter times make the notes move faster. The music stays at the same speed.

[Pause](pause.png) to preview a change with **Slower** or **Faster**. **Save for song** applies it to that chart. **Save as default** also updates songs without overrides. **Use default** removes the current override. **Cancel** discards the edit.

## Practice

Choose a song and open **Settings → [Practice](practice.png)**. Drag the timeline to hear the selected passage. **Listen** repeats the preview. Set playback speed from 50% to 150% and press **Start**. Pitch changes with speed.

On a keyboard, Left and Right move one second at a time. Up and Down change speed by five percentage points. **Retry** repeats the section. **Adjust** changes the start point or speed. Practice scores don’t count toward personal bests.

## Import songs

### Quest library

Launch WashingVR once, then open `Android/data/dev.washingvr.rhythm/files/` on the headset.

**AstroDX** — Copy your whole AstroDX folder, just `levels`, or individual levels into `Songs`. Extract `.adx` and `.zip` packs first. A playlist alone doesn’t contain the audio.

```text
Songs/
  levels/
    洗濯機のリズム/
      maidata.txt
      track.mp3
      bg.png
```

Choose **Settings → Library → Rescan** or restart the game. If a song is missing, check that the UTF-8 chart and `track.mp3`, `track.ogg` or `track.wav` are in the same folder. Use mono or stereo audio at 8–48 kHz, up to 64 MiB and ten minutes. Add `bg.png` for cover art. Unsupported difficulties are skipped.

**osu!** — Put `.osz` files in `Converts` and choose **Settings → Library → Convert OSZ**. The game writes playable sets to `Converted` and skips archives it has already converted.

### Desktop importer

Install [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) and [FFmpeg](https://ffmpeg.org/download.html). On Windows, drop a file or folder onto [Import-Songs.cmd](../Tools/Import-Songs.cmd). From the repository root on macOS or Windows, run either example with your own path.

```sh
dotnet run --project Tools/Import -- "/path/to/levels"
dotnet run --project Tools/Import -- "/path/to/set.osz" "./Import"
```

The optional second argument sets the output folder. Windows defaults to the [player’s Import folder](#local-music). Other systems use `./Import`. Each difficulty gets its own audio copy, limited to 24 MiB per chart and 1 GiB per run.

- **AstroDX** accepts folders, `.adx` and `.zip` packs. Supported slides include single straight segments, arcs and center folds.
- **osu!standard** and **osu!mania** accept `.osu` and `.osz` files. Keep the audio beside the map. Mania supports 1–8 columns. Standard converts spinners to center holds and tight curves to [angular slides](angular-slider.gif). Very short sliders become holds.

### Local music

Put converted folders in the following location and restart WashingVR.

- Windows — `%USERPROFILE%\AppData\LocalLow\WashingVR\WashingVR\Import`
- Quest — `Android/data/dev.washingvr.rhythm/files/Import`

For a manual import, put a UTF-8 `chart.txt` (one Simai difficulty, up to 128 KiB) beside `audio.wav` (16-bit PCM, mono or stereo, 8–48 kHz, up to 24 MiB). Time zero is the start of the audio. This chart waits one beat before the first tap.

```text
(120){4},1,3/7,5,E
```

Name sibling folders `Title [Easy]` and `Title [Hard]` to group them under one song. Moving a song can disconnect it from saved favorites and scores.

## Meta Quest

For a prebuilt APK, follow the [install and update instructions](../README.md#install-on-quest).

To build on macOS, extract the [source](https://github.com/aiexr/WashingVR/archive/refs/heads/main.zip) and install Xcode Command Line Tools, Python 3, [JDK 21](https://adoptium.net/temurin/releases/?version=21), [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) and the [Android command-line tools](https://developer.android.com/studio#command-tools). Set `ANDROID_HOME` if the SDK is outside `~/Library/Android/sdk`.

Run from the project folder.

```sh
dotnet workload install android
sdkmanager "platform-tools" "platforms;android-36" "build-tools;35.0.0" "build-tools;36.1.0" "ndk;28.2.13676358" "cmake;3.22.1"
./Quest/build-apk.sh
```

The script writes `Builds/WashingVR.apk`. With one authorized Quest connected and `adb` on your path, run `python3 Tools/install_quest.py` to install or update.

Local builds use a debug key by default. If an update fails, check the [signing key](Release.md#players) and version code. Uninstalling or clearing app data can erase songs and scores.

## Windows PC VR

PC VR is experimental. Install Windows Build Support for the [Unity project](../README.md#desktop-and-pc-vr).

1. Open **File → Build Profiles**, enable Pulse and select Windows x64 with the Mono backend.
2. Resolve blocking errors under **Project Settings → XR Plug-in Management → Project Validation**.
3. Build to `Builds/Windows/WashingVR.exe`. Copy the whole Windows folder to the PC.
4. Select the headset’s OpenXR runtime, connect the controllers and launch `WashingVR.exe`.
