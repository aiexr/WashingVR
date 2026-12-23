using System;

namespace WashingVR.Core
{
    public enum ReadoutPosition { Center, Top, Off }

    [Serializable]
    public sealed class PlayDisplay
    {
        public ReadoutPosition score = ReadoutPosition.Top;
        public ReadoutPosition combo = ReadoutPosition.Center;
        public bool judgments = true;
#if WASHING_QUEST
        public bool handModel;
        public int refreshHz; // Zero leaves refresh rate selection to OpenXR.
#endif

        // Keep touch targets and slide paths readable without changing the saved layout.
        public (ReadoutPosition score, ReadoutPosition combo) Layout(bool usesCenter)
        {
            ReadoutPosition Place(ReadoutPosition position) =>
                usesCenter && position == ReadoutPosition.Center ? ReadoutPosition.Top : position;
            return (Place(score), Place(combo));
        }
    }
}
