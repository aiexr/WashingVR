# Architecture

The Quest app starts in `Quest/Host/Android.cs`. Its render thread calls the C++ OpenXR host in `Quest/src/Android.cpp` to begin a frame and read both hands. It advances the shared C# game loop, streams a single playfield mesh with HUD glyphs and submits both eye views. The room and cabinet use static meshes. `Quest/Shared.projitems` selects the shared sources and `WASHING_QUEST` selects the Android adapters. The desktop player enters through Unity's Pulse scene. Both hosts use `Gameplay/PulseDirector.cs`. Paths below are relative to `Assets/WashingVR` unless marked otherwise.

| Area | Responsibility |
| --- | --- |
| Core | Immutable tap data, ordered input, judgment state, combo and integer score |
| ChartImport | Discover local tracks and adapt Simai and osu! charts to board coordinates and timestamps |
| Gameplay | Session lifecycle, sorted controller events, visible note range and hit dispatch |
| Gameplay/Detection | Swept contacts, projected clicks, slides and per-hand velocity |
| XR | Native OpenXR actions, joints and haptics on Quest, Unity Input System on desktop |
| Rendering | Dynamic ring, two static booth meshes and separate stereo shaders for scenery and gameplay |
| Audio | Schedule the song and convert input timestamps into song time |
| UI | Song carousel, practice controls, tutorial, control bindings, score and results |
| Storage | Quest stores scores, preferences and bindings in an atomically replaced private player.json. Desktop uses PlayerPrefs |
| Tests | Shared NUnit cases for the Unity test runner and portable command-line runner |

## Time and input

On Quest, the AAudio callback counts output frames and interpolates PCM at the selected speed. A generation number keeps old preview callbacks from changing the clock after a seek. The desktop implementation of `AudioSource.PlayScheduled` uses an absolute start on `AudioSettings.dspTime`. Song time is the current DSP clock minus that start. A controller sample carries its Input System timestamp. The clock subtracts sample age and the selected latency offset. Negative times are valid during count-in.

Practice seeks the audio source by sample and sets its pitch. The song clock still measures elapsed DSP seconds. At the start of a run, playback skips notes whose heads precede the selected position and divides remaining offsets, holds, slider delays and travel times by the speed multiplier. Input timestamps, tracking velocity, latency and hit windows stay in real time. Practice results bypass the personal best store.

The board stays fixed in tracking space until recentered. Zone 0 is centered 22.5° clockwise from the top. The eight targets and gesture detector use the same 45° sectors. For a physical tap each hand must withdraw behind the board before a forward crossing can register. Placement and retry clear both hands and queued strikes. A hand pulled back during count-in can strike across the opening edge in one continuous sweep. Inside the withdrawal threshold, a hand can keep braking smoothly through contact. A stop, reversal or sudden drop to half the expected forward speed or less requires a fresh withdrawal. Prior braking can explain a slowdown only if the hand is still predicted to move forward at the end of the current sample interval. This check applies only to gestures armed during count-in. The first good window is inclusive at the interpolated crossing time. The intersection between successive positions gives both the strike point and its interpolated timestamp. Long sampling gaps, lost tracking, large position jumps and off-ring crossings invalidate the gesture.

Contact can start inside the ring and continue as a slide from 12 mm in front of the board to 75 mm behind it. A held trigger in Trigger mode projects the controller’s board-local X and Y onto the ring at any depth. Trigger + hit uses physical contact and the same hand’s trigger. A 4° margin at sector seams suppresses repeat hits from jitter. Mode changes are limited to the lobby and results.

`StrikeInput.Velocity(hand)` exposes initial and final board-local velocity vectors in metres per second. Two poses give a segment mean. A third pose allows endpoint estimates from the acceleration between segment midpoints. Trigger mode measures actual controller motion before projection. Velocity does not change the timing windows or score.

Pending strikes are ordered by timestamp across hands. An input consumes at most one pending note within the good window in its zone. The closest timestamp wins, with earlier chart order breaking ties. The session rounds comparisons to integer microseconds. The default perfect and good windows are inclusive at 45 and 110 ms. A miss breaks the chain. A perfect earns the full note weight and a good earns 60%. Breaks weigh five units and every other note weighs one. The score is the earned fraction of the total weight, scaled to 1,000,000 and rounded down. Timing rows use the same weights for percentage losses. Combo and judgment counts advance once per note. Charts containing breaks use a separate best-score key to keep older unweighted records intact.

The session never reads a render clock. Input is processed before expiring old notes, with a delay budget for swept samples. A timestamp older than the session watermark cannot change a past decision. Replay tests check identical event streams at multiple presentation rates. Device timestamp jitter and real motion sampling still need measurement.

## Design choices

- Core, Detection, ChartImport and the parser have engine-free assembly boundaries. The .NET host compiles their source against .NET Standard 2.1 and C# 9. Unity-specific code stays in the scene host and editor.
- SimaiSharp is pinned as source with its notice to allow offline chart conversion. The adapter rejects unsupported syntax and duplicate chord zones before creating a session. The first slice caps input size at 131,072 characters and note times at one hour.
- The renderer reuses a single dynamic mesh and preallocated lists across frames. There is no per-note GameObject lifecycle. Only the visible portion of the sorted chart is submitted.
- Recenter aligns the booth to the viewer in tracking space. Reach and height changes move the cabinet with the ring, leaving the room stationary. The cabinet glass is recessed behind the input plane. The room and cabinet share one depth-writing material. The booth shader uses smooth bevel normals, cel shading, per-eye reflections and a separate phase for the washer drums and blinking mascot. Steady lighting stops these animations. Gameplay feedback uses a separate material. The mode and lighting preferences are stored separately from placement.
- Desktop project setup creates package-owned URP and OpenXR assets through editor APIs. After first import, review the generated settings, package lock and resolved license files together. Test both platform profiles in a clean checkout.
- The desktop importer converts supported audio with a separately installed FFmpeg. It looks up files within the input set and writes fixed filenames to a new song folder. The player validates chart syntax, PCM layout and all note end times before scheduling one selected local track.
- The same normalized paths drive the slider mesh and contact test. Travel begins one beat after the recorded head hit. A trace tolerates a contact gap of 80 ms. A hold ends on the chart clock. One note earns one judgment, including each member of a pair.
- Details split each successful timing band at its midpoint. With default windows, Critical ends at 22.5 ms, Perfect at 45 ms, Great at 77.5 ms and Good at 110 ms. SSS requires 100%, SS 98%, S 95%, A 90%, B 80% and C 70%. Lower scores earn D. Best scores are local to the chart and its location.

## Verification still needed

Measure frame time and allocations during a full run at each target refresh rate. At 90 Hz the total frame budget is about 11.1 ms. Check stereo visibility, reach for seated and standing users, two-hand chords, haptics, pause and tracking recovery, calibrated late and early strikes, and completion on both targets.
