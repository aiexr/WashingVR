#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using WashingVR.Core;

namespace WashingVR.ChartImport
{
    // Keep each difficulty separate. Never use paths supplied by maidata.
    public static class AstroLevel
    {
        public static Dictionary<string, string> Fields(string text)
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in Regex.Split(text, @"(?m)^[ \t]*&"))
            {
                int equals = part.IndexOf('=');
                if (equals <= 0) continue;
                string key = part.Substring(0, equals).Trim();
                if (fields.ContainsKey(key)) throw new FormatException("Duplicate chart field.");
                fields.Add(key, part.Substring(equals + 1).Trim());
            }
            return fields;
        }

        public static IEnumerable<(int slot, string body)> Difficulties(Dictionary<string,string> fields)
        {
            string offset = fields.GetValueOrDefault("first", "0");
            for (int slot = 1; slot <= 9; ++slot)
            {
                string key = "inote_" + slot;
                if (fields.TryGetValue(key, out var chart) && chart.Length > 0)
                    yield return (slot, "&first=" + offset + "\n&" + key + "=" + chart);
            }
        }

        public static TapNote[] ReadChart(string text)
        {
            if (!text.TrimStart().StartsWith("&", StringComparison.Ordinal)) return SimaiChart.Parse(text);
            var fields = Fields(text);
            double offset = 0;
            if (fields.TryGetValue("first", out var first) &&
                !double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out offset))
                throw new FormatException("Invalid audio offset.");
            string? body = null;
            foreach (var field in fields)
            {
                if (!field.Key.StartsWith("inote_", StringComparison.OrdinalIgnoreCase) || field.Value.Length == 0) continue;
                if (body != null) throw new FormatException("Choose one difficulty per chart.");
                body = field.Value;
            }
            if (body == null) throw new FormatException("No difficulty found.");
            return SimaiChart.Parse(body, offset);
        }
    }
}
