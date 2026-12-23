# Playing WashingVR

## Meta Quest

The standalone build uses .NET 10 for Android, C++17, OpenXR, OpenGL ES 3 and AAudio. On macOS install Xcode Command Line Tools, Python 3, [JDK 21](https://adoptium.net/temurin/releases/?version=21), the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Android command-line tools](https://developer.android.com/studio#command-tools). Set `ANDROID_HOME` if your SDK lives outside `~/Library/Android/sdk`.

```sh
dotnet workload install android
sdkmanager "platform-tools" "platforms;android-36" "build-tools;35.0.0" "build-tools;36.1.0" "ndk;28.2.13676358" "cmake;3.22.1"
./Quest/build-apk.sh
```

The script downloads the pinned Khronos loader on first use. It builds and verifies a signed ARM64 APK at `Builds/WashingVR.apk`. The default local build uses the .NET Android debug certificate. See [release signing](Release.md#players) before distributing a build.

For a local test, [enable developer mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/), connect one Quest by USB and accept the headset's debugging prompt. Put `adb` from [Android platform tools](https://developer.android.com/tools/releases/platform-tools) and `aapt` from Android SDK Build Tools on your path. Run this from the repository root for both first installs and updates.

```sh
python3 Tools/install_quest.py
```

Open WashingVR from **Unknown Sources** in the headset's app library. The installer checks the package ID and updates in place with `adb install -r`. Keep the same signing key and package ID (`dev.washingvr.rhythm`) across builds. If Android rejects an update, rebuild with the original key and an equal or higher version code. Uninstalling or clearing app data can erase scores and imported songs.

### Hand tracking (experimental)

Enable hand tracking on Quest and put down the controllers. Tap the menu with either hand. Only controllers show circular cursors in menus. Pull back a few centimeters before tapping again. Drag along the practice timeline to seek. To play a slider, tap the star, wait one beat and trace the arrows.

Use any finger, your knuckles, palm or wrist to tap the glass lane leading to a white dot or hit its bezel button. Several fingers on the same button count as one press. You can switch fingers mid-hold or slide. The middle stays clear for touch notes and slides. **Settings → Display → Hand model** adds translucent gloves. With controllers, the gloves follow the grips and the index fingers curl with the triggers. The gloves stop at the cabinet surface. Keep swiping even if your real hand moves past it.

Each tracked controller takes priority on its side. Your selected trigger mode applies only to controllers. Controller hits give a short pulse, with a stronger pulse for breaks. Holds and slides give separate pulses on contact and completion. Bare hands get visual feedback only. Hand tracking and controller vibration still need headset testing.

## Windows PC VR

Start with the [desktop setup](../README.md#desktop-and-pc-vr). Open **File → Build Profiles** and enable Pulse. Resolve blocking issues under **Project Settings → XR Plug-in Management → Project Validation**. Use Windows x64 and the Mono backend. Build to `Builds/Windows/WashingVR.exe`. Copy the entire output folder to the Windows PC. Select the headset's active OpenXR runtime, connect the controllers, then launch `WashingVR.exe` beside `UnityPlayer.dll` and `WashingVR_Data`. Controller profiles are configured for Touch, Index and Vive. Hardware compatibility still needs testing.

## Song select

Choose **Settings → Height** or **Pause → Height**. Tap **Raise** or **Lower** to move the cabinet by 2 cm. The number shows how far the cabinet sits above or below its default position. Changes save immediately. **Default** resets the height without changing your reach. **Done** returns to the previous menu.

Use a controller trigger or mouse click to choose a record or press a button. On a keyboard, **Tab** changes focus, **Enter** selects, and **Esc** goes back. **F1** opens the tutorial and **F2** opens Controls. Select an action and press its new key or controller button. Choosing a button that's already in use swaps the two actions. Changes persist per device. The physical trigger still selects menu buttons.

Open **Settings → Controls → Note speed** to preview and set the global speed. **Faster** shortens the approach by 0.05 seconds and **Slower** adds 0.05 seconds. The range is 0.45–2.40 seconds. **Default** restores 0.75 seconds. Updating keeps your saved speed. In song select, the right stick also adjusts approach time. Push up for faster notes or down for slower ones. Playback speed and scoring windows stay the same.

Open [Display](display.png) from **Settings** or **Pause** to place score and combo independently at the center or top, or turn either off. Center stays selected even on charts with touches and slides. Turn off **Judgments** to hide timing text. These settings leave scoring and results unchanged.

On Quest, [Refresh rate](quest-refresh.png) lists the options your headset reports. Choose **Auto** for the headset default or tap a rate to save it across songs and restarts. **Active** shows the current display rate in Hz. The headset can lower it during play, and the game may render fewer frames per second.

## Playing notes

Each white dot lines up with a bezel button. Tap either when the note reaches the dot. If you start a slider on a button, move to the dot during the waiting beat. The cabinet has fixed dimensions based on estimated arcade spacing. The dots sit 23.5 cm from the center and the buttons sit 30.5 cm from it.

**Pulse** and **Redline** use the eight ring lanes. **Drift** adds touches, holds, sliders and breaks. Try the first touch at 4.8 seconds and the center touch hold at 9.6 seconds.

| Color | How to play |
| --- | --- |
| Red | Tap when the circle reaches its dot. For a [hold](holds.gif), keep pressing the dot or button until the tail arrives. |
| Blue | Touch where the four triangles close. If a timer appears, stay there until it empties. For a slide, tap the star, wait one beat and swipe along the arrows to the end. You can move ahead of the star. |
| Yellow | Start both notes together, even if they’re different types. |
| Orange | Tap the orange ring for a break. It’s worth five regular notes and counts once toward combo. A yellow rim marks a paired break. |

On desktop use the mouse for gestures and the number keys for a second dot. Two simultaneous traces require two tracked hands or controllers.

Choose **Details** after a song to see timing by note type. Critical and Perfect both earn full points. Great and Good earn 60%. A miss breaks the chain. Fast and Late count successful hits outside the critical window. Lost shows the percentage points each row cost you. **Next** returns to song select.

## Pause and note speed

In song select, the right grip starts a song and the left grip recenters the board. Both shortcuts are disabled during play. Press **Menu** on the left Quest controller or **Esc** during play or practice. The song and score freeze while two preview notes keep moving. Use **Slower** or **Faster**, move the left stick sideways, or press the left and right arrow keys.

- **Save for song** remembers the speed for this chart, including practice runs.
- **Save as default** applies it to this song and every song without a custom speed.
- **Use default** removes this song’s custom speed. It appears when the song has one.
- **Cancel** discards the edit and returns to the pause menu.

Saving resumes playback. Press **Menu** or **Esc** again to resume without saving. You have one second to put your hands back on any holds or slides. **Retry** restarts the run and **Songs** returns to song select.

![Pause menu with a note speed preview and both save options](pause.png)

## Practice

Select a song and open **Settings → Practice**. Squeeze a trigger or hold the mouse button and drag along the timeline. It runs from the beginning of the song to the last note head. Each change previews up to three seconds of audio. Press **Listen** to hear it again.

- **Left / Right** move the start point by a second. **Up / Down** change speed by five percentage points. The on-screen buttons do the same.
- **Start** plays from there to the end. Speed ranges from 50% to 150% and changes the pitch. Holds and slides that began before your start point are skipped.
- **Retry** repeats the section. Choose **Adjust** on the practice scorecard to change the settings, then **Back** to leave practice. Normal play always starts at the beginning at 100%.

![Practice controls on the cabinet](practice.png)

## Import songs

### Quest library

Launch WashingVR once to create the folders under `Android/data/dev.washingvr.rhythm/files/` in shared storage.

**AstroDX** — Copy the whole AstroDX folder, its `levels` folder or individual levels into `Songs`. Keep each UTF-8 `maidata.txt` beside its `track.mp3`, `track.ogg` or `track.wav`. Keep the optional `bg.png` in the same folder for cover art in song select and results. A [collection](https://wiki.astrodx.com/en/playlist) alone contains no music.

```text
Songs/
  AstroDX/
    levels/
      洗濯機のリズム/
        maidata.txt
        track.mp3
        bg.png
```

WashingVR scans at launch. If the game is open, choose **Settings → Library → Rescan**. Open [All songs](folders.png) to filter by folder. The count includes songs in subfolders. Tap the heart to add or remove the whole song from **Favorites**. Favorites are saved on the device. Moving or renaming a song folder can break the link to its favorite.

Each AstroDX level folder gets [one record](quest-song-select.png). Tap a difficulty under the title or click the left stick for the previous chart and the right stick for the next. Hold the right stick sideways to change songs. Stop on a record to hear a looping preview. Switching difficulty keeps it playing. The game reopens on the last song, difficulty and folder you selected. Japanese titles use Noto Sans JP.

**osu!** — Copy `.osz` sets into `Converts`, then choose **Settings → Library → Convert OSZ**. The game checks the maps, stores supported charts and their audio under `Converted`, and refreshes song select. Difficulties that use the same track share one audio file. Repeating the conversion skips identical archives. You can keep the originals in `Converts` or move them elsewhere.

The library skips missing tracks and unsupported charts. On supported charts, EX heads earn Critical anywhere in the hit window. You still have to finish the hold or slide. Firework markers keep their touch notes without the visual effect. Audio loads when you choose Play or Practice. Use mono or stereo audio at 8–48 kHz, up to 64 MiB and ten minutes. For an unopened `.adx` or `.zip` pack, extract it into `Songs` or use the desktop importer below.

### Desktop importer

Install [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) and [FFmpeg](https://ffmpeg.org/download.html). Make sure `dotnet` and `ffmpeg` are on your path. On Windows, drag one file or a folder onto [Import-Songs.cmd](../Tools/Import-Songs.cmd). On macOS or Windows you can also run the importer from the repository root.

```sh
dotnet run --project Tools/Import -- "/path/to/Songs"
dotnet run --project Tools/Import -- "/path/to/pack.adx" "./Import"
dotnet run --project Tools/Import -- "/path/to/set.osz" "./Import"
```

The optional second argument sets the output directory. Windows defaults to the player's Import folder. Other systems default to `./Import`. For Quest, copy the resulting song folders into the location below. Restart the player. The importer leaves your sources and existing destination folders alone. Each difficulty gets its own audio copy. The tool limits decoded audio to 24 MiB per chart and 1 GiB per run.

- **AstroDX** — Choose a songs directory, one level, or a [ZIP or ADX pack](https://wiki.astrodx.com/en/install/ios). Each level needs `maidata.txt` and a sibling `track.ogg`, `track.mp3` or `track.wav`. The number in brackets identifies the difficulty slot. Supported patterns include singles, pairs, breaks, touch sensors, holds and single-segment straight, circular and center-fold slides. Unsupported difficulties are skipped.
- **osu!** — Choose a [beatmap](https://osu.ppy.sh/wiki/en/Client/File_formats/osu_%28file_format%29), an `.osz` set or a folder. The audio file must be beside the map. Standard maps circles to dots or touch targets and spinners to center holds. Mania maps 1–8 columns around the ring and keeps hold durations. The importer skips maps that need more than two hands and ignores storyboards, skins and hitsounds.

Standard sliders wait one beat after the hit. Gentle curves stay smooth. Tight bends become [angular paths](angular-slider.gif), and the arrows reverse for each return trip. The converter fits linear, Bézier, circular and Catmull–Rom paths to the cabinet. A short path or one with less than 120 ms per pass after the wait becomes a hold.

## Local music

Create an `Import` directory under the player's persistent data folder. Use files you have permission to play. The usual locations are

- Windows — `%USERPROFILE%\AppData\LocalLow\WashingVR\WashingVR\Import`
- Quest — `Android/data/dev.washingvr.rhythm/files/Import` under shared storage

For manual imports, create a subfolder named after each song. Add a UTF-8 `chart.txt` (up to 128 KiB) and `audio.wav` (16-bit little-endian PCM, mono or stereo, 8–48 kHz, up to 24 MiB). Time zero is the start of the audio. Leave room for the last note. The chart accepts a single Simai difficulty body. This example starts after one beat.

```text
(120){4},1,3/7,5,E
```

A pair placed directly in `Import` appears as **Local**. You can also organize songs into subfolders. Sibling folders named `Title [Easy]` and `Title [Hard]` appear as one record with two difficulties. On a keyboard, use `[` and `]` to switch charts. Restart the player after changing files. Select a song and press **Play** to load it. If a pair fails validation, choose another record.

In the Unity scene Inspector, **Play Settings** controls sensitivity, horizontal offset, timing windows and latency. Positive latency subtracts milliseconds from input time. Saved placement settings override Inspector defaults. Approach speed changes the visual lead time.
