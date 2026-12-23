#if !WASHING_QUEST
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using WashingVR.Audio;
using WashingVR.XR;
#else
using WashingVR.Quest;
#endif
using WashingVR.ChartImport;
using WashingVR.Core;
using WashingVR.Rendering;
using WashingVR.Storage;
using WashingVR.UI;

namespace WashingVR.Gameplay
{
#if !WASHING_QUEST
    public sealed class PulseDirector : MonoBehaviour
    {
        [SerializeField] PlaySettings settings = new PlaySettings();
        readonly IHandInput[] hands = new IHandInput[2];
#else
    public sealed partial class PulseDirector
    {
        readonly PlaySettings settings = new PlaySettings();
        readonly HandInput[] hands = { new HandInput(0), new HandInput(1) };
#endif
        // Menu taps target the raised label plane. A held finger selects only
        // once, even if a new page opens under it or tracking briefly drops.
        struct MenuTouch
        {
            public bool Touching;
            bool armed;
            double entered;
            public bool Sample(float depth, double now)
            {
                if (depth < -.035f)
                {
                    Touching = false;
                    armed = true;
                }
                if (!armed || depth < -.020f) return false;
                if (!Touching) entered = now;
                Touching = true;
                return now - entered < .10;
            }
            public void Consume() => armed = false;
        }
        readonly MenuTouch[] menuTouches = new MenuTouch[2];
        readonly bool[] pressedGlass = new bool[2];
        readonly System.Numerics.Vector4[][] joints =
        {
            new System.Numerics.Vector4[StrikeInput.JointCount],
            new System.Numerics.Vector4[StrikeInput.JointCount]
        };
        readonly Vector3[] leadingPad = new Vector3[2];
        PulsePlayback playback;
        PlayerControls controls;
#if !WASHING_QUEST
        Camera head;
#endif
        OrbitView view;
        ArcadeBooth booth;
        const string LightsKey = "WashingVR.movingLights";
        const string ModeKey = "WashingVR.tapMode";
        TapMode mode;
        bool movingLights;
        float lightPhase;
        OrbitHud hud;
        SongClock song;
        int scrubber = -1;
        int repeatHand = -1, browseStep;
        float browseAgain;
        bool previewPending, previewing;
        double nextPreview;
        bool centered, adjusted;
#if !WASHING_QUEST
        Vector3 origin;
        Quaternion facing;

        AudioSource source;
        AudioClip importedClip;
#endif
        SongEntry loaded;
        string bestKey, speedKey;
        float runApproach, resumeAt;

#if !WASHING_QUEST
        bool LoadTrack(SongEntry track)
        {
            if (track == loaded) return true;
            TapNote[] chart;
            AudioClip clip;
            string id;
            if (track.Local)
            {
                AudioClip candidate = null;
                try
                {
                    var local = LocalSong.Load(track.Folder);
                    if (local == null) return false;
                    candidate = AudioClip.Create("Local", local.Samples.Length / local.Channels,
                        local.Channels, local.Rate, false);
                    if (!candidate || !candidate.SetData(local.Samples, 0))
                        throw new System.FormatException("Unable to create local clip.");
                    clip = candidate;
                    chart = local.Notes;
                    id = track.Folder + "\n" + local.ChartBody;
                }
                catch (System.Exception e) when (e is System.FormatException || e is System.IO.IOException ||
                    e is System.UnauthorizedAccessException || e is System.ArgumentException)
                {
                    if (candidate) Destroy(candidate);
                    Debug.LogWarning("Unable to read chart.txt or audio.wav.");
                    return false;
                }
            }
            else
            {
                string path = "WashingVR/" + track.Title;
                string body = Resources.Load<TextAsset>(path + "Chart").text;
                chart = SimaiChart.Parse(body);
                clip = Resources.Load<AudioClip>(path);
                id = path + "\n" + body;
            }

            source.Stop();
            song = new SongClock(source, clip);
            if (importedClip) Destroy(importedClip);
            importedClip = track.Local ? clip : null;
            loaded = track;
            speedKey = "WashingVR.approach." + Hash128.Compute(id);
            // Keep existing records for unaffected charts. Break charts now use weighted scores.
            if (System.Array.Exists(chart, n => n.Kind == NoteKind.Break)) id += "\nbreak-weight-5";
            bestKey = "WashingVR.best." + Hash128.Compute(id);
            playback = new PulsePlayback(chart, song.Duration, !track.Local, track.Bpm);
            return true;
        }

