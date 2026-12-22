using System;
using WashingVR.Core;
using WashingVR.Quest;
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.Rendering;

public sealed partial class OrbitView
{
    public static void CheckImpactColors()
    {
        var view = new OrbitView();
        static bool SameRgb(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;
        foreach (var kind in Enum.GetValues<NoteKind>())
        foreach (bool paired in new[] { false, true })
        foreach (var result in Enum.GetValues<Judgment>())
        {
            var expected = NoteColor(kind, paired);
            view.ClearFeedback();
            view.Flash(default, kind, result, paired);
            int previous = 256;
            foreach (float age in new[] { .1f, .5f, .9f })
            {
                view.colors.Clear();
                view.DrawImpacts(CabinetSize.DotRadius, Time.unscaledTime + age * ImpactDuration);
                // Only the thin white highlight may differ from the note.
                if (view.colors.Count == 0 || !SameRgb(view.colors[0], expected) ||
                    view.colors.Exists(c => !SameRgb(c, expected) && !SameRgb(c, Pearl)) ||
                    view.colors[0].a >= previous)
                    throw new Exception($"Incorrect fade for {kind}, paired={paired}, {result} at {age}");
                previous = view.colors[0].a;
            }
        }
    }
}
