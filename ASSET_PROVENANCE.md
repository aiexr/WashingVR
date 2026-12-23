# Asset provenance

| Asset | Origin and process | Scope |
| --- | --- | --- |
| PulseChart.txt | Original 40-tap exercise authored for WashingVR in `Tools/generate_pulse.py`. Eight measures and a four-beat count-in. | Bundled demo |
| Pulse.wav | Original synthesis in the same script. Oscillators, seeded noise, envelopes and a programmed chord progression. No samples or recordings. Mono PCM, 48 kHz, 20 seconds. | Bundled demo |
| Drift and Redline | Original 100 and 150 BPM exercises in `Tools/generate_songs.py`. Synthesized 48 kHz mono audio, 24 and 16 seconds respectively. | Bundled songs |
| Orbit geometry and effects | Original C# mesh generation, material and stereo shader under `Rendering`. The board, notes and contact effects are generated at runtime. | Project source and scene |
| Lobby and results | Original world-space layout and copy under `UI`. Uses [Lilita One, Varela Round and Noto Sans JP](THIRD_PARTY_NOTICES.md#fonts) under the SIL Open Font License. | Player UI |
| Arcade booth | Original procedural cabinet, bubble character, laundromat, washer drums and lighting in `Rendering/ArcadeBooth.cs` and `Booth.shader`. No imported meshes, textures, logos or reference-project files. | Player environment |
| [Quest gameplay](Docs/gameplay) | WashingVR hand-tracking footage captured on a Meta Quest. The silent MP4 clips and looping WebP previews show slides, holds and a 112 combo. No audio, song files, cover art or phone footage is included in these clips. | README |
| [Quest song select](Docs/quest-song-select.png) and [folders](Docs/folders.png) | Software renders of the Quest vertex buffers and shaders with the local Japanese test charts in `Quest/Tests/LibraryCheck.cs`. | Documentation previews |
| [Quest gloves](Docs/quest-gloves.png) | Software render using simulated joint positions and the glove mesh adapted from USC VR. See the [MIT notice](Quest/licenses/USC.txt). | Documentation preview |
| [Quest refresh rate](Docs/quest-refresh.png) | Software render of the Quest menu using the simulated display modes in `Quest/Tests/RefreshRateCheck.cs`. | Documentation preview |
| [Lobby](Docs/lobby.png), [song select](Docs/song-select.gif), [note speed](Docs/note-speed.png), [pause](Docs/pause.png), [display](Docs/display.png), [hits](Docs/hit-effects.gif), [practice](Docs/practice.png), [Pulse](Docs/pulse.png), [results](Docs/results.png), [details](Docs/details.png), [hold lengths](Docs/holds.gif), [slider speeds](Docs/sliders.gif) and [a reversing slider](Docs/angular-slider.gif) | Software renders of the original C# mesh and HUD output. Simulated menu navigation and taps, short and long holds, a slider speed comparison and a synthetic two-pass curve, 0.59 m reach, 0.235 m dot radius, 0.305 m button radius, height −0.032 m. Lobby view offset 0.16 m right. WebGL translation of the booth shader with the bundled fonts. Color and text rendering may differ in Unity. | Documentation previews, not headset captures |

The demo files are reproducible from the project-owned generator with Python 3 and its standard library. Run `python3 Tools/generate_pulse.py` and `python3 Tools/generate_songs.py` from the repository root to replace the included charts and audio. Preserve local edits separately. No external songs, chart packs, artwork or models are included.

The [MIT license](LICENSE) covers the generator and rendering code. The repository does not grant separate music or chart rights for third-party material. Confirm the licensing scope for the generated demo and previews before redistribution.
