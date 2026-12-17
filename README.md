# WashingVR

WashingVR is a VR rhythm game about tapping an eight-zone ring in time with music. The first exercise, **Pulse**, has 40 taps in 20 seconds. Mint and amber arcs expand toward the outer markers. Strike the corresponding pad as the arc meets the marker, then pull your hand back before the next hit. Either hand can play any zone.

## Prerequisites

- Unity **6000.3.11f1** (6.3 LTS).
- Android Build Support for that editor installation, including Android SDK & NDK Tools and OpenJDK. Check installed modules in Unity Hub before importing for Quest.
- The desktop build module for the intended PC target. Project setup configures both Standalone and Android OpenXR settings.
- Successful resolution of the pinned packages, including URP, XR Plug-in Management and OpenXR.
- For headset verification, a Quest with developer mode enabled, paired controllers and an authorized development connection. A desktop OpenXR headset also needs its intended runtime selected.
- .NET SDK 10 for the separate portable checks.

## Run Pulse

1. Open this folder in Unity and let Package Manager resolve the pinned manifest.
2. The interactive editor configures URP and OpenXR on first import. **WashingVR → Configure project** repeats setup. Check Project Settings → XR Plug-in Management → Project Validation for the active target.
3. Open `Assets/WashingVR/Gameplay/Pulse.unity` and enter Play Mode. For a PC headset, select the intended OpenXR runtime, such as SteamVR, before launching the player.
4. Face forward with your hands between you and the ring. Press the left trigger to place the board. Adjust it in the lobby, then press the right trigger. Listen for four beats before the first tap. On start or retry, pull each hand clear of the ring toward you before striking. Holding a hand against a pad through the count-in does not tap it.

| Action | Controller | Keyboard preview |
| --- | --- | --- |
| Start or retry at any time | Right trigger | Space |
| Stop and recenter | Left trigger | R |
| Set reach and height | Left stick, horizontal and vertical | Arrow keys |
| Ring radius and approach speed | Right stick, horizontal and vertical | Inspector |
| Hit a pad | Move through it, then withdraw | 1–8 clockwise from the top |

Pulse shows **Ready** before playback, then counts down **4–3–2–1** with the four bells. The display shows your latest judgment, score and chain. Results appear after the music ends and every tap is judged. Retry keeps the board in place, stops the current audio and starts a fresh count-in.

On the WashingVR scene object, adjust sensitivity, horizontal offset, timing windows and latency in Play Settings. Positive latency values subtract milliseconds from the measured input time. Saved placement preferences take precedence over inspector defaults. Approach speed changes only what you see.

For a Quest development build, switch the build profile to Android, run setup and build the enabled Pulse scene. The target uses Vulkan, ARM64 and IL2CPP. For PC, select the desktop profile. Run a real session and profile the target hardware before treating 90 Hz, audio offset or controller feel as verified.

## Unity setup verification

Use a disposable local project copy for clean and partial import checks. Keep the original project and artwork intact. The following are expected results to verify in Unity, not recorded test passes. Editor verification requires the specified Unity version and resolved packages. Android builds additionally require the Android toolchain. Quest behavior remains unverified until tested on a connected headset.

### Clean import

1. Open a fresh copy without a generated Library or previously generated setup assets. Wait for package resolution and script compilation to finish. Check the Console for errors.
2. In Project Settings → Graphics, confirm the default render pipeline is the generated Universal Render Pipeline asset. Inspect its renderer reference. A newly generated pipeline should use 4× MSAA, HDR off and SRP Batcher on. Check that the active Quality level does not override it with an unintended pipeline.
3. In XR Plug-in Management, check the Standalone and Android tabs separately. Both should have OpenXR enabled, single-pass instanced rendering and the Oculus Touch Controller Profile. Standalone should also enable the Valve Index and HTC Vive controller profiles. Android should enable Meta Quest Support.
4. Switch to the Android build profile. Confirm IL2CPP, ARM64, landscape-left orientation and Vulkan as the only graphics API. Run Project Validation for Android and resolve any blocking errors before building. Check Standalone validation separately for desktop use.

### Partial import and repeat configuration

Test each case independently in a disposable copy. Save the affected settings and reopen the project to exercise interactive import detection.

