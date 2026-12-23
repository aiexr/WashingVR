# How WashingVR runs

Quest and Unity share the [game loop](Assets/WashingVR/Gameplay/PulseDirector.cs), [chart readers](Assets/WashingVR/ChartImport), [scoring](Assets/WashingVR/Core/TapSession.cs) and [menus](Assets/WashingVR/UI).

- **Quest** starts in [Android.cs](Quest/Host/Android.cs). The [OpenXR host](Quest/src/Android.cpp) reads tracking and submits both eyes. [Shared.projitems](Quest/Shared.projitems) selects the C# sources compiled with `WASHING_QUEST`.
- **Desktop and PC VR** start in [Pulse.unity](Assets/WashingVR/Gameplay/Pulse.unity). Unity supplies the input system, audio scheduler and renderer.

## From a hand movement to a score

1. [StrikeInput](Assets/WashingVR/Gameplay/Detection/StrikeInput.cs) converts consecutive poses into contacts. It interpolates where and when the hand crossed the cabinet plane, so a fast strike between frames can still register. [HandContacts](Assets/WashingVR/Gameplay/Detection/HandContacts.cs) handles tracked joints.
2. [PulsePlayback](Assets/WashingVR/Gameplay/Detection/PulsePlayback.cs) applies the latency offset to the song clock. The input queue sorts hits from both hands by timestamp and waits 14 ms for the other hand. Note expiry trails the clock by 80 ms to allow for interpolated crossings.
3. [TapSession](Assets/WashingVR/Core/TapSession.cs) matches the closest pending note in the zone. Ties go to the earlier note. Holds and slides use the initial hit time for grading. The session awards points only after the gesture succeeds.
4. [OrbitView](Assets/WashingVR/Rendering/OrbitView.cs) draws the visible notes and hit effects in a reusable mesh. The room and cabinet use separate static meshes. The shared [note path](Assets/WashingVR/Core/TapNote.cs) drives both rendering and contact tests.

## Timing

Quest counts audio frames in the AAudio callback. Unity measures DSP time since scheduled playback began. Both clocks allow negative times during count-in.

Practice skips notes that start before the selected start, then divides the remaining offsets and durations by playback speed. Timing windows and hand velocity stay in real time. Practice never writes a personal best.

The session compares integer microseconds. Each upper limit below is inclusive at the [default settings](Assets/WashingVR/Storage/PlaySettings.cs).

| Grade | Maximum error | Credit |
| --- | ---: | ---: |
| Critical | 22.5 ms | 100% |
| Perfect | 45 ms | 100% |
| Great | 77.5 ms | 60% |
| Good | 110 ms | 60% |

A miss breaks the combo. Break notes weigh five times as much as ordinary notes but count once toward combo. The final score is the weighted fraction earned, multiplied by 1,000,000 and rounded down.

Holds tolerate 140 ms of lost contact with a tracked hand and 80 ms with a controller or mouse. Slides track progress through ordered regions along the path. Missing the endpoint counts as a miss.

## Where to change things

- [CabinetSize](Assets/WashingVR/Core/CabinetSize.cs) defines the eight lanes. Lane zero starts 22.5° clockwise from the top. Dot centers sit 23.5 cm from the center and bezel buttons sit 30.5 cm out.
- [GestureVelocity](Assets/WashingVR/Gameplay/Detection/GestureVelocity.cs) estimates starting and ending velocity in metres per second. Two samples give an average. Three allow separate endpoint estimates.
- [SongLibrary](Quest/Host/SongLibrary.cs) scans folders and keeps supported chart slots. [OszImport](Quest/Host/OszImport.cs) handles Quest conversions. The [desktop importer](Tools/Import/Program.cs) writes chart and WAV pairs.
- [Quest preferences](Quest/Host/PlayerPrefs.cs) save to `player.json`. Unity uses PlayerPrefs. Song paths identify favorites and best scores, so renaming a folder can separate a chart from its records.