        void Awake()
        {
            settings.Load();
            source = gameObject.AddComponent<AudioSource>();
            head = new GameObject("Viewer", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            head.tag = "MainCamera";
            head.transform.SetParent(transform, false);
            head.nearClipPlane = .04f;
            head.clearFlags = CameraClearFlags.SolidColor;
            head.backgroundColor = CabinetPalette.Charcoal;
            head.fieldOfView = 100;
            controls = new PlayerControls(head);
            controls.PreviewTap += (zone, time) => playback.Input.PreviewTap(zone, playback.Calibrated(song.AtInput(time)));
            for (int i = 0; i < 2; ++i)
            {
                int hand = i;
                hands[i] = new HandInput(i == 1);
                hands[i].BindTap(controls.Layout.Path(i == 0 ? ControlDevice.Left : ControlDevice.Right,
                    ControlLayout.HandTap));
                hands[i].TriggerChanged += (pressed, position, time) =>
                {
                    if (!playback.Playing) return;
                    Vector3 p = ToBoard(position);
                    playback.Input.Trigger(hand, pressed, p.x, p.y, p.z, time, playback.Calibrated(song.AtInput(time)),
                        CabinetSize.DotRadius, settings.sensitivity);
                };
                hands[i].Moved += (position, time) => Motion(hand, position, time);
            }
            var board = new GameObject("Orbit").transform;
            board.SetParent(transform, false);
            view = new OrbitView(board);
            booth = new ArcadeBooth(transform, board);
            var songs = SongEntry.Discover(System.IO.Path.Combine(Application.persistentDataPath, "Import"));
            hud = new OrbitHud(board, head, songs, controls.Layout, settings.display);
#else
        public PulseDirector()
        {
            settings.Load();
            controls = new PlayerControls(hands);
            view = new OrbitView();
            booth = new ArcadeBooth();
            var songs = SongEntry.Discover(Platform.Import);
            hud = new OrbitHud(songs, controls.Layout, settings.display);
            hud.ScanLibrary += ScanLibrary;
            ScanLibrary(false);
            centered = true;
#endif
            hud.DisplayChanged += settings.Save;
            hud.HeightChanged += meters =>
            {
                settings.height = meters;
                Place();
                settings.Save();
            };
            LoadTrack(songs[0]);
            hud.TapDistanceCm = settings.tapDistanceCm;
            hud.TapDistanceChanged += cm =>
            {
                settings.tapDistanceCm = cm;
                settings.Save();
            };
            hud.SetApproach(settings.approachSeconds);
            hud.ApproachChanged += seconds =>
            {
                settings.approachSeconds = seconds;
                settings.Save();
            };
            hud.Play += Begin;
            hud.Resume += PrepareResume;
            hud.SaveSpeed += SaveSpeed;
            hud.LeaveSong += LeaveSong;
            hud.OpenPractice += OpenPractice;
            hud.Preview += () => previewPending = true;
            hud.ChangeMode += NextMode;
            hud.ChangeLights += ToggleLights;
            hud.BindingsChanged += device => controls.SaveBindings(device, hands);
            mode = (TapMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, (int)TapMode.TriggerOrHit);
            movingLights = PlayerPrefs.GetInt(LightsKey, 1) != 0;
            hud.Settings(mode, movingLights);
            Center();
        }

        void ClearFeedback()
        {
            view.ClearFeedback();
            foreach (var hand in hands) hand.StopPulse();
        }

        void LeaveSong()
        {
            song.Stop();
            playback.Stop();
            ClearFeedback();
            hud.Ready(centered || hands[0].Tracked || hands[1].Tracked);
        }

        void Center()
        {
            LeaveSong();
#if !WASHING_QUEST
            origin = head.transform.localPosition;
            facing = Quaternion.Euler(0, head.transform.localEulerAngles.y, 0);
            booth.Center(origin, facing);
#else
            Platform.Center();
#endif
            Place();
        }

        void Place()
        {
            hud.SetHeight(settings.height);
#if !WASHING_QUEST
            var board = view.Root;
            board.localRotation = facing;
            board.localPosition = origin + facing * new Vector3(settings.horizontal, settings.height, settings.reach);
#else
            booth.State.board = new Vector3(settings.horizontal, settings.height, settings.reach);
#endif
        }

        void Adjust()
        {
            Vector2 placement = controls.Placement;
            float speed = controls.SpeedAxis;
            if (placement.sqrMagnitude < .16f && Mathf.Abs(speed) < .4f) return;
            float dt = Time.unscaledDeltaTime;
            settings.height = Mathf.Clamp(settings.height + placement.y * dt * .25f, PlaySettings.MinHeight, PlaySettings.MaxHeight);
            settings.reach = Mathf.Clamp(settings.reach + placement.x * dt * .18f, .32f, .8f);
            settings.approachSeconds = Mathf.Clamp(settings.approachSeconds - speed * dt, .45f, 2.4f);
            hud.SetApproach(settings.approachSeconds);
            adjusted = true;
            Place();
        }

        void OpenPractice()
        {
            StopBrowseAudio();
#if WASHING_QUEST
            if (StartLoading(true)) return;
#endif
            if (!LoadTrack(hud.Track)) { hud.AudioUnavailable("Import failed"); return; }
            nextPreview = 0;
            hud.Practice(playback.LastStart);
        }

        void SavePlacement()
        {
            if (adjusted)
            {
                settings.Save();
                adjusted = false;
            }
        }

        void Begin()
        {
            StopBrowseAudio();
            hud.SaveSelection(true);
#if WASHING_QUEST
            if (StartLoading(false)) return;
#endif
            SavePlacement();
            ClearFeedback();
            if (!LoadTrack(hud.Track))
            {
                hud.AudioUnavailable("Import failed");
                return;
            }
            if (!song.TryStart(hud.PracticeStart, hud.Speed))
            {
                playback.Stop();
                hud.AudioUnavailable("Audio unavailable");
                return;
            }
            runApproach = Mathf.Clamp(PlayerPrefs.GetFloat(speedKey, settings.approachSeconds), .45f, 2.4f);
            playback.Input.TapDistance = settings.tapDistanceCm * .01f;
            playback.Begin(settings.perfectMs * .001, settings.goodMs * .001, settings.latencyMs * .001, mode,
                hud.PracticeStart, hud.Speed);
            playback.Input.Session.Feedback += Feedback;
            hud.Begin();
        }

        void Pause()
        {
            song.Pause();
            playback.Input.Pause();
            ClearFeedback();
            hud.Pause(runApproach, PlayerPrefs.HasKey(speedKey));
        }

        void SaveSpeed(OrbitHud.SpeedChoice choice, float seconds)
        {
            if (choice == OrbitHud.SpeedChoice.Song) PlayerPrefs.SetFloat(speedKey, seconds);
            else PlayerPrefs.DeleteKey(speedKey);
            if (choice == OrbitHud.SpeedChoice.Global)
            {
                settings.approachSeconds = seconds;
                hud.SetApproach(seconds);
                settings.Save();
            }
            else PlayerPrefs.Save();
            runApproach = seconds;
            PrepareResume();
        }

        void PrepareResume()
        {
            // Show the frozen chart first so players can return to a hold or slide.
            hud.PrepareResume();
            resumeAt = Time.unscaledTime + 1;
        }

        void Resume()
        {
#if !WASHING_QUEST
            playback.Input.Resume(Mouse.current?.leftButton.isPressed == true);
#else
            playback.Input.Resume(false);
#endif
            for (int i = 0; i < hands.Length; i++)
            {
                var hand = hands[i];
                if (!hand.Tracked) continue;
                if (hand.Fingertip)
                {
                    playback.Input.HandMotion(i, joints[i], Time.realtimeSinceStartupAsDouble,
                        playback.Calibrated(song.Seconds), CabinetSize.DotRadius, settings.sensitivity);
                    continue;
                }
                var p = ToBoard(hand.Position);
                playback.Input.RestoreHand(i, false, hand.TapHeld, p.x, p.y, p.z,
                    Time.realtimeSinceStartupAsDouble, CabinetSize.DotRadius, settings.sensitivity, playback.Calibrated(song.Seconds));
            }
#if WASHING_QUEST
            if (!song.Resume())
            {
                LeaveSong();
                hud.AudioUnavailable("Audio unavailable");
                return;
            }
#else
            song.Resume();
#endif
            hud.ResumePlay();
        }

        void Feedback(TapNote note, float progress, Judgment result, int hand, bool paired)
        {
            var point = note.Point(progress);
            view.Flash(point, note.Kind, result, paired);
            if (result != Judgment.Pending) hud.Judge(point, playback.Input.Session);
            if ((uint)hand >= hands.Length || hands[hand].Fingertip) return;
            var pulse = HitPulse.For(note.Kind, result);
            if (pulse.amplitude > 0) hands[hand].Pulse(pulse.amplitude, pulse.duration);
        }

#if !WASHING_QUEST
        Vector3 ToBoard(Vector3 localPose) =>
            Quaternion.Inverse(facing) * (localPose - view.Root.localPosition);
#else
        Vector3 ToBoard(Vector3 position) => position - booth.State.board;
#endif
        void Motion(int hand, Vector3 position, double eventTime)
        {
            if (!playback.Playing) return;
            Vector3 p = ToBoard(position);
            playback.Input.Motion(hand, p.x, p.y, p.z, eventTime, playback.Calibrated(song.AtInput(eventTime)),
                CabinetSize.DotRadius, settings.sensitivity);
        }

        Vector3 Pointer(int hand) => hands[hand].Fingertip ? leadingPad[hand] : ToBoard(hands[hand].Position);

#if WASHING_QUEST
        // Use one intersection for the keyboard cursor and the key hit test.
        // Close to the glass, prioritize the physical finger or controller tip.
        bool KeyPointer(int hand, ref Vector3 point)
        {
            if (!hud.Searching || point.z >= -.05f || !hands[hand].KeyAim(booth.State.board, out var target))
                return false;
            point = target;
            return true;
        }
#endif

        // A menu gesture has one pointer even when several fingers arrive together.
        // Prefer contact on a button over a deeper joint in empty space.
        void SampleHand(int hand)
        {
            const float scale = 500 / CabinetSize.MenuRadius;
            bool menu = !playback.Playing && !hud.ChoosingPractice;
            bool onButton = false;
            float front = float.NegativeInfinity;
            leadingPad[hand] = new Vector3(0, 0, -1);
            for (int j = 0; j < StrikeInput.JointCount; ++j)
            {
                if (!hands[hand].TryJoint(j, out var position, out float radius))
                {
                    joints[hand][j] = default;
                    continue;
                }
                var p = ToBoard(position);
                radius = System.Math.Clamp(radius, ZoneCrossing.FingerPad, .025f);
                joints[hand][j] = new System.Numerics.Vector4(p.x, p.y, p.z, radius);
                if (p.x * p.x + p.y * p.y > CabinetSize.RimRadius * CabinetSize.RimRadius) continue;
                float depth = p.z + radius - ZoneCrossing.FingerPad;
                bool button = menu && depth >= -.020f && hud.Hit(p.x * scale, p.y * scale, hand: true) >= 0;
                if (button == onButton ? depth <= front : onButton) continue;
                onButton = button;
                front = depth;
                p.z = System.Math.Min(0, depth);
                leadingPad[hand] = p;
            }
        }

        void UpdateHands()
        {
            double time = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < hands.Length; i++)
            {
                var hand = hands[i];
#if !WASHING_QUEST
                hand.Poll();
#endif
                pressedGlass[i] = false;
                if (!hand.Fingertip || (playback.Active && !hud.Paused)) menuTouches[i] = default;
                if (!hand.Tracked)
                {
                    playback.Input.LostTracking(i);
                    continue;
                }
                if (hand.Fingertip) SampleHand(i);
                if (playback.Playing)
                {
                    if (hand.Fingertip)
                    {
                        playback.Input.HandMotion(i, joints[i], time, playback.Calibrated(song.AtInput(time)),
                            CabinetSize.DotRadius, settings.sensitivity);
                        continue;
                    }
                    playback.Input.SetFingertip(i, false);
#if WASHING_QUEST
                    Motion(i, hand.Position, time);
                    if (hand.TapChanged)
                    {
                        var p = ToBoard(hand.Position);
                        playback.Input.Trigger(i, hand.TapHeld, p.x, p.y, p.z, time, playback.Calibrated(song.Seconds),
                            CabinetSize.DotRadius, settings.sensitivity);
                    }
#endif
                }
                else if (hand.Fingertip && (!playback.Active || hud.Paused))
                {
                    pressedGlass[i] = menuTouches[i].Sample(leadingPad[i].z, time);
                }
            }
        }

        void DrawNotes(double now)
        {
            var chart = playback.Notes;
            var session = playback.Input.Session;
            double clock = playback.Calibrated(now);
            // Draw active routes underneath every incoming head, including overlapping pairs.
            for (int i = playback.FirstPending; i < chart.Length && chart[i].Seconds <= now + runApproach; ++i)
            {
                if (chart[i].Kind == NoteKind.Slide && session.Started(i) && session.GetJudgment(i) == Judgment.Pending)
                    view.SlideArrows(chart[i], CabinetSize.DotRadius, clock - session.StartTime(i), session.IsPaired(i), session.SlideProgress(i));
            }
            for (int i = playback.FirstPending; i < chart.Length; ++i)
            {
                double remaining = chart[i].Seconds - now;
                if (remaining > runApproach) break;
                if (session.GetJudgment(i) != Judgment.Pending) continue;
                float progress = Mathf.Clamp01(1 - (float)remaining / runApproach);
                var note = chart[i];
                bool paired = session.IsPaired(i);
                if (note.Kind == NoteKind.Tap) view.Note(note.Zone, CabinetSize.DotRadius, progress, paired);
                else
                {
                    // Slides are relative to contact. Holds finish at the chart's end time.
                    double start = note.Kind == NoteKind.Slide ? session.StartTime(i) : note.Seconds;
                    view.Special(note, CabinetSize.DotRadius, progress, session.Started(i), clock - start, paired, runApproach);
                }
            }
        }

        void NextMode()
        {
            mode = (TapMode)(((int)mode + 1) % 3);
            PlayerPrefs.SetInt(ModeKey, (int)mode);
            PlayerPrefs.Save();
            hud.Settings(mode, movingLights);
        }

        void ToggleLights()
        {
            movingLights = !movingLights;
            PlayerPrefs.SetInt(LightsKey, movingLights ? 1 : 0);
            PlayerPrefs.Save();
            hud.Settings(mode, movingLights);
        }

#if !WASHING_QUEST
        bool PointerPosition(Mouse mouse, out Vector3 p)
        {
            var ray = head.ScreenPointToRay(mouse.position.ReadValue());
            var board = view.Root;
            var plane = new Plane(board.forward, board.position - board.forward * .006f);
            if (plane.Raycast(ray, out float distance))
            {
                p = board.InverseTransformPoint(ray.GetPoint(distance));
                return true;
            }
            p = default;
            return false;
        }
#endif
        SongEntry browsing;
        double excerptAt;
        bool excerptPlaying;

        void StopBrowseAudio()
        {
#if WASHING_QUEST
            CancelFilePreview();
#endif
            if (excerptPlaying) song.Stop();
            excerptPlaying = false;
            browsing = null;
        }

        void BrowseAudio()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (browsing?.SongId != hud.Track.SongId)
            {
                StopBrowseAudio();
                browsing = hud.Track;
                excerptAt = now + .28; // Let the carousel settle before opening a file.
            }
            if (now < excerptAt) return;
#if WASHING_QUEST
            if (browsing.Local)
            {
                if (StartFilePreview(browsing)) excerptAt = double.PositiveInfinity;
                return;
            }
#endif
            excerptAt = double.PositiveInfinity;
            if (!LoadTrack(browsing)) return;
            double start = System.Math.Min(30, song.Duration * .3);
            excerptPlaying = song.Preview(start, 1, true);
            if (excerptPlaying) excerptAt = now + System.Math.Min(12, song.Duration - start);
        }

