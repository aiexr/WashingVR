# WashingVR

Step into a one-person arcade and tap the ring to the beat. In **Pulse**, you have 20 seconds to hit 40 notes across eight glowing dots. Some notes arrive in pairs. Use either hand, or slide around the ring to catch a run of notes.

![The bubble cabinet during Pulse, with a double hit on opposite dots](Docs/pulse.png)

*Software preview using the game’s meshes, shader math and HUD with simulated inputs. [See the lobby with steady lights](Docs/lobby.png).*

## Play from source

[Download the source ZIP](https://github.com/aiexr/WashingVR/archive/refs/heads/main.zip) and extract it, or clone this repository. There is no packaged game download yet.

1. Install [Unity Hub](https://unity.com/download) and [Unity 6000.3.31f1](https://unity.com/releases/editor/whats-new/6000.3.31f1). For Quest, include Android Build Support, Android SDK & NDK Tools and OpenJDK. For Windows PC VR, include Windows Build Support.
2. In Unity Hub, add the folder containing `Assets`, `Packages` and `ProjectSettings`. Open it and let Unity finish importing. The editor sets up rendering and OpenXR on first import.
3. Open [Pulse.unity](Assets/WashingVR/Gameplay/Pulse.unity) in the editor and press **Play**. Click the Game view for keyboard input.

**Keyboard preview** — Press **Space** to start or retry. Keys **1–8** run clockwise starting just right of twelve o’clock. **R** stops and recenters the board. In the lobby, use the arrow keys to adjust reach and height.

## Playing in VR

Use the **left grip** to center the ring and the **right grip** to start or retry. In the lobby, adjust reach and height with the left stick, size and speed with the right. Press **B** or **Y** on Touch controllers, or **M** on the keyboard, to change modes.

| Mode | When the arc reaches the dot |
| --- | --- |
| Hit (default) | Tap through the dot. Pull back before another tap. |
| Trigger | Line up the cursor and squeeze the trigger. You can keep your hands close to you. |
| Trigger + hit | Touch the dot with the trigger squeezed on that hand. |

To slide, trace the ring without lifting your hand. In Trigger mode, hold the trigger and move the cursor across the dots from any distance. In Trigger + hit, keep the trigger down while touching the ring. Each new zone counts once.

Press **A** or **X** on Touch controllers, or **L** on the keyboard, to switch between moving and steady lights. The game remembers your mode and lighting choice.

## What works today

- **Included** — The original [Pulse track](Assets/WashingVR/Resources/WashingVR/Pulse.wav) and [chart](Assets/WashingVR/Resources/WashingVR/PulseChart.txt), timing judgments, chains and a final score. The chart, scoring and strike detection have automated tests.
- **Experimental** — Unity playback, Meta Quest (Android ARM64), Windows PC VR (OpenXR) and [one local chart and WAV pair](Docs/Playing.md). Neither headset target has a verified release build.
- **Planned** — [AstroDX library import](ROADMAP.md) by dragging in a songs folder or opening a compatible `.adx` or `.zip`. Sliding your hand can hit successive taps. The chart reader currently accepts taps and two-note chords.

[Build and play](Docs/Playing.md) · [Contributing](CONTRIBUTING.md) · [MIT license](LICENSE) · [Asset credits](ASSET_PROVENANCE.md) · [Third-party licenses](THIRD_PARTY_NOTICES.md)
