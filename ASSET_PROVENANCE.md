# Asset provenance

| Asset | Origin and process | Scope |
| --- | --- | --- |
| PulseChart.txt | Original 40-tap exercise authored for WashingVR in `Tools/generate_pulse.py`. Eight measures and a four-beat count-in. | Bundled demo |
| Pulse.wav | Original synthesis in the same script. Oscillators, seeded noise, envelopes and a programmed chord progression. No samples or recordings. Mono PCM, 48 kHz, 20 seconds. | Bundled demo |
| Orbit geometry and effects | Original C# mesh generation, material and stereo shader under `Rendering`. The board, notes and contact effects are generated at runtime. | Project source and scene |
| Lobby and results | Original world-space layout and copy under `UI`. Uses the editor-provided legacy runtime font under Unity terms. | Player UI |

The demo files are reproducible from the project-owned generator with Python 3 and its standard library. Run `python3 Tools/generate_pulse.py` from the repository root to regenerate both. This replaces the bundled pair. Preserve local edits separately. No external songs, chart packs, artwork or models are included. Blender is the intended authoring tool for future meshes.

The demo accompanies this private development build. The source license covers the generator code. Confirm any separate content permissions and distribution terms before a public release.
