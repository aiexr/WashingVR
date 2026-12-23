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
        // Validate the supported syntax before conversion so modifiers and
        // unsupported paths cannot silently become plain taps.
        const string Length = @"\[[1-9][0-9]{0,2}:[1-9][0-9]{0,2}\]";
        // Fireworks are cosmetic. Keep the touch and its duration without adding effects.
        const string Element = @"(?:[1-8](?:b?x?|hx?" + Length + @"|x?[-<>^v][1-8]" + Length +
            @")|(?:[ABDE][1-8]|C)(?:f?|hf?" + Length + @"))";
        static readonly Regex Cell = new Regex(
            @"\A(?:\(([0-9]{1,3}(?:\.[0-9]{1,5})?)\))?(?:\{([0-9]{1,3})\})?(?:" +
            Element + @"(?:/" + Element + @")?|[1-8]{2})?\z", RegexOptions.CultureInvariant);

        public static TapNote[] Parse(string text, double offset = 0)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 131072)
                throw new FormatException("Expected a chart body of at most 128 Ki characters.");
            string body = Regex.Replace(Regex.Replace(text, @"\|\|[^\r\n]*", ""), @"\s+", "");
            if (body.EndsWith("E", StringComparison.Ordinal)) body = body.Substring(0, body.Length-1);
            if (!body.StartsWith("(", StringComparison.Ordinal))
                throw new FormatException("Begin with a tempo in parentheses.");
            foreach (var cell in body.Split(','))
            {
                Match m = Cell.Match(cell);
                if (!m.Success) throw new FormatException("Unsupported note or timing syntax.");
                if (m.Groups[1].Success && double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) < 1)
                    throw new FormatException("Tempo must be at least 1 BPM.");
                if (m.Groups[2].Success && int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) == 0)
                    throw new FormatException("Subdivision must be positive.");
            }

            MaiChart chart;
            try { chart = SimaiConvert.Deserialize(body + ",E"); }
            catch (SimaiException ex) { throw new FormatException("Invalid Simai syntax.", ex); }

            var notes = new List<TapNote>();
            foreach (var group in chart.NoteCollections)
            {
                long mask = 0;
                double time = group.time + offset;
                if (!(time >= 0 && time <= 3600)) throw new FormatException("Time outside chart limit.");
                foreach (var note in group)
                {
                    int zone = note.location.index + (int)note.location.group * 8;
                    if ((mask & (1L << zone)) != 0) throw new FormatException("Duplicate note location.");
                    mask |= 1L << zone;
                    notes.Add(ConvertNote(note, zone, time));
                }
            }
            if (notes.Count == 0) throw new FormatException("The chart contains no notes.");
            return notes.ToArray();
        }

        static TapNote ConvertNote(Note note, int zone, double time)
        {
            bool ex = (note.styles & NoteStyles.Ex) != 0;
            if (note.slidePaths.Count > 0)
            {
                var path = note.slidePaths[0];
                var segment = path.segments[0];
                int target = segment.vertices[0].index;
                SlideShape shape = segment.slideType switch
                {
                    SlideType.StraightLine => SlideShape.Line,
                    SlideType.Fold => SlideShape.Fold,
                    SlideType.RingCw => SlideShape.Clockwise,
                    SlideType.RingCcw => SlideShape.Counterclockwise,
                    _ => throw new FormatException("Unsupported slide shape.")
                };
                if (shape == SlideShape.Line && target == zone) throw new FormatException("Empty slide.");
                return new TapNote(zone, time, NoteKind.Slide, path.duration, target, path.delay, shape, ex: ex);
            }
            if (note.length.HasValue)
                return new TapNote(zone, time, zone < 8 ? NoteKind.Hold : NoteKind.TouchHold, note.length.Value, ex: ex);
            if (zone >= 8) return new TapNote(zone, time, NoteKind.Touch);
            return new TapNote(zone, time, note.type == NoteType.Break ? NoteKind.Break : NoteKind.Tap, ex: ex);
        }
    }
}
