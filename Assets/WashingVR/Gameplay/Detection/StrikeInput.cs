#nullable enable
using System;
using System.Numerics;
using System.Collections.Generic;
using WashingVR.Core;

namespace WashingVR.Gameplay
{
    public enum TapMode { Hit, Trigger, TriggerAndHit }

    public sealed partial class StrikeInput
    {
        public GestureVelocity Velocity(int hand) => surfaces[hand].Active
            ? surfaces[hand].Velocity : crossing[hand].Velocity;
        readonly Vector2[] positions = new Vector2[3];
        readonly int[] contacts = { -1, -1, -1 };
        bool mouseDown, suppressPointer;
        readonly bool[] held = new bool[2];
        readonly bool[] waitingForClick = new bool[2];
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
            contacts[2] = -1;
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
            if (!Tracing(hand))
            {
                if (ModeFor(hand) != TapMode.Trigger)
                    crossing[hand].Sample(x, y, z, time, radius, sensitivity, out _, Session.InCountIn(seconds), finger);
                return;
            }
            positions[hand] = new Vector2(x / radius, y / radius);
            contacts[hand] = Session.ScreenZone(positions[hand], seconds);
            held[hand] = pressed;
            if (ModeFor(hand) == TapMode.Trigger && !pressed) return;
            crossing[hand].ResumeContact(x, y, ModeFor(hand) == TapMode.Trigger ? 0 : z, time, radius, sensitivity, finger);
        }

        public void LostTracking(int hand)
        {
            surfaces[hand].Clear();
            fingertips[hand] = false;
            crossing[hand] = default;
            contacts[hand] = -1;
            held[hand] = waitingForClick[hand] = false;
        }

        public void Trigger(int hand, bool pressed, float x, float y, float z, double eventTime, double songSeconds,
            float radius, float sensitivity)
        {
            if (Paused || Session == null || ModeFor(hand) == TapMode.Hit || held[hand] == pressed) return;
            held[hand] = pressed;
            if (!pressed) contacts[hand] = -1;
            if (ModeFor(hand) == TapMode.Trigger)
            {
                if (pressed)
                {
                    crossing[hand] = default;
                    Motion(hand, x, y, z, eventTime, songSeconds, radius, sensitivity);
                }
                else crossing[hand].Release(x, y, z, eventTime);
            }
            else if (pressed && crossing[hand].Touching && !Contact(hand, x, y, radius, songSeconds) &&
                waitingForClick[hand] && crossing[hand].ContactZone >= 0)
            {
                waitingForClick[hand] = false;
                Queue(crossing[hand].ContactZone, songSeconds, hand);
            }
        }

        public void Motion(int hand, float x, float y, float z, double eventTime, double songSeconds,
            float radius, float sensitivity)
        {
            if (Paused || Session == null) return;
            if (ModeFor(hand) == TapMode.Trigger)
            {
                if (!held[hand]) return;
                int projected = crossing[hand].Project(x, y, z, eventTime, radius, sensitivity);
                if (!Contact(hand, x, y, radius, songSeconds) && projected >= 0) Queue(projected, songSeconds, hand);
                return;
            }
            // Reacquire a held finger after brief occlusion without creating a new strike.
            if (fingertips[hand] && Session.Tracing(hand) && !crossing[hand].Touching &&
                z >= -.028f && z <= .18f)
            {
                crossing[hand].ResumeContact(x, y, z, eventTime, radius, sensitivity, true);
                positions[hand] = new Vector2(x / radius, y / radius);
                contacts[hand] = Session.ScreenZone(positions[hand], songSeconds);
                return;
            }
            int zone = crossing[hand].Sample(x, y, z, eventTime, radius, sensitivity, out double crossed,
                Session.InCountIn(songSeconds), fingertips[hand]);
            if (!Down(hand)) contacts[hand] = -1;
            else if (Contact(hand, x, y, radius, songSeconds)) return;
            if (zone < 0) return;
            // Input System can deliver position and click in either order.
            waitingForClick[hand] = ModeFor(hand) == TapMode.TriggerAndHit && !held[hand];
            if (!waitingForClick[hand]) Queue(zone, songSeconds - (eventTime - crossed), hand);
        }

        bool Down(int hand) => hand == 2 ? mouseDown && !suppressPointer : ModeFor(hand) == TapMode.Trigger ? held[hand] :
            crossing[hand].Touching && (ModeFor(hand) == TapMode.Hit || held[hand]);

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

        bool Contact(int hand, float x, float y, float radius, double time)
        {
            positions[hand] = new Vector2(x / radius, y / radius);
            int zone = Session!.ScreenZone(positions[hand], time);
            if (zone >= 0 && contacts[hand] != zone) Queue(zone, time, hand);
            contacts[hand] = zone;
            return zone >= 0;
        }

        public void Pointer(float x, float y, bool down, double time)
        {
            if (Paused || Session == null) return;
            if (!down) suppressPointer = false;
            if (suppressPointer) return;
            bool pressed = down && !mouseDown;
            mouseDown = down;
            if (!down) { contacts[2] = -1; return; }
            if (Contact(2, x, y, 1, time) || !pressed) return;
            int zone = ZoneCrossing.ZoneAt(x, y, 1, 1);
            if (zone >= 0) Queue(zone, time, 2);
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
