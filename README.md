# WashingVR

Step into a one-person arcade and tap the ring to the beat. In **Pulse**, you have 20 seconds to hit 40 notes across eight pads. Some notes arrive in pairs. Either hand can reach any pad.

![The bubble cabinet during Pulse, with a double hit at the top and bottom of the ring](Docs/pulse.png)

*Gameplay preview rendered from the game meshes and HUD with simulated inputs. [See the lobby with steady lights](Docs/lobby.png).*

## Play from source

[Download the source ZIP](https://github.com/aiexr/WashingVR/archive/refs/heads/main.zip) and extract it, or clone this repository. There is no packaged game download yet.

1. Install [Unity Hub](https://unity.com/download) and [Unity 6000.3.31f1](https://unity.com/releases/editor/whats-new/6000.3.31f1). For Quest, include Android Build Support, Android SDK & NDK Tools and OpenJDK. For Windows PC VR, include Windows Build Support.
2. In Unity Hub, add the folder containing `Assets`, `Packages` and `ProjectSettings`. Open it and let Unity finish importing. The editor sets up rendering and OpenXR on first import.
3. Open [Pulse.unity](Assets/WashingVR/Gameplay/Pulse.unity) in the editor and press **Play**. Click the Game view for keyboard input.

**Keyboard preview** — Press **Space** to start or retry. Keys **1–8** run clockwise from the top. **R** stops and recenters the board. In the lobby, use the arrow keys to adjust reach and height.

**VR controls** — Face forward and press the left trigger to center the ring. Adjust reach and height with the left stick, size and speed with the right. Press the right trigger to start or retry. Pull both hands back during the four bells. Strike as each moving arc meets its outer marker, then pull back before the next tap.

**Cabinet lights** — Press **A** or **X** on Touch controllers, or **L** on the keyboard, to switch between moving and steady lights. Your choice is saved.

## What works today

- **Included** — The original [Pulse track](Assets/WashingVR/Resources/WashingVR/Pulse.wav) and [chart](Assets/WashingVR/Resources/WashingVR/PulseChart.txt), timing judgments, chains and a final score. The chart, scoring and strike detection have automated tests.
- **Experimental** — Unity playback, Meta Quest (Android ARM64), Windows PC VR (OpenXR) and [one local chart and WAV pair](Docs/Playing.md). Neither headset target has a verified release build.
- **Planned** — [AstroDX library import](ROADMAP.md) by dragging in a songs folder or opening a compatible `.adx` or `.zip`. The current player only handles taps and two-note chords.

[Build and play](Docs/Playing.md) · [Contributing](CONTRIBUTING.md) · [MIT license](LICENSE) · [Asset credits](ASSET_PROVENANCE.md) · [Third-party licenses](THIRD_PARTY_NOTICES.md)
