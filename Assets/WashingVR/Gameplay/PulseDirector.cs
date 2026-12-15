using System.Collections.Generic;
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
        readonly ZoneCrossing[] crossing = new ZoneCrossing[2];
        readonly List<(int zone, double time, int hand)> pending = new List<(int, double, int)>(16);
        PlayerControls controls;
        Camera head;
        OrbitView view;
        OrbitHud hud;
        SongClock song;
        TapNote[] chart;
        TapSession session;
        int first;
        bool centered, adjusted;
        Vector3 origin;
        Quaternion facing;
        double Offset => settings.latencyMs * .001;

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
            head = new GameObject("Viewer", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            head.tag = "MainCamera";
            head.transform.SetParent(transform, false);
            head.nearClipPlane = .04f;
            head.clearFlags = CameraClearFlags.SolidColor;
            head.backgroundColor = new Color32(5, 13, 27, 255);
            head.fieldOfView = 100;
            controls = new PlayerControls(head);
            controls.PreviewTap += (zone, time) => Queue(zone, time, -1);
            for (int i = 0; i < 2; ++i)
            {
                int hand = i;
                hands[i] = new HandInput(i == 1);
                hands[i].Moved += (position, time) => Motion(hand, position, time);
            }
            var board = new GameObject("Orbit").transform;
            board.SetParent(transform, false);
            view = new OrbitView(board);
            hud = new OrbitHud(board, head, clip == importedClip, importFailed);
            Center();
        }

        void Center()
        {
            song.Stop();
            session = null;
            pending.Clear();
            crossing[0] = crossing[1] = default;
            origin = head.transform.localPosition;
            facing = Quaternion.Euler(0, head.transform.localEulerAngles.y, 0);
            Place();
            hud.Ready();
        }

        void Place()
        {
            var board = view.Root;
            board.localRotation = facing;
            board.localPosition = origin + facing * new Vector3(settings.horizontal, settings.height, settings.reach);
            hud.Scale(settings.radius);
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
            first = 0;
            crossing[0] = crossing[1] = default;
            pending.Clear();
            session = new TapSession(chart, settings.perfectMs * .001, settings.goodMs * .001);
            hud.Begin();
            song.Start();
        }

        Vector3 ToBoard(Vector3 localPose) =>
            Quaternion.Inverse(facing) * (localPose - view.Root.localPosition);

        void Motion(int hand, Vector3 position, double eventTime)
        {
            if (session == null) return;
            Vector3 p = ToBoard(position);
            int zone = crossing[hand].Sample(p.x, p.y, p.z, eventTime,
                settings.radius, settings.sensitivity, out double crossed);
            if (zone >= 0) Queue(zone, crossed, hand);
        }

        void Queue(int zone, double eventTime, int hand)
        {
            if (session == null) return;
            // Interpolation can reverse delivery order between controllers.
            double time = song.AtInput(eventTime) - Offset;
            int index = pending.Count;
            while (index > 0 && pending[index - 1].time > time) --index;
            pending.Insert(index, (zone, time, hand));
        }

        void Play()
        {
            double now = song.Seconds;
            double calibrated = now - Offset;
            int consumed = 0;
            // Hold one typical sample interval for the other hand. Expiry
            // trails the longest valid swept contact by the full 80 ms.
            while (consumed < pending.Count && pending[consumed].time <= calibrated - .014)
            {
                var hit = pending[consumed++];
                int index = session.Hit(hit.zone, hit.time);
                if (index < 0) continue;
                view.Flash(hit.zone, session.GetJudgment(index));
                if (hit.hand >= 0) hands[hit.hand].Pulse();
            }
            pending.RemoveRange(0, consumed);
            session.Advance(calibrated - .08);
            hud.Update(session);
            while (first < chart.Length && session.GetJudgment(first) != Judgment.Pending)
                ++first;
            for (int i = first; i < chart.Length; ++i)
            {
                double remaining = chart[i].Seconds - now;
                if (remaining > settings.approachSeconds) break;
                if (session.GetJudgment(i) != Judgment.Pending) continue;
                float progress = Mathf.Clamp01(1 - (float)remaining / settings.approachSeconds);
                view.Note(chart[i].Zone, settings.radius, progress);
            }
            if (now >= song.Duration && session.Complete)
            {
                hud.Results(session);
                session = null;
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
            else if (session == null)
            {
                Adjust();
                if (controls.Start) Begin();
            }

            view.Begin(settings.radius);
            if (session != null) Play();
            for (int hand = 0; hand < 2; ++hand)
            {
                if (hands[hand].Tracked) view.Hand(hand, ToBoard(hands[hand].Position));
                else crossing[hand] = default;
            }
            view.Submit();
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || view == null) return;
            centered = false;
            Center();
        }

        void OnDestroy()
        {
            foreach (var hand in hands) hand?.Dispose();
            controls?.Dispose();
            view?.Dispose();
            if (importedClip) Destroy(importedClip);
        }
    }
}
