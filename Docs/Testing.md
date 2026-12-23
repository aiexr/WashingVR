# Testing WashingVR

Run commands from the repository root. Use .NET SDK 10 and Python 3. The desktop import tests also need FFmpeg.

## Shared gameplay and tools

```sh
dotnet restore Tools/Checks/Checks.csproj --locked-mode
dotnet run --no-restore --project Tools/Checks -- --workers=0 --noresult
python3 -m unittest discover -s Tools -p 'test_*.py'
```

The .NET suite covers chart parsing, input timing, scoring and the bundled songs. The Python tests use temporary files and simulated install and upload commands.

## Quest without a headset

[Build the APK](Playing.md#meta-quest) first. The test host reads the generated fonts and songs from `Quest/build/assets`.

```sh
dotnet run --project Quest/Tests
c++ -std=c++17 Quest/Tests/Mixer.cpp -o Quest/build/mixer-test
Quest/build/mixer-test
c++ -std=c++17 Quest/Tests/Gloves.cpp Quest/src/Gloves.cpp -o Quest/build/gloves-test
Quest/build/gloves-test
```

The host simulates tracking and audio. It checks a complete *Pulse* run, menu input, library scans, haptic requests and saved settings. The C++ tests cover the mixer and glove mesh.

## On a headset

Record the build, headset model, runtime and active refresh rate. Include a song, difficulty and timestamp for any missed input.

| Check | What to try |
| --- | --- |
| Placement | Recenter, then change reach and height. The cabinet should move independently of the room. Check both eyes at each reach limit. |
| Song select | Reverse direction while browsing. Cover, title and preview should settle on the same song. Change difficulty without restarting the preview. Reopen the game and check the folder, favorite and chart. |
| Controllers | Play *Pulse* in all three hit modes. Try every dot and bezel button. Moving from a button to its dot should register once. Check vibration on both hands and stronger feedback on breaks. |
| Hand tracking | Set the controllers down. Check one selection per tap, no menu cursors and no vibration. Roll across fingers during a slide. Lose tracking and return at the glass. A new strike should require withdrawal. |
| Holds and slides | Play *Drift*. Release early, leave a path and try a center hold. Check the grade and combo after each. |
| Pause | Pause during count-in, a hold and a slide. Menu input must not score. Resume and check audio sync. Neither grip should restart a song. |
| Speed | Save an override for *Pulse* and a global speed on *Drift*. Relaunch and compare *Pulse* with *Redline*. Clear the override and retry. |
| Practice | Scrub near the end. Check preview, retry and sync at 50%, 100% and 150%. Confirm the normal best score stays unchanged. |
| Display | Hide score, combo and judgments separately. Switch the lights to steady. Check the drum, mascot and lamps stop moving while hit effects still work. Relaunch and check saved choices. |
| Updates | Install over a prior build signed with the same key. Verify a known song, score, binding, favorite and setting survived. |

## Unity editor

Set `UNITY` to the Unity executable. Batch mode skips automatic setup, so configure the project before running Edit Mode tests.

```sh
"$UNITY" -batchmode -quit -projectPath "$PWD" -executeMethod WashingVR.Editor.ProjectSetup.Configure -logFile -
"$UNITY" -batchmode -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD/TestResult.xml" -logFile -
```

Read the setup log and `TestResult.xml`. For changes to [ProjectSetup](../Assets/WashingVR/Editor/ProjectSetup.cs), use a disposable project copy.

- **Clean import** — Check URP uses 4× MSAA, HDR off and SRP Batcher on. Verify single-pass instanced OpenXR with Touch on both targets and Index and Vive on Standalone. The legacy Unity Android profile uses ARM64, IL2CPP, Vulkan and Quest hand tracking.
- **Partial setup** — Disable one loader or controller profile and reopen. Only the missing configuration should change. Remove the generated pipeline and check that setup reuses the existing renderer.
- **Conflicting assets** — Test incompatible pipeline, renderer and provider assets separately. Setup should identify the conflict and preserve the original files. A missing or invalid renderer reference should also stop setup.
- **Recovery** — Repair the renderer list or move the conflicting test asset. Run **WashingVR → Configure project** twice and reopen. Check asset IDs, renderer settings and loader counts for unintended changes.
