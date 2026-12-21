using UnityEngine;
using UnityEngine.InputSystem.XR;
using WashingVR.Audio;
using WashingVR.ChartImport;
using WashingVR.Core;
using WashingVR.Rendering;
using WashingVR.Storage;
using WashingVR.UI;
using WashingVR.XR;

namespace WashingVR.Gameplay
{
    public sealed class PulseDirector : MonoBehaviour
    {
        [SerializeField] PlaySettings settings = new PlaySettings();
        readonly IHandInput[] hands = new IHandInput[2];
        PulsePlayback playback;
        PlayerControls controls;
        Camera head;
        OrbitView view;
        ArcadeBooth booth;
        const string LightsKey = "WashingVR.movingLights";
        const string ModeKey = "WashingVR.tapMode";
        TapMode mode;
        bool movingLights;
        float lightPhase;
        OrbitHud hud;
        SongClock song;
        TapNote[] chart;
        bool centered, adjusted;
        Vector3 origin;
        Quaternion facing;

        AudioClip importedClip;
        bool importFailed;

        AudioClip LoadTrack()
        {
            try
            {
                var local = LocalSong.Load(System.IO.Path.Combine(Application.persistentDataPath, "Import"));
                if (local != null)
                {
                    importedClip = AudioClip.Create("Local", local.Samples.Length / local.Channels,
                        local.Channels, local.Rate, false);
                    if (importedClip && importedClip.SetData(local.Samples, 0))
                    {
                        chart = local.Notes;
                        return importedClip;
                    }
                    throw new System.FormatException("Unable to create the local audio clip.");
                }
            }
            catch (System.Exception e) when (e is System.FormatException || e is System.IO.IOException ||
                e is System.UnauthorizedAccessException || e is System.ArgumentException)
            {
                Debug.LogWarning("Local import skipped. " + e.Message);
                importFailed = true;
            }
            chart = SimaiChart.Parse(Resources.Load<TextAsset>("WashingVR/PulseChart").text);
            return Resources.Load<AudioClip>("WashingVR/Pulse");
        }

