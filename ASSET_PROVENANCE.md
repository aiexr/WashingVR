# Asset credits

## Bundled songs

The project’s Python scripts generate both the charts and the audio. All three tracks use 48 kHz mono PCM without recorded samples.

| Song | Tempo | Length | Source |
| --- | ---: | ---: | --- |
| Pulse | 120 BPM | 20 s | [generate_pulse.py](Tools/generate_pulse.py) |
| Drift | 100 BPM | 24 s | [generate_songs.py](Tools/generate_songs.py) |
| Redline | 150 BPM | 16 s | [generate_songs.py](Tools/generate_songs.py) |

## Cabinet and interface

[ArcadeBooth.cs](Assets/WashingVR/Rendering/ArcadeBooth.cs) builds the cabinet, mascot, washing machines and room. [Rendering](Assets/WashingVR/Rendering) draws notes and hit effects. The [interface](Assets/WashingVR/UI) uses [Lilita One, Varela Round and Noto Sans JP](THIRD_PARTY_NOTICES.md#fonts).

The optional Quest gloves adapt [USC VR geometry](Quest/src/Gloves.cpp). See the [MIT notice](Quest/licenses/USC.txt) and [native component credits](THIRD_PARTY_NOTICES.md#native-quest-player).

## Gameplay and screenshots

The three [README clips](Docs/gameplay) come from actual Quest hand-tracking sessions. The MP4s and animated WebP previews contain gameplay only, with no audio or phone footage.

The other images in [Docs](Docs) are software renders. The Quest menu previews use test charts, simulated hand positions and simulated refresh rates. The remaining images and animations use the game’s meshes, interface and a WebGL version of the booth shader.

The [project license](LICENSE) doesn’t grant rights to third-party songs or charts. Check permissions before redistributing imported content or captures that include it.
