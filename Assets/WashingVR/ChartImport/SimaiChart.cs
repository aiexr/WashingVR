using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using SimaiSharp;
using SimaiSharp.Internal.Errors;
using SimaiSharp.Structures;
using WashingVR.Core;

namespace WashingVR.ChartImport
{
    public static class SimaiChart
    {
        // The first slice accepts a single difficulty body. Reject unsupported
        // syntax before conversion so no modifiers or notes silently disappear.
        static readonly Regex Cell = new Regex(
            @"\A(?:\(([0-9]{1,3}(?:\.[0-9]{1,5})?)\))?(?:\{([0-9]{1,3})\})?(?:[1-8](?:/[1-8])?)?\z",
            RegexOptions.CultureInvariant);

        public static TapNote[] Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 131072)
                throw new FormatException("Expected a chart body of at most 128 Ki characters.");
            string body = Regex.Replace(text, @"\s+", "");
            if (body.EndsWith("E", StringComparison.Ordinal)) body = body.Substring(0, body.Length-1);
            if (!body.StartsWith("(", StringComparison.Ordinal))
                throw new FormatException("Begin with a tempo in parentheses.");
            foreach (var cell in body.Split(','))
            {
                Match m = Cell.Match(cell);
                if (!m.Success) throw new FormatException("Expected a tap, a pair of taps or a timing change.");
                if (m.Groups[1].Success && double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) < 1)
                    throw new FormatException("Tempo must be at least 1 BPM.");
                if (m.Groups[2].Success && int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) == 0)
                    throw new FormatException("Subdivision must be positive.");
            }

            MaiChart chart;
            try { chart = SimaiConvert.Deserialize(body + ",E"); }
            catch (SimaiException ex) { throw new FormatException("Invalid Simai syntax.", ex); }

            var taps = new List<TapNote>();
            foreach (var group in chart.NoteCollections)
            {
                int mask = 0;
                if (!(group.time >= 0 && group.time <= 3600)) throw new FormatException("Time outside chart limit.");
                foreach (var note in group)
                {
                    int zone = note.location.index;
                    if (note.type != NoteType.Tap || note.location.group != NoteGroup.Tap ||
                        (uint)zone >= 8 || (mask & (1 << zone)) != 0)
                        throw new FormatException("Expected distinct taps in zones 1 through 8.");
                    taps.Add(new TapNote(zone, group.time));
                    mask |= 1 << zone;
                }
            }
            if (taps.Count == 0) throw new FormatException("The chart contains no taps.");
            return taps.ToArray();
        }
    }
}
