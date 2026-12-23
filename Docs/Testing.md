# Testing WashingVR

## Checks

From the repository root with .NET SDK 10, run the same portable test sources used by Unity Edit Mode.

```sh
dotnet restore Tools/Checks/Checks.csproj --locked-mode
dotnet run --no-restore --project Tools/Checks -- --workers=0 --noresult
python3 -m unittest discover -s Tools -p 'test_*.py'
```

Install FFmpeg to include the desktop import fixtures. For editor verification, configure the project first and run the Edit Mode suite in Test Runner. Batch mode skips automatic setup, so invoke configuration explicitly before running tests. Use the Unity executable for your installation.

```sh
"$UNITY" -batchmode -quit -projectPath "$PWD" -executeMethod WashingVR.Editor.ProjectSetup.Configure -logFile -
"$UNITY" -batchmode -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD/TestResult.xml" -logFile -
```

Check the configuration log and Edit Mode results for failures. The portable checks exercise the parser, timestamps, hit detection, scoring and demo. They do not establish that Unity imports successfully, Android builds work or headset behavior is correct.

### Quest smoke check

Build the [native APK](Playing.md#meta-quest) first. Run these checks without a headset from the repository root.

```sh
dotnet run --project Quest/Tests
c++ -std=c++17 Quest/Tests/Mixer.cpp -o Quest/build/mixer-test
Quest/build/mixer-test
c++ -std=c++17 Quest/Tests/Gloves.cpp Quest/src/Gloves.cpp -o Quest/build/gloves-test
Quest/build/gloves-test
```

The desktop harness runs the Quest game loop with simulated input and audio. It checks the native data layout, triangles, bundled charts, a full Pulse run, haptic requests, pause and score reload. The C++ tests exercise the mixer and glove mesh separately. For device checks, install the signed APK and start Pulse.

- Inspect the merged APK manifest for `com.oculus.permission.HAND_TRACKING` and optional `oculus.software.handtracking`. Launch with controllers first, then put both down. With hand tracking enabled, verify that menu cursors disappear and each touch makes one selection. Try practice scrubbing, palm and knuckle strikes, then roll from thumb to little finger during a slide. Push through the glass and check that the glove stays on the surface. Test direct hits in each saved controller mode. Cover one hand and bring it back at the glass. Require a withdrawal before its next strike.
- Verify controller pulses on the correct side for menu presses, taps, both ends of a hold or slide, and a stronger break. Check both sides on a pair. Misses and bare hands should stay silent. Check cancellation on pause, tracking loss and retry.
- Browse rapidly in both directions across the ends of the list. Check the jacket and title settle on the same track. Check **Controls → Note speed** at both limits, after relaunch and after restoring the default. Compare timing with Practice at 75%.
- Pause with left **Menu** or **Esc** before the count-in, mid-hold and mid-slide. Check that only the preview advances, menu input cannot score and resuming restores sync after one second. Try retrying and leaving from pause in Practice.
- Save a custom speed for Pulse. In Drift, save a different global speed. Relaunch and check that Pulse kept its speed and Redline uses the new default. On Pulse, try **Cancel**, then **Use default** and verify the change survives retry.
- Verify stereo rendering, controller tracking, board placement, reach adjustment and recentering.
- Open Display from Controls and Pause. Check score, combo and judgments separately, then hide all three. Verify persistence after relaunch and confirm results still count every note.
- Check opposite dot centers are 47 cm apart and opposite button centers are 61 cm apart. In each hit mode, try every lane on glass and bezel. Hold a button, slide to its dot and verify the lane fires once. Check press travel and release. Ring notes should start a quarter of the way from the center to the dot.
- Start Pulse and confirm the four-beat count-in, audio alignment and all eight zones. Try both hands and withdraw between successive taps.
- Compare on-time, early, late and missed taps against the displayed judgments and score. Complete the 40-tap exercise and confirm retry starts a fresh run.
- Restart with a valid local chart and audio pair, then with an invalid pair. Choose each in song select. Check that invalid tracks show **Import failed** and never play the previous song.
- Try Drift in all three modes. Test early release, leaving a path, losing tracking and holding a touch through the end. Check Details, Next, Retry, saved bests and bindings after relaunch.
- Record observed timing, frame rate and controller feel on the target device. Keyboard preview is not a substitute for these checks.

## Unity setup verification

Use a disposable local project copy for clean and partial import checks. Keep the original project and artwork intact. The following are expected results to verify in Unity, not recorded test passes. Editor verification requires the specified Unity version and resolved packages. Android builds additionally require the Android toolchain. Quest behavior remains unverified until tested on a connected headset.

### Clean import

1. Open a fresh copy without a generated Library or previously generated setup assets. Wait for package resolution and script compilation to finish. Check the Console for errors.
2. In Project Settings → Graphics, confirm the default render pipeline is the generated Universal Render Pipeline asset. Inspect its renderer reference. A newly generated pipeline should use 4× MSAA, HDR off and SRP Batcher on. Check that the active Quality level does not override it with an unintended pipeline.
3. In XR Plug-in Management, check the Standalone and Android tabs separately. Both should have OpenXR enabled, single-pass instanced rendering and the Oculus Touch Controller Profile. Standalone should also enable the Valve Index and HTC Vive controller profiles. Android should enable Meta Quest Support and Hand Tracking Subsystem.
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

## Booth checks

On both targets, recenter, then adjust reach and height. Check that the room stays put while the cabinet follows the ring. Check both eyes from the center and from either side, at the nearest and farthest reach settings. Confirm the HUD, note edges and cursors are legible. Cycle modes with B, Y or M between songs. Check grip start and centering in song select. Squeeze both grips mid-song and verify the run continues. Retry from pause. Check clicks from near and far, physical strikes with and without the trigger, slides in both directions across the top seam and simultaneous opposite-hand taps. Hold on one dot and confirm there are no repeated hits. Test the cabinet lamps in the lobby, during Pulse, at results and after a retry. Toggle motion with A, X or L. Check that the washer drums, mascot and lamp chase stop, verify that scoring and hit feedback still work, then restart and check that the setting persisted. Capture the lobby and gameplay from each verified build.

Browse quickly, then stop on a local record. Check that the preview loops, continues through difficulty changes and stops on leaving song select. Relaunch after choosing a difficulty inside Favorites. Verify the song, folder and difficulty.

In Practice, drag with each trigger and the mouse, then nudge the start time and speed. Check that the final position plays audibly, Listen repeats it, and no preview audio leaks into Back or Start. Try 50%, 100% and 150% with bundled and local music. Check sync at the last note, retry, adjust and confirm a practice high score leaves the normal best unchanged.

For release tooling, run `python3 -m unittest discover -s Tools -p 'test_*.py'`. The tests use synthetic players and intercept Butler calls.
