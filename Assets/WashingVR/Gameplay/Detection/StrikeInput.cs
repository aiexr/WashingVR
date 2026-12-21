#nullable enable
using System;
using System.Collections.Generic;
using WashingVR.Core;

namespace WashingVR.Gameplay
{
    public enum TapMode { Hit, Trigger, TriggerAndHit }

    public sealed class StrikeInput
    {
        public GestureVelocity Velocity(int hand) => crossing[hand].Velocity;
        readonly bool[] held = new bool[2];
        readonly bool[] waitingForClick = new bool[2];
        public TapMode Mode { get; private set; }
        readonly ZoneCrossing[] crossing = new ZoneCrossing[2];
        readonly List<(int zone, double time, int hand)> pending = new List<(int, double, int)>(16);
        public TapSession? Session { get; private set; }
        public event Action<int, Judgment, int>? Scored;

        public void Reset(TapSession? session, TapMode mode = TapMode.Hit)
        {
            Session = session;
            Mode = mode;
            LostTracking(0);
            LostTracking(1);
            pending.Clear();
        }

        public void LostTracking(int hand)
        {
            crossing[hand] = default;
            held[hand] = waitingForClick[hand] = false;
        }

        public void Trigger(int hand, bool pressed, float x, float y, float z, double eventTime, double songSeconds,
            float radius, float sensitivity)
        {
            if (Session == null || Mode == TapMode.Hit || held[hand] == pressed) return;
            held[hand] = pressed;
            if (Mode == TapMode.Trigger)
            {
                if (pressed)
                {
                    crossing[hand] = default;
                    Motion(hand, x, y, z, eventTime, songSeconds, radius, sensitivity);
                }
                else crossing[hand].Release(x, y, z, eventTime);
            }
            else if (pressed && waitingForClick[hand] && crossing[hand].ContactZone >= 0)
            {
                waitingForClick[hand] = false;
                Queue(crossing[hand].ContactZone, songSeconds, hand);
            }
        }

        public void Motion(int hand, float x, float y, float z, double eventTime, double songSeconds,
            float radius, float sensitivity)
        {
            if (Session == null) return;
            if (Mode == TapMode.Trigger)
            {
                if (!held[hand]) return;
                int projected = crossing[hand].Project(x, y, z, eventTime, radius, sensitivity);
                if (projected >= 0) Queue(projected, songSeconds, hand);
                return;
            }
            int zone = crossing[hand].Sample(x, y, z, eventTime, radius, sensitivity, out double crossed,
                Session.InCountIn(songSeconds));
            if (zone < 0) return;
            // Input System can deliver position and click in either order.
            waitingForClick[hand] = Mode == TapMode.TriggerAndHit && !held[hand];
            if (!waitingForClick[hand]) Queue(zone, songSeconds - (eventTime - crossed), hand);
        }

        public void PreviewTap(int zone, double songSeconds) => Queue(zone, songSeconds, -1);

        void Queue(int zone, double time, int hand)
        {
            if (Session == null || Session.InCountIn(time)) return;
            // Interpolation can reverse delivery order between controllers.
            int index = pending.Count;
            while (index > 0 && pending[index - 1].time > time) --index;
            pending.Insert(index, (zone, time, hand));
        }

        public void Advance(double calibrated)
        {
            if (Session == null) return;
            int consumed = 0;
            // Hold one typical sample interval for the other hand. Expiry
            // trails the longest valid swept contact by the full 80 ms.
            while (consumed < pending.Count && pending[consumed].time <= calibrated - .014)
            {
                var hit = pending[consumed++];
                int index = Session.Hit(hit.zone, hit.time);
                if (index >= 0) Scored?.Invoke(hit.zone, Session.GetJudgment(index), hit.hand);
            }
            pending.RemoveRange(0, consumed);
            Session.Advance(calibrated - .08);
        }
    }
}
