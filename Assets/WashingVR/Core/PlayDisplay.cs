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
    }
}