        // Limit restarts while dragging so each preview gets audible playback.
        // Always play the last requested position once the drag settles.
        void UpdatePreview()
        {
            bool browse = hud.Browsing;
#if WASHING_QUEST
            browse &= wasFocused;
#endif
            if (!browse && browsing != null) StopBrowseAudio();
            if (!hud.ChoosingPractice)
            {
                if (previewing && !playback.Active) song.Stop();
                previewPending = previewing = false;
                scrubber = -1;
                if (browse) BrowseAudio();
                return;
            }
            if (!previewPending || Time.realtimeSinceStartupAsDouble < nextPreview) return;
            previewPending = false;
            previewing = song.Preview(hud.PracticeStart, hud.Speed);
            if (!previewing) hud.AudioUnavailable("Audio unavailable");
            nextPreview = Time.realtimeSinceStartupAsDouble + .12;
        }

#if WASHING_QUEST
        bool MenuHeld(int hand) => hands[hand].Held(1);
        bool MenuPressed(int hand) => hands[hand].Pressed(1);
        string CaptureBinding() => controls.Capture(hud.Target);
#else
        bool MenuHeld(int hand) => PlayerControls.Held(hand, "triggerPressed");
        bool MenuPressed(int hand) => PlayerControls.Pressed(hand, "triggerPressed");
        string CaptureBinding() => PlayerControls.Capture(hud.Target);
#endif

