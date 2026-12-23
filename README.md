# WashingVR

WashingVR turns a washing machine into a rhythm game for Meta Quest. Play with controllers or [experimental hand tracking](Docs/Playing.md#hand-tracking-experimental).

<a href="https://github.com/aiexr/WashingVR/raw/refs/heads/main/Docs/gameplay/slides.mp4"><img src="Docs/gameplay/slides.webp" width="32%" alt="Tracing a blue star slide across the glass"></a>
<a href="https://github.com/aiexr/WashingVR/raw/refs/heads/main/Docs/gameplay/holds.mp4"><img src="Docs/gameplay/holds.webp" width="32%" alt="Holding paired yellow notes with both hands"></a>
<a href="https://github.com/aiexr/WashingVR/raw/refs/heads/main/Docs/gameplay/combo.mp4"><img src="Docs/gameplay/combo.webp" width="32%" alt="Reaching a 112 combo on Quest"></a>

## Install on Quest

1. Check [GitHub Releases](https://github.com/aiexr/WashingVR/releases) for `WashingVR.apk`. If no APK is available, [download the source](https://github.com/aiexr/WashingVR/archive/refs/heads/main.zip) and [build it on macOS](Docs/Playing.md#meta-quest).
2. Enable [Developer Mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/), connect your Quest over USB and allow USB debugging.
3. Install [Android Platform Tools](https://developer.android.com/tools/releases/platform-tools) and run `adb install -r WashingVR.apk` from the folder containing the APK.
4. Open **Library → Unknown Sources → WashingVR**.

### Update on Quest

**Keep WashingVR installed.** Download the latest `WashingVR.apk` from [Releases](https://github.com/aiexr/WashingVR/releases), connect your Quest and run `adb install -r WashingVR.apk` again. This keeps your songs, scores and settings. If the signatures don't match, use a build signed with the original key.

## Features

- Adjustable note speed, globally or per song
- Selectable refresh rates up to 120 Hz on supported Quest headsets
- Practice mode with a custom start time and 50–150% playback speed
- Song previews, favorites and difficulty selection
- Remappable controls and three controller hit modes
- Adjustable cabinet height and customizable score and combo displays
- Timing breakdown by note type, with early and late hit counts

## Add songs

After the first launch, open `Android/data/dev.washingvr.rhythm/files/` on your Quest.

- **AstroDX** — Copy your `levels` folder into `Songs`, then choose **Settings → Library → Rescan**.
- **osu!** — Copy `.osz` files into `Converts`, then choose **Settings → Library → Convert OSZ**. Conversion is experimental.

## Desktop and PC VR

Open the project in [Unity 6000.3.31f1](https://unity.com/releases/editor/whats-new/6000.3.31f1), load [Pulse.unity](Assets/WashingVR/Gameplay/Pulse.unity) and press **Play**. Use **Space** to start and **1–8** to hit notes. [Windows PC VR](Docs/Playing.md#windows-pc-vr) is experimental.

[Player guide](Docs/Playing.md) · [Roadmap](ROADMAP.md) · [Contributing](CONTRIBUTING.md) · [MIT license](LICENSE) · [Credits](ASSET_PROVENANCE.md) · [Third-party licenses](THIRD_PARTY_NOTICES.md)

## LLM disclosure

6.3 Astra was used to generate code for WashingVR.
