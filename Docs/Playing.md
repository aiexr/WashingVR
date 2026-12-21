# Playing WashingVR

Start with the [Unity project](../README.md#play-from-source). The included scene is `Assets/WashingVR/Gameplay/Pulse.unity`. Both builds below are experimental. For each target, switch the active profile in **File → Build Profiles**, confirm Pulse is enabled, then open **Project Settings → XR Plug-in Management → Project Validation**. Resolve blocking issues before building. Use **WashingVR → Configure project** to repeat setup if needed. It changes rendering, Android and OpenXR settings.

## Meta Quest

Install Android Build Support with the SDK, NDK and OpenJDK for the project's editor version. Select Android, Meta Quest Support, ARM64, IL2CPP and Vulkan. Turn off **Build App Bundle** and **Split Application Binary** for a single APK. Build to `Builds/WashingVR.apk`.

For a local test, [enable developer mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/), connect by USB and accept the headset's debugging prompt. With [Android platform tools](https://developer.android.com/tools/releases/platform-tools) on your path, run these commands from the repository root.

```sh
adb devices
adb install -r Builds/WashingVR.apk
```

Check that one authorized headset appears as `device` before installing. Open WashingVR from **Unknown Sources** in the headset's app library. An update requires a compatible signing key. Back up local imports and settings before uninstalling a differently signed build.

## Windows PC VR

Use Windows x64 and the Mono backend. Build to `Builds/Windows/WashingVR.exe`. Copy the entire output folder to the Windows PC. Select the headset's active OpenXR runtime, connect the controllers, then launch `WashingVR.exe` beside `UnityPlayer.dll` and `WashingVR_Data`. Controller profiles are configured for Touch, Index and Vive. Hardware compatibility still needs testing.

## Local music

Create an `Import` directory under the player's persistent data folder. Use files you have permission to play. The usual locations are

- Windows — `%USERPROFILE%\AppData\LocalLow\WashingVR\WashingVR\Import`
- Quest — `Android/data/dev.washingvr.rhythm/files/Import` under shared storage

Add a UTF-8 `chart.txt` (up to 128 KiB) and `audio.wav` (16-bit little-endian PCM, mono or stereo, 8–48 kHz, up to 24 MiB). Time zero is the start of the audio. Leave room for the last note. The chart accepts a single Simai difficulty body with tempo, subdivisions, rests, taps and pairs. This example starts after one beat.

```text
(120){4},1,3/7,5,E
```

Restart the player. **LOCAL** means the files loaded. **Import failed** falls back to Pulse. Move both files out of the folder to return to Pulse.

In the scene Inspector, **Play Settings** controls sensitivity, horizontal offset, timing windows and latency. Positive latency subtracts milliseconds from input time. Saved placement settings override Inspector defaults. Approach speed changes the visual lead time.