        // Menu navigation remains available even after changing every song binding.
        // An assignment or a button click consumes the whole frame.
        bool MenuInput()
        {
#if !WASHING_QUEST
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !hud.Browsing && !hud.Paused)
            {
                hud.Back();
                return true;
            }
            if (!hud.Capturing && keyboard != null)
            {
                if (hud.ChoosingPractice)
                {
                    if (keyboard.leftArrowKey.wasPressedThisFrame) hud.Nudge(-1, 0);
                    if (keyboard.rightArrowKey.wasPressedThisFrame) hud.Nudge(1, 0);
                    if (keyboard.downArrowKey.wasPressedThisFrame) hud.Nudge(0, -5);
                    if (keyboard.upArrowKey.wasPressedThisFrame) hud.Nudge(0, 5);
                }
                if (hud.Browsing && keyboard.leftBracketKey.wasPressedThisFrame) { hud.ChangeDifficulty(-1); return true; }
                if (hud.Browsing && keyboard.rightBracketKey.wasPressedThisFrame) { hud.ChangeDifficulty(1); return true; }
                if (hud.Browsing && keyboard.pageUpKey.wasPressedThisFrame) { hud.Browse(-1); return true; }
                if (hud.Browsing && keyboard.pageDownKey.wasPressedThisFrame) { hud.Browse(1); return true; }
                if (!hud.Paused && keyboard.f1Key.wasPressedThisFrame) { hud.Tutorial(); return true; }
                if (!hud.Paused && keyboard.f2Key.wasPressedThisFrame) { hud.Controls(); return true; }
                if (keyboard.tabKey.wasPressedThisFrame) { hud.Tab(); return true; }
                if (keyboard.enterKey.wasPressedThisFrame) { hud.Confirm(); return true; }
            }
#endif
            const float scale = 500 / CabinetSize.MenuRadius;
#if !WASHING_QUEST
            var mouse = Mouse.current;
#endif
            if (hud.ChoosingPractice)
            {
                if (scrubber >= 0)
                {
#if !WASHING_QUEST
                    if (scrubber == 2)
                    {
                        if (mouse != null && mouse.leftButton.isPressed && PointerPosition(mouse, out var point))
                            return hud.Seek(point.x * scale, point.y * scale, true);
                    }
                    else
#endif
                    if (hands[scrubber].Tracked && (hands[scrubber].Fingertip
                        ? menuTouches[scrubber].Touching : MenuHeld(scrubber)))
                    {
                        var point = Pointer(scrubber);
                        return hud.Seek(point.x * scale, point.y * scale, true);
                    }
                    scrubber = -1;
                }
            }
            int hover = -1;
            for (int hand = 0; hand < 2; hand++)
            {
                bool repeating = repeatHand == hand;
                if (repeating) repeatHand = -1;
                if (!hands[hand].Tracked) continue;
                Vector3 p = Pointer(hand);
                bool touch = hands[hand].Fingertip;
                bool pressed = touch ? pressedGlass[hand] : MenuPressed(hand);
#if WASHING_QUEST
                if (KeyPointer(hand, ref p) && touch)
                {
                    touch = false;
                    pressed = hands[hand].Pinched;
                }
#endif
                if (touch && p.z <= -1) continue;
                if (hud.ChoosingPractice && pressed &&
                    hud.Seek(p.x * scale, p.y * scale, false))
                {
                    menuTouches[hand].Consume();
                    scrubber = hand;
                    return true;
                }
                int hit = hud.Hit(p.x * scale, p.y * scale, touch);
                if (hit < 0) continue;
                hover = hit;
                if (repeating && !pressed && hud.ArrowStep(hit) == browseStep &&
                    (hands[hand].Fingertip ? menuTouches[hand].Touching : MenuHeld(hand)))
                {
                    repeatHand = hand;
                    if (Time.unscaledTime >= browseAgain)
                    {
                        hud.Browse(browseStep);
                        browseAgain = Time.unscaledTime + .12f;
                        return true;
                    }
                }
                if (pressed)
                {
                    browseStep = hud.ArrowStep(hit);
                    repeatHand = browseStep == 0 ? -1 : hand;
                    browseAgain = Time.unscaledTime + .4f;
                    // Don't carry a simultaneous tap into the next menu.
                    for (int i = 0; i < hands.Length; ++i)
                        if (pressedGlass[i]) menuTouches[i].Consume();
                    hud.Select(hit);
                    hands[hand].Pulse(.18f, .014f);
                    return true;
                }
            }
#if !WASHING_QUEST
            if (mouse != null)
            {
                if (PointerPosition(mouse, out var p))
                {
                    int hit = hud.Hit(p.x * scale, p.y * scale);
                    if (mouse.leftButton.wasPressedThisFrame && hud.Seek(p.x * scale, p.y * scale, false))
                    {
                        scrubber = 2;
                        return true;
                    }
                    if (hit >= 0 && mouse.leftButton.wasPressedThisFrame)
                    {
                        hud.Select(hit);
                        return true;
                    }
                    if (mouse.delta.ReadValue().sqrMagnitude > 0) hud.Hover(hit);
                }
            }
#endif
#if WASHING_QUEST
            if (hud.Searching || hover >= 0) hud.Hover(hover);
#else
            if (hover >= 0) hud.Hover(hover);
#endif
            if (hud.Capturing)
            {
                hud.Capture(CaptureBinding(), Time.unscaledDeltaTime);
                return true;
            }
            if (hud.ChoosingPractice && controls.Start) { Begin(); return true; }
            return hud.InMenu;
        }

