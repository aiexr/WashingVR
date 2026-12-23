#nullable enable
using System;
using System.Numerics;
using System.Collections.Generic;
using WashingVR.Core;

namespace WashingVR.Gameplay
{
    public enum TapMode { Hit, Trigger, TriggerOrHit }

    public sealed partial class StrikeInput
    {
        public GestureVelocity Velocity(int hand) => surfaces[hand].Active
            ? surfaces[hand].Velocity : ModeFor(hand) == TapMode.Trigger || held[hand]
                ? projection[hand].Velocity : crossing[hand].Velocity;
        readonly Vector2[] positions = new Vector2[3];
        readonly Contact[] contacts = new Contact[3];
        bool mouseDown, suppressPointer;
        readonly bool[] held = new bool[2];
        readonly ZoneCrossing[] projection = new ZoneCrossing[3];
        public float TapDistance { get; set; }
        float Depth(int hand, float z) => fingertips[hand] ? z : Math.Min(z + TapDistance, Math.Max(z, .15f));
        public TapMode Mode { get; private set; }
        readonly ZoneCrossing[] crossing = new ZoneCrossing[2];
        readonly List<(int zone, double time, int hand, int controller)> pending = new List<(int, double, int, int)>(16);
        public bool Paused { get; private set; }
        public TapSession? Session { get; private set; }
        readonly bool[] fingertips = new bool[2];
        TapMode ModeFor(int hand) => fingertips[hand] ? TapMode.Hit : Mode;

        // A tracked finger always touches the glass directly. Preserve the
        // controller binding and never interpolate across an input source switch.
        public void SetFingertip(int hand, bool active)
        {
            if (fingertips[hand] == active) return;
            LostTracking(hand);
            fingertips[hand] = active;
        }

        public void Reset(TapSession? session, TapMode mode = TapMode.Hit)
        {
            Paused = false;
            Session = session;
            Mode = mode;
            ClearContacts();
            pending.Clear();
        }

        public void Pause()
        {
            if (Session == null) return;
            Paused = true;
            ClearContacts();
        }

        void ClearContacts()
        {
            LostTracking(0);
            LostTracking(1);
            contacts[2] = default;
            projection[2] = default;
            mouseDown = suppressPointer = false;
        }

        public void Resume(bool pointerHeld)
        {
            // Keep pre-pause strikes in the reorder queue. Suppress the menu click.
            Paused = false;
            mouseDown = pointerHeld;
            suppressPointer = pointerHeld && !Tracing(2);
        }

        bool Tracing(int hand)
        {
            if (Session == null) return false;
            if (Session.Tracing(hand)) return true;
            foreach (var hit in pending)
                if (hit.hand == hand) return true;
            return false;
        }

        public void RestoreHand(int hand, bool finger, bool pressed, float x, float y, float z,
            double time, float radius, float sensitivity, double seconds)
        {
            if (Session == null) return;
            SetFingertip(hand, finger);
            var mode = ModeFor(hand);
            z = Depth(hand, z);
            if (!Tracing(hand))
            {
                if (mode != TapMode.Trigger)
                    crossing[hand].Sample(x, y, z, time, radius, sensitivity, out _, Session.InCountIn(seconds), finger);
                return;
            }
            if (mode != TapMode.Trigger)
                crossing[hand].ResumeContact(x, y, z, time, radius, sensitivity, finger);
            held[hand] = pressed && mode != TapMode.Hit;
            if (held[hand]) projection[hand].ResumeContact(x, y, 0, time, radius, sensitivity);
            if (Down(hand)) contacts[hand].Seed(positions[hand] = new Vector2(x, y) / radius, seconds);
        }

        public void LostTracking(int hand)
        {
            surfaces[hand].Clear();
            fingertips[hand] = false;
            crossing[hand] = projection[hand] = default;
            contacts[hand] = default;
            held[hand] = false;
        }

        public void Trigger(int hand, bool pressed, float x, float y, float z, double eventTime, double songSeconds,
            float radius, float sensitivity)
        {
            if (Paused || Session == null || ModeFor(hand) == TapMode.Hit || held[hand] == pressed) return;
            held[hand] = pressed;
            if (!pressed)
            {
                projection[hand].Release(x, y, z, eventTime);
                if (!crossing[hand].Touching) contacts[hand] = default;
                return;
            }
            // Switching from contact to projection continues the same stroke.
            if (crossing[hand].Touching)
                projection[hand].ResumeContact(x, y, 0, eventTime, radius, sensitivity);
            else
            {
                projection[hand] = default;
                Project(hand, x, y, z, eventTime, songSeconds, radius, sensitivity);
            }
        }