        void Awake()
        {
            settings.Load();
            var clip = LoadTrack();
            song = new SongClock(gameObject.AddComponent<AudioSource>(), clip);
            playback = new PulsePlayback(chart, song.Duration, clip != importedClip);
            head = new GameObject("Viewer", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            head.tag = "MainCamera";
            head.transform.SetParent(transform, false);
            head.nearClipPlane = .04f;
            head.clearFlags = CameraClearFlags.SolidColor;
            head.backgroundColor = new Color32(5, 13, 27, 255);
            head.fieldOfView = 100;
            controls = new PlayerControls(head);
            controls.PreviewTap += (zone, time) => playback.Input.PreviewTap(zone, playback.Calibrated(song.AtInput(time)));
            playback.Input.Scored += (zone, judgment, hand) =>
            {
                view.Flash(zone, judgment);
                if (hand >= 0) hands[hand].Pulse();
            };
            for (int i = 0; i < 2; ++i)
            {
                int hand = i;
                hands[i] = new HandInput(i == 1);
                hands[i].TriggerChanged += (pressed, position, time) =>
                {
                    if (!playback.Active) return;
                    Vector3 p = ToBoard(position);
                    playback.Input.Trigger(hand, pressed, p.x, p.y, p.z, time, playback.Calibrated(song.AtInput(time)),
                        settings.radius, settings.sensitivity);
                };
                hands[i].Moved += (position, time) => Motion(hand, position, time);
            }
            var board = new GameObject("Orbit").transform;
            board.SetParent(transform, false);
            view = new OrbitView(board);
            booth = new ArcadeBooth(transform, board);
            hud = new OrbitHud(board, head, clip == importedClip, importFailed);
            mode = (TapMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, (int)TapMode.TriggerAndHit);
            hud.Mode(mode);
            movingLights = PlayerPrefs.GetInt(LightsKey, 1) != 0;
            hud.Lights(movingLights);
            Center();
        }

        void ClearFeedback()
        {
            view.ClearFeedback();
            foreach (var hand in hands) hand.StopPulse();
        }

        void Center()
        {
            song.Stop();
            playback.Stop();
            ClearFeedback();
            origin = head.transform.localPosition;
            facing = Quaternion.Euler(0, head.transform.localEulerAngles.y, 0);
            booth.Center(origin, facing);
            Place();
            hud.Ready(centered || hands[0].Tracked || hands[1].Tracked);
        }

        void Place()
        {
            var board = view.Root;
            board.localRotation = facing;
            board.localPosition = origin + facing * new Vector3(settings.horizontal, settings.height, settings.reach);
            hud.Scale(settings.radius);
            booth.Resize(settings.radius);
        }

        void Adjust()
        {
            Vector2 placement = controls.Placement;
            Vector2 scale = controls.Scale;
            if (placement.sqrMagnitude < .16f && scale.sqrMagnitude < .16f) return;
            float dt = Time.unscaledDeltaTime;
            settings.height = Mathf.Clamp(settings.height + placement.y * dt * .25f, -.55f, .2f);
            settings.reach = Mathf.Clamp(settings.reach + placement.x * dt * .18f, .32f, .8f);
            settings.radius = Mathf.Clamp(settings.radius + scale.x * dt * .1f, .18f, .4f);
            settings.approachSeconds = Mathf.Clamp(settings.approachSeconds - scale.y * dt, .45f, 2.4f);
            adjusted = true;
            Place();
        }

        void Begin()
        {
            if (adjusted)
            {
                settings.Save();
                adjusted = false;
            }
            ClearFeedback();
            if (!song.TryStart())
            {
                playback.Stop();
                hud.AudioUnavailable();
                return;
            }
            playback.Begin(settings.perfectMs * .001, settings.goodMs * .001, settings.latencyMs * .001, mode);
            hud.Begin();
        }

        Vector3 ToBoard(Vector3 localPose) =>
            Quaternion.Inverse(facing) * (localPose - view.Root.localPosition);

        void Motion(int hand, Vector3 position, double eventTime)
        {
            if (!playback.Active) return;
            Vector3 p = ToBoard(position);
            playback.Input.Motion(hand, p.x, p.y, p.z, eventTime, playback.Calibrated(song.AtInput(eventTime)),
                settings.radius, settings.sensitivity);
        }

        void DrawNotes(double now)
        {
            var session = playback.Input.Session;
            for (int i = playback.FirstPending; i < chart.Length; ++i)
            {
                double remaining = chart[i].Seconds - now;
                if (remaining > settings.approachSeconds) break;
                if (session.GetJudgment(i) != Judgment.Pending) continue;
                float progress = Mathf.Clamp01(1 - (float)remaining / settings.approachSeconds);
                view.Note(chart[i].Zone, settings.radius, progress);
            }
        }

        void LateUpdate()
        {
            if (!centered && UnityEngine.InputSystem.InputSystem.GetDevice<XRHMD>() is XRHMD headset &&
                headset.isTracked.isPressed)
            {
                centered = true;
                Center();
            }
            if (controls.Center) Center();
            else if (controls.Start) Begin();
            else if (!playback.Active) Adjust();

            if (!playback.Active && controls.NextMode)
            {
                mode = (TapMode)(((int)mode + 1) % 3);
                PlayerPrefs.SetInt(ModeKey, (int)mode);
                PlayerPrefs.Save();
                hud.Mode(mode);
            }

            if (controls.ToggleLights)
            {
                movingLights = !movingLights;
                PlayerPrefs.SetInt(LightsKey, movingLights ? 1 : 0);
                PlayerPrefs.Save();
                hud.Lights(movingLights);
            }

            // Resolve input before building the mesh so flashes and HUD share this frame.
            double now = playback.Active ? song.Seconds : 0;
            // One sweep per four beats of Pulse. Local tracks have no fixed tempo.
            if (movingLights)
                lightPhase = playback.Active && !importedClip && now >= 0
                    ? (float)(now * .5 % 1)
                    : Mathf.Repeat(lightPhase + Time.unscaledDeltaTime * .24f, 1);
            booth.Lights(movingLights, lightPhase);
            if (playback.Active)
            {
                var results = playback.Advance(now);
                if (results != null) hud.Results(results);
                else hud.Update(playback.Input.Session, now, playback.BeatsLeft);
            }
            view.Begin(settings.radius);
            if (playback.Active) DrawNotes(now);
            for (int hand = 0; hand < 2; ++hand)
            {
                if (hands[hand].Tracked) view.Hand(hand, ToBoard(hands[hand].Position), mode == TapMode.Trigger);
                else playback.Input.LostTracking(hand);
            }
            view.Submit();
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || view == null) return;
            centered = false;
            Center();
        }

        void OnDisable()
        {
            if (view != null) Center();
        }

        void OnDestroy()
        {
            foreach (var hand in hands) hand?.Dispose();
            controls?.Dispose();
            view?.Dispose();
            booth?.Dispose();
            if (importedClip) Destroy(importedClip);
        }
    }
}