- **Incomplete XR target:** Keep the existing provider settings and URP pipeline. Disable OpenXR for Android while leaving Standalone configured. Confirm that reopening restores the Android loader and required features. Repeat with Standalone incomplete instead.
- **Incomplete features:** Keep both loaders enabled but disable Meta Quest Support on Android. Confirm that reopening restores it. Repeat with a required desktop controller profile disabled.
- **Missing pipeline:** Record the existing renderer asset's GUID and a renderer setting. Remove only the generated pipeline asset, leaving the renderer intact. Run **WashingVR → Configure project** and confirm the recreated pipeline references the same renderer, with its GUID and setting unchanged.
- **Repeat configuration:** Run **WashingVR → Configure project** twice, save and reopen. Confirm the pipeline, renderer and provider references persist, each target has one OpenXR loader, required features remain enabled and no duplicate setup assets appear.

### Asset conflicts and renderer recovery

Use a separate disposable copy for each failure case. Record the affected asset GUIDs and settings before testing. Never replace original project assets to simulate a failure.

- **Incompatible pipeline:** Place an unrelated Unity asset at the generated `Pipeline.asset` location instead of a URP pipeline. Run setup. Expect an error identifying the expected type and conflicting asset. Confirm its GUID and contents remain unchanged.
- **Incompatible renderer:** With the generated pipeline absent, place an incompatible asset at the generated `Renderer.asset` location. Run setup. Confirm it reports the conflict without replacing the asset or creating a pipeline from invalid renderer data.
- **Incompatible providers:** Start without registered XR provider settings and place an incompatible asset at the generated `Providers.asset` location. Run setup. Confirm it reports the conflict and preserves the existing asset. A valid registered provider should be reused without loading a replacement.
- **Missing renderer reference:** Keep the generated URP pipeline assigned and both XR targets configured. Clear a renderer reference in the pipeline Inspector, save and reopen. Confirm the Console identifies the pipeline and missing renderer slot. Run setup explicitly and confirm it also stops without replacing the pipeline or rewriting its renderer list. Check that unrelated pipeline settings and its GUID remain unchanged.
- **Invalid default renderer:** In a disposable copy with no valid default renderer, confirm setup reports the invalid selection rather than replacing the pipeline.

For an asset conflict, inspect import errors first. Restore the expected asset or move the conflicting asset to a safe location before retrying. For a missing renderer, restore the original renderer asset or repair the Renderer List in the pipeline Inspector and select a valid default renderer. If setup cannot inspect the renderer list, check the installed URP package and pipeline import errors rather than recreating the pipeline.

After each repair, run **WashingVR → Configure project** twice and reopen the project. Repeat the clean-import settings checks and confirm existing valid asset references and settings persist.

If package resolution, loader assignment or feature discovery fails, check the Console, installed platform modules and package resolution before repeating setup.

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

For editor verification, configure the project first and run the Edit Mode suite in Test Runner. Batch mode skips automatic setup, so invoke configuration explicitly before running tests. Use the Unity executable for your installation.

```sh
"$UNITY" -batchmode -quit -projectPath "$PWD" -executeMethod WashingVR.Editor.ProjectSetup.Configure -logFile -
"$UNITY" -batchmode -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD/TestResult.xml" -logFile -
```

Check the configuration log and Edit Mode results for failures. The portable checks exercise the parser, timestamps, hit detection, scoring and demo. They do not establish that Unity imports successfully, Android builds work or headset behavior is correct.

### Quest smoke check

Build and run Pulse on the connected Quest after Android validation and Edit Mode checks pass.

- Verify stereo rendering, controller tracking, board placement, reach adjustment and recentering.
- Start Pulse and confirm the four-beat count-in, audio alignment and all eight zones. Try both hands and withdraw between successive taps.
- Compare on-time, early, late and missed taps against the displayed judgments and score. Complete the 40-tap exercise and confirm retry starts a fresh run.
- Restart with a valid local chart and audio pair, then with an invalid pair. Confirm **LOCAL** for the valid pair and **Import failed** with Pulse available for the invalid pair.
- Record observed timing, frame rate and controller feel on the target device. Keyboard preview is not a substitute for these checks.

## Rights and design

The [MIT license](LICENSE) covers eligible project-owned source code. See [third-party notices](THIRD_PARTY_NOTICES.md) for other components and [asset provenance](ASSET_PROVENANCE.md) for the demo. Use only local material you have permission to use. See [architecture](ARCHITECTURE.md) and [contributing](CONTRIBUTING.md).
