using System;

namespace WashingVR.Core
{
    // Travel in sleeve widths, independent of how many records are in the library.
    public sealed class RecordCarousel
    {
        readonly int count;
        float distance, started;
        public int Selected { get; private set; }

        public RecordCarousel(int count) => this.count = count;
        public int Index(int offset) => ((Selected + offset) % count + count) % count;

        public void Browse(int step, float now)
        {
            // Retarget from the displayed position, even on reversal or wraparound.
            distance = Offset(now) + step;
            started = now;
            Selected = Index(step);
        }

        public void Settle() => distance = 0;

        public float Offset(float now)
        {
            float t = Math.Clamp((now - started) / .26f, 0, 1);
            return distance * (1 - t) * (1 - t) * (1 + t);
        }

        // Outer jackets tuck into the space beside the arrow buttons.
        public static (float x, float y, float size, float emphasis) Pose(float slot)
        {
            float side = Math.Min(1, Math.Abs(slot));
            float edge = Math.Clamp(2 - Math.Abs(slot), 0, 1);
            float emphasis = 1 - side * side * (3 - 2 * side);
            return (Math.Sign(slot) * (334 * side + 108 * (1 - edge)),
                145 + 12 * side * (1 - side) * 4, (216 + 100 * emphasis) * edge, emphasis);
        }
    }
}