        void LateUpdate()
        {
#if !WASHING_QUEST
            if (!centered && !playback.Active && UnityEngine.InputSystem.InputSystem.GetDevice<XRHMD>() is XRHMD headset &&
                headset.isTracked.isPressed)
            {
                centered = true;
                Center();
            }
#endif
            UpdateHands();
            if (adjusted && (!hud.Browsing || (controls.Placement.sqrMagnitude < .16f && Mathf.Abs(controls.SpeedAxis) < .4f)))
                SavePlacement();
            if (playback.Active && controls.Pause)
            {
                if (hud.EditingOptions) hud.Back();
                else if (hud.Paused) PrepareResume();
                else Pause();
            }
            else if (playback.Input.Paused)
            {
                if (hud.Paused)
                {
                    hud.PauseAxis(controls.Placement.x);
                    MenuInput();
                }
                else if (Time.unscaledTime >= resumeAt) Resume();
            }
            else if (playback.Active || !MenuInput())
            {
                // Squeezing a grip while playing must never discard the run.
#if !WASHING_QUEST
                if (controls.KeyboardCenter) Center();
                else if (controls.KeyboardStart) Begin();
                else
#endif
                if (!playback.Active)
                {
                    if (controls.Center) Center();
                    else if (hud.Browsing && controls.Start) Begin();
                    else Adjust();
                }

                if (!playback.Active && controls.NextMode) NextMode();
                if (controls.ToggleLights) ToggleLights();
            }

            hud.SaveSelection(false);
            UpdatePreview();

            // Resolve input before building the mesh so flashes and HUD share this frame.
            double now = playback.Active ? song.Seconds : 0;
            // One sweep per four beats. Local tracks have no fixed tempo.
            if (movingLights)
                lightPhase = playback.Active && !loaded.Local && now >= 0
                    ? (float)(playback.SongPosition(now) * loaded.Bpm / 240 % 1)
                    : Mathf.Repeat(lightPhase + Time.unscaledDeltaTime * .24f, 1);
            booth.Lights(movingLights, lightPhase);
            if (playback.Playing)
            {
#if !WASHING_QUEST
                var mouse = Mouse.current;
                if (mouse != null && PointerPosition(mouse, out var p))
                    playback.Input.Pointer(p.x / CabinetSize.DotRadius, p.y / CabinetSize.DotRadius,
                        mouse.leftButton.isPressed, playback.Calibrated(now));
                else playback.Input.Pointer(0, 0, false, playback.Calibrated(now));
#endif
                var results = playback.Advance(now);
                if (results != null)
                {
                    int previous = hud.Practicing ? -1 : PlayerPrefs.GetInt(bestKey, -1);
                    if (!hud.Practicing && results.Score > previous)
                    {
                        PlayerPrefs.SetInt(bestKey, results.Score);
                        PlayerPrefs.Save();
                    }
                    hud.Results(results, previous);
                }
                else hud.Update(playback.Input.Session, now, playback.BeatsLeft);
            }
            booth.Buttons(playback.Playing ? playback.Input.ButtonsDown : 0);
            bool showChart = playback.Active && !hud.Paused;
            view.Begin(CabinetSize.DotRadius, showChart, hud.ShowDots, showChart ? playback.Input.GlassZones : 0);
            if (showChart) DrawNotes(now);
            else hud.DrawMenu(view, CabinetSize.DotRadius);
            for (int hand = 0; hand < 2; ++hand)
            {
                if (!hands[hand].Tracked) continue;
#if WASHING_QUEST
                if (hud.Searching)
                {
                    var point = Pointer(hand);
                    KeyPointer(hand, ref point);
                    if (point.z > -1 && point.x*point.x + point.y*point.y < CabinetSize.GlassRadius*CabinetSize.GlassRadius)
                        view.KeyCursor(hand, point);
                    continue;
                }
#endif
                if (!hands[hand].Fingertip)
                {
                    var tip = Pointer(hand);
                    // Show the remote target before the trigger is pulled.
                    bool remote = mode == TapMode.TriggerOrHit &&
                        (hands[hand].TapHeld || tip.z < -playback.Input.TapDistance - .05f);
                    view.Hand(hand, tip, !showChart || mode == TapMode.Trigger || remote);
                }
                else if (showChart && leadingPad[hand].z > -1)
                {
#if WASHING_QUEST
                    if (settings.display.handModel) continue;
#endif
                    view.Hand(hand, leadingPad[hand], false);
                }
            }
#if !WASHING_QUEST
            view.Submit();
#else
            view.Submit(hud);
#endif
        }

#if !WASHING_QUEST
        void OnApplicationPause(bool paused)
        {
            if (!paused || view == null) return;
            StopBrowseAudio();
            hud.SaveSelection(true);
            if (playback.Active)
            {
                if (!hud.Paused) Pause();
                return;
            }
            centered = false;
            Center();
        }

        void OnDisable()
        {
            if (view != null) { StopBrowseAudio(); hud.SaveSelection(true); Center(); }
        }

        void OnDestroy()
        {
            foreach (var hand in hands) hand?.Dispose();
            controls?.Dispose();
            view?.Dispose();
            booth?.Dispose();
            if (importedClip) Destroy(importedClip);
        }
#endif
    }
}
