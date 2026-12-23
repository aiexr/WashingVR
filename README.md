# WashingVR

WashingVR turns a washing machine into a rhythm game for Meta Quest. Play with controllers or [experimental hand tracking](Docs/Playing.md#hand-tracking-experimental).

<p align="center">
  <a href="https://github.com/aiexr/WashingVR/raw/refs/heads/main/Docs/gameplay/slides.mp4"><img src="Docs/gameplay/slides.webp" width="32%" alt="Tracing a blue star slide across the glass"></a>
  <a href="https://github.com/aiexr/WashingVR/raw/refs/heads/main/Docs/gameplay/holds.mp4"><img src="Docs/gameplay/holds.webp" width="32%" alt="Holding paired yellow notes with both hands"></a>
  <a href="https://github.com/aiexr/WashingVR/raw/refs/heads/main/Docs/gameplay/combo.mp4"><img src="Docs/gameplay/combo.webp" width="32%" alt="Reaching a 112 combo on Quest"></a>
</p>

## Features

- Adjustable note speed, globally or per song
- Refresh rates up to **120 Hz** on supported Quest headsets
- Practice from any point at **50–150%** speed
- Song previews, favorites, difficulty selection and level sorting
- [Search](Docs/quest-search.png) by title, artist or difficulty, including Japanese names in romaji on Quest
- Three hit modes and remappable controls
- Adjustable cabinet height, score and combo placement
- Timing breakdown by note type, plus early and late hit counts

## Install on Quest

1. Check [GitHub Releases](https://github.com/aiexr/WashingVR/releases) for `WashingVR.apk` or [build it on macOS](Docs/Playing.md#meta-quest).
2. Install [Android Platform Tools](https://developer.android.com/tools/releases/platform-tools) and enable [Developer Mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/).
3. Connect your Quest over USB, allow USB debugging and run this from the APK folder.

   ```sh
   adb install -r WashingVR.apk
   ```

4. Open **Library → Unknown Sources → WashingVR**.

### Update on Quest

Download the latest APK from [Releases](https://github.com/aiexr/WashingVR/releases) and repeat step 3. **Keep WashingVR installed** to preserve your songs, scores and settings. If the signatures differ, use a build signed with the original key.

## Add songs

After the first launch, open `Android/data/dev.washingvr.rhythm/files/` on your Quest.

- **AstroDX** — Copy `levels` into `Songs`, then select **Settings → Library → Rescan**.
- **osu!** (experimental) — Copy `.osz` files into `Converts`, then select **Settings → Library → Convert OSZ**.

## Desktop and PC VR

[Download the source](https://github.com/aiexr/WashingVR/archive/refs/heads/main.zip), extract it and open the project in [Unity 6000.3.31f1](https://unity.com/releases/editor/whats-new/6000.3.31f1). Load [Pulse.unity](Assets/WashingVR/Gameplay/Pulse.unity) and press **Play**.

- **Keyboard** — Press **Space** to start and **1–8** to hit notes.
- **Windows PC VR** (experimental) — Follow the [OpenXR setup guide](Docs/Playing.md#windows-pc-vr).

---

[Player guide](Docs/Playing.md) · [Contributing](CONTRIBUTING.md) · [MIT license](LICENSE) · [Credits](ASSET_PROVENANCE.md) · [Third-party licenses](THIRD_PARTY_NOTICES.md)

**LLM disclosure** — 6.3 Astra was used to generate code for WashingVR.
