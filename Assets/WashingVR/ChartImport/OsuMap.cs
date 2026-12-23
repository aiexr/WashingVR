using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using WashingVR.Core;

namespace WashingVR.ChartImport
{
    // Read only gameplay data. Each importer resolves the audio name
    // against its existing list of sibling files. The player never opens it.
    public sealed class OsuMap
    {
        public readonly string Title, Difficulty, Audio, Artist, AlternateTitle, AlternateArtist;
        public readonly TapNote[] Notes;
        readonly List<(double time, double value)> timing = new List<(double, double)>();
        readonly int mode, keys;
        readonly double multiplier;
        double beat, speed = 1;
        int timingIndex;

        static double Number(string text)
        {
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                !(Math.Abs(value) < 10000000)) throw new FormatException("Invalid beatmap number.");
            return value;
        }

        static int Integer(string text)
        {
            double value = Number(text);
            if (value != (int)value) throw new FormatException("Expected an integer.");
            return (int)value;
        }

        public OsuMap(string text)
        {
            var fields = new Dictionary<string, string>();
            var objects = new List<string>();
            string section = "";
            foreach (var line in text.Split('\n'))
            {
                string row = line.Trim();
                if (row.Length == 0 || row.StartsWith("//", StringComparison.Ordinal)) continue;
                if (row[0] == '[') { section = row; continue; }
                if (section == "[HitObjects]") objects.Add(row);
                else if (section == "[TimingPoints]")
                {
                    var point = row.Split(',');
                    if (point.Length < 2) throw new FormatException("Incomplete timing point.");
                    double time = Number(point[0]);
                    if (timing.Count > 0 && time < timing[timing.Count - 1].time)
                        throw new FormatException("Unsorted timing points.");
                    timing.Add((time, Number(point[1])));
                }
                else if (section == "[General]" || section == "[Metadata]" || section == "[Difficulty]")
                {
                    int split = row.IndexOf(':');
                    if (split > 0) fields[row.Substring(0, split).Trim()] = row.Substring(split + 1).Trim();
                }
            }

            string Field(string key, string fallback) => fields.TryGetValue(key, out var s) ? s : fallback;
            Title = Field("TitleUnicode", "");
            if (Title.Length == 0) Title = Field("Title", "Local");
            AlternateTitle = Field("Title", "");
            Artist = Field("ArtistUnicode", "");
            AlternateArtist = Field("Artist", "");
            Difficulty = Field("Version", "osu!");
            Audio = Field("AudioFilename", "");
            mode = Integer(Field("Mode", "0"));
            if (mode != 0 && mode != 3) throw new FormatException("Only standard and mania are supported.");
            keys = mode == 3 ? Integer(Field("CircleSize", "0")) : 0;
            if (mode == 3 && (keys < 1 || keys > 8)) throw new FormatException("Expected 1–8 keys.");
            multiplier = Number(Field("SliderMultiplier", "1.4"));
            if (multiplier <= 0 || objects.Count == 0) throw new FormatException("Invalid difficulty or empty map.");
            Notes = new TapNote[objects.Count];
            double[] hands = { -1, -1 };
            for (int i = 0; i < objects.Count; i++)
            {
                var n = ReadObject(objects[i].Split(','));
                if (i > 0 && Notes[i-1].Seconds > n.Seconds) throw new FormatException("Unsorted objects.");
                int free = hands[0] <= hands[1] ? 0 : 1;
                if (hands[free] > n.Seconds + .000001)
                    throw new FormatException("Requires more than two hands.");
                hands[free] = Math.Max(n.End, n.Seconds + .001);
                Notes[i] = n;
            }
        }

        static int Sector(double x, double y)
        {
            double a = Math.Atan2(x - 256, 192 - y);
            return ((int)Math.Floor(a * 4 / Math.PI) + 8) % 8;
        }

        TapNote ReadObject(string[] parts)
        {
            if (parts.Length < 5) throw new FormatException("Incomplete hit object.");
            double x = Number(parts[0]), y = Number(parts[1]), ms = Number(parts[2]);
            int type = Integer(parts[3]) & 139;
            double time = ms / 1000;
            if (time < 0 || time > 3600) throw new FormatException("Unsupported hit time.");
            if (mode == 3)
            {
                int lane = Math.Clamp((int)Math.Floor(x * keys / 512), 0, keys - 1);
                // Spread columns left to right around the ring, starting at the bottom left.
                int zone = (4 + (int)((lane + .5) * 8 / keys)) % 8;
                if (type == 128 && parts.Length >= 6)
                    return new TapNote(zone, time, NoteKind.Hold, (Number(parts[5].Split(':')[0]) - ms) / 1000);
                if (type == 1) return new TapNote(zone, time);
            }
            else
            {
                double distance = Math.Sqrt((x-256)*(x-256) + (y-192)*(y-192));
                int zone = distance < 40 ? 24 : Sector(x, y) + (distance < 113 ? 16 : 0);
                if (type == 1) return new TapNote(zone, time, zone >= 8 ? NoteKind.Touch : NoteKind.Tap);
                if (type == 8 && parts.Length >= 6)
                    return new TapNote(24, time, NoteKind.TouchHold, (Number(parts[5]) - ms) / 1000);
                if (type == 2 && parts.Length >= 8) return Slider(parts, ms, zone, new Vector2((float)x, (float)y));
            }
            throw new FormatException("Unsupported object for this mode.");
        }

        TapNote Slider(string[] parts, double ms, int zone, Vector2 head)
        {
            while (timingIndex < timing.Count && timing[timingIndex].time <= ms)
            {
                double value = timing[timingIndex++].value;
                if (value > 0) { beat = value; speed = 1; }
                else if (value < 0) speed = Math.Clamp(-100 / value, .1, 10);
                else throw new FormatException("Invalid beat length.");
            }
            int spans = Integer(parts[6]);
            double length = Number(parts[7]);
            if (beat <= 0 || spans < 1 || length <= 0) throw new FormatException("Invalid slider timing.");
            double duration = length * spans * beat / (100 * multiplier * speed);
            // Reserve a beat for the head, keeping the mapped finish on the song clock.
            var target = new TapNote(zone, ms / 1000, zone >= 8 ? NoteKind.Touch : NoteKind.Tap);
            var path = OsuSlider.Flatten(head, parts[5], (float)length, target.Point(0));
            var route = new SlideRoute(path, spans);
            if (duration - beat < 120 * spans || route.Length < .25f)
                return new TapNote(zone, ms / 1000, zone >= 8 ? NoteKind.TouchHold : NoteKind.Hold, duration / 1000);
            return new TapNote(zone, ms / 1000, NoteKind.Slide, (duration - beat) / 1000,
                delay: beat / 1000, route: route);
        }
    }
}