        void Project(int hand, float x, float y, float z, double time, double seconds, float radius, float sensitivity)
        {
            int lane = projection[hand].Project(x, y, z, time, radius, sensitivity);
            SampleContact(hand, new Vector2(x, y) / radius, seconds, lane, seconds);
        }

        public void Motion(int hand, float x, float y, float z, double eventTime, double songSeconds,
            float radius, float sensitivity)
        {
            if (Paused || Session == null) return;
            int lane = -1;
            double crossed = eventTime;
            if (ModeFor(hand) != TapMode.Trigger)
            {
                // Reacquire a held finger after brief occlusion without creating a new strike.
                if (fingertips[hand] && Session.Tracing(hand) && !crossing[hand].Touching &&
                    z >= -.028f && z <= .18f)
                {
                    crossing[hand].ResumeContact(x, y, z, eventTime, radius, sensitivity, true);
                    contacts[hand].Seed(positions[hand] = new Vector2(x, y) / radius, songSeconds);
                    return;
                }
                lane = crossing[hand].Sample(x, y, Depth(hand, z), eventTime, radius, sensitivity,
                    out crossed, Session.InCountIn(songSeconds), fingertips[hand]);
            }
            if (held[hand]) Project(hand, x, y, z, eventTime, songSeconds, radius, sensitivity);
            else if (crossing[hand].Touching)
                SampleContact(hand, new Vector2(x, y) / radius, songSeconds, lane, songSeconds - (eventTime - crossed));
            else
            {
                contacts[hand] = default;
                if (lane >= 0) Queue(lane, songSeconds - (eventTime - crossed), hand);
            }
        }

        bool Down(int hand) => hand == 2 ? mouseDown && !suppressPointer : held[hand] || crossing[hand].Touching;

        public int ButtonsDown
        {
            get
            {
                int mask = surfaces[0].Buttons | surfaces[1].Buttons;
                for (int hand = 0; hand < positions.Length; ++hand)
                {
                    if (!Down(hand)) continue;
                    int zone = CabinetSize.ButtonZone(positions[hand]);
                    if (zone >= 0) mask |= 1 << zone;
                }
                return mask;
            }
        }

        public void Pointer(float x, float y, bool down, double time)
        {
            if (Paused || Session == null) return;
            if (!down) suppressPointer = false;
            if (suppressPointer) return;
            bool resume = mouseDown && !contacts[2].Active;
            mouseDown = down;
            if (!down)
            {
                contacts[2] = default;
                projection[2] = default;
                return;
            }
            const float radius = CabinetSize.DotRadius;
            if (resume)
            {
                projection[2].ResumeContact(x * radius, y * radius, 0, time, radius, 1);
                contacts[2].Seed(positions[2] = new Vector2(x, y), time);
            }
            else Project(2, x * radius, y * radius, 0, time, time, radius, 1);
        }

        public void PreviewTap(int zone, double songSeconds) => Queue(zone, songSeconds, -1);

        void Queue(int zone, double time, int hand)
        {
            if (Paused || Session == null || Session.InCountIn(time)) return;
            // Interpolation can reverse delivery order between controllers.
            int index = pending.Count;
            while (index > 0 && pending[index - 1].time > time) --index;
            // Keep the original feedback destination through the input reorder window.
            int controller = (uint)hand < 2 && !fingertips[hand] ? hand : -1;
            pending.Insert(index, (zone, time, hand, controller));
        }

        public void Advance(double calibrated)
        {
            if (Paused || Session == null) return;
            int consumed = 0;
            // Hold one typical sample interval for the other hand. Expiry
            // trails the longest valid swept contact by the full 80 ms.
            while (consumed < pending.Count && pending[consumed].time <= calibrated - .014)
            {
                var hit = pending[consumed++];
                Session.Hit(hit.zone, hit.time, hit.hand, hit.controller, (uint)hit.hand < 2 && hit.controller < 0);
            }
            pending.RemoveRange(0, consumed);
            for (int hand = 0; hand < positions.Length; ++hand)
            {
                if (hand < 2 && surfaces[hand].Active)
                    surfaces[hand].Follow(Session, hand, calibrated);
                else
                    Session.Follow(hand, positions[hand], Down(hand), calibrated,
                        hand < 2 && fingertips[hand] ? crossing[hand].ContactZone : -1);
            }
            Session.Advance(calibrated - .08);
        }
    }
}
