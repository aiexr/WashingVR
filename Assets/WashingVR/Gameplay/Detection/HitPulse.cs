using WashingVR.Core;

namespace WashingVR.Gameplay
{
    public static class HitPulse
    {
        // One short impulse per contact or finish. No continuous vibration during a trace.
        public static (float amplitude, float duration) For(NoteKind kind, Judgment result)
        {
            if (result == Judgment.Miss) return default;
            if (result == Judgment.Pending) return (.25f, .016f);
            if (kind == NoteKind.Break) return (.72f, .045f);
            return result == Judgment.Perfect ? (.42f, .025f) : (.30f, .020f);
        }
    }
}
