# WashingVR

WashingVR is a VR rhythm game about tapping an eight-zone ring in time with music. The first exercise, **Pulse**, has 40 taps in 20 seconds. Mint and amber arcs expand toward the outer markers. Strike the corresponding pad as the arc meets the marker, then pull your hand back before the next hit. Either hand can play any zone.

## Run Pulse

1. Open this folder in Unity **6000.3.11f1** (6.3 LTS). Install Android Build Support with the SDK, NDK and OpenJDK for Quest. Install the desktop build module for your PC target.
2. Let Package Manager resolve the pinned manifest. The editor configures URP and OpenXR on first import. **WashingVR → Configure project** repeats setup. Check Project Settings → XR Plug-in Management → Project Validation for the active target.
3. Open `Assets/WashingVR/Gameplay/Pulse.unity` and enter Play Mode. For a PC headset, select the intended OpenXR runtime, such as SteamVR, before launching the player.
4. Face forward with your hands between you and the ring. Press the left trigger to place the board. Adjust it in the lobby, then press the right trigger. Listen for four beats before the first tap.

| Action | Controller | Keyboard preview |
| --- | --- | --- |
| Start or retry | Right trigger | Space |
| Stop and recenter | Left trigger | R |
| Set reach and height | Left stick, horizontal and vertical | Arrow keys |
| Ring radius and approach speed | Right stick, horizontal and vertical | Inspector |
| Hit a pad | Move through it, then withdraw | 1–8 clockwise from the top |

On the WashingVR scene object, adjust sensitivity, horizontal offset, timing windows and latency in Play Settings. Positive latency values subtract milliseconds from the measured input time. Saved placement preferences take precedence over inspector defaults. Approach speed changes only what you see.

For a Quest development build, switch the build profile to Android, run setup and build the enabled Pulse scene. The target uses Vulkan, ARM64 and IL2CPP. For PC, select the desktop profile. Run a real session and profile the target hardware before treating 90 Hz, audio offset or controller feel as verified.

## Chart scope

`SimaiChart.Parse` accepts a single Simai difficulty body with tempo, subdivisions, rests, plain taps and two-zone chords. This example starts after one beat.

```text
(120){4},1,3/7,5,E
```

## Local import

Create an `Import` folder inside `Application.persistentDataPath`. On Quest the usual path is `Android/data/dev.washingvr.rhythm/files/Import`. Place both files there and restart the player.

- `chart.txt` holds a single UTF-8 difficulty body up to 128 KiB. Time zero is the start of the audio.
- `audio.wav` holds mono or stereo 16-bit little-endian PCM at 8–48 kHz, up to 24 MiB. Leave enough time after the final note.

The lobby shows **LOCAL** when the pair loads. An invalid pair shows **Import failed** and falls back to Pulse. Move both files out of the slot to return to the demo. Custom files stay outside the project. A library browser, holds and slide paths are outside this first slice.

## Checks

From the repository root with .NET SDK 10, run the same portable test sources used by Unity Edit Mode.

```sh
dotnet restore Tools/Checks/Checks.csproj --locked-mode
dotnet run --no-restore --project Tools/Checks -- --workers=0 --noresult
```

For editor verification, configure the project first and run the Edit Mode suite in Test Runner. In batch mode use the Unity executable for your installation.

```sh
"$UNITY" -batchmode -quit -projectPath "$PWD" -executeMethod WashingVR.Editor.ProjectSetup.Configure -logFile -
"$UNITY" -batchmode -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD/TestResult.xml" -logFile -
```

The portable checks exercise the parser, timestamps, hit detection, scoring and demo. Unity import, player builds and headset testing are separate checks.

## Rights and design

The [MIT license](LICENSE) covers eligible project-owned source code. See [third-party notices](THIRD_PARTY_NOTICES.md) for other components and [asset provenance](ASSET_PROVENANCE.md) for the demo. Use only local material you have permission to use. See [architecture](ARCHITECTURE.md) and [contributing](CONTRIBUTING.md).
