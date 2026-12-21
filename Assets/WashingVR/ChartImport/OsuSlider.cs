using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace WashingVR.ChartImport
{
    // Work in beatmap pixels until the declared travel length has been applied.
    static class OsuSlider
    {
        public static List<Vector2> Flatten(Vector2 head, string definition, float length, Vector2 target)
        {
            string[] tokens = definition.Split('|');
            if (tokens.Length < 2 || tokens.Length > 257 || length > 4096 ||
                Math.Abs(head.X) > 8192 || Math.Abs(head.Y) > 8192)
                throw new FormatException("Invalid slider dimensions.");
            var anchors = new List<Vector2> { head };
            for (int i = 1; i < tokens.Length; i++)
            {
                var pair = tokens[i].Split(':');
                if (pair.Length != 2) throw new FormatException("Invalid slider anchor.");
                var p = new Vector2(Coordinate(pair[0]), Coordinate(pair[1]));
                anchors.Add(p);
            }
            var points = new List<Vector2> { head };
            switch (tokens[0])
            {
                case "L": points = anchors; break;
                case "P" when anchors.Count == 3: Circle(anchors[0], anchors[1], anchors[2], points); break;
                case "P":
                case "B": Bezier(anchors, points); break;
                case "C": Catmull(anchors, points); break;
                default: throw new FormatException("Unsupported slider path.");
            }

            // Clip or extend along the last tangent. Blend the snapped cabinet
            // head into the path and keep the entire trace within reach.
            var route = new List<Vector2> { target };
            var correction = target - Board(head);
            float travelled = 0;
            var tangent = Vector2.Zero;
            void Add(Vector2 pixel)
            {
                var p = Board(pixel) + correction * Math.Max(0, 1 - travelled / 128);
                route.Add(p.LengthSquared() > 1 ? Vector2.Normalize(p) : p);
            }
            for (int i = 1; i < points.Count && travelled < length; i++)
            {
                Vector2 step = points[i] - points[i - 1];
                float size = step.Length();
                if (size < .0001f) continue;
                tangent = step / size;
                float take = Math.Min(size, length - travelled);
                travelled += take;
                Add(points[i - 1] + tangent * take);
            }
            if (route.Count < 2) throw new FormatException("Empty slider path.");
            if (travelled < length)
            {
                Vector2 end = points[points.Count - 1] + tangent * (length - travelled);
                travelled = length;
                Add(end);
            }
            return FitBends(route);
        }

        // Judge curvature after fitting to the cabinet. A pronounced bow or
        // switchback becomes a few long strokes. Keep shallow curves smooth.
        static List<Vector2> FitBends(List<Vector2> points)
        {
            float length = 0;
            for (int i = 1; i < points.Count; ++i)
                length += Vector2.Distance(points[i - 1], points[i]);
            float chord = Vector2.Distance(points[0], points[points.Count - 1]);
            bool angular = length > .25f && chord < length * .9f;
            float tolerance = angular ? Math.Clamp(length * .065f, .06f, .14f) : .003f;

            // Split at the furthest bend each time. Bound the work and mesh
            // size even for very dense imports. Distances are in board radii.
            var keep = new List<int> { 0, points.Count - 1 };
            if (angular)
            {
                // Preserve the silhouette even when a long tail pulls the
                // furthest point away from the apex of a bend.
                void KeepPeak(Vector2 axis)
                {
                    float best = Math.Max(Vector2.Dot(points[0], axis),
                        Vector2.Dot(points[points.Count - 1], axis)) + tolerance;
                    int peak = -1;
                    for (int i = 1; i < points.Count - 1; ++i)
                    {
                        float distance = Vector2.Dot(points[i], axis);
                        if (distance <= best) continue;
                        best = distance;
                        peak = i;
                    }
                    if (peak >= 0 && !keep.Contains(peak)) keep.Add(peak);
                }
                KeepPeak(Vector2.UnitX);
                KeepPeak(-Vector2.UnitX);
                KeepPeak(Vector2.UnitY);
                KeepPeak(-Vector2.UnitY);
                keep.Sort();
            }
            while (keep.Count < 49)
            {
                float worst = tolerance * tolerance;
                int corner = -1, slot = 0;
                for (int j = 1; j < keep.Count; ++j)
                {
                    int a = keep[j - 1], b = keep[j];
                    Vector2 edge = points[b] - points[a];
                    float squared = edge.LengthSquared();
                    for (int i = a + 1; i < b; ++i)
                    {
                        Vector2 v = points[i] - points[a];
                        float t = squared == 0 ? 0 : Math.Clamp(Vector2.Dot(v, edge) / squared, 0, 1);
                        float error = (v - edge * t).LengthSquared();
                        if (error <= worst) continue;
                        worst = error;
                        corner = i;
                        slot = j;
                    }
                }
                if (corner < 0) break;
                keep.Insert(slot, corner);
            }
            var result = new List<Vector2>(keep.Count);
            foreach (int i in keep) result.Add(points[i]);
            return result;
        }

        static Vector2 Board(Vector2 pixel) => new Vector2(pixel.X - 256, 192 - pixel.Y) / 256;

        static float Coordinate(string token)
        {
            if (!float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ||
                !(Math.Abs(v) <= 8192)) throw new FormatException("Invalid slider coordinate.");
            return v;
        }

        static void Bezier(List<Vector2> anchors, List<Vector2> output)
        {
            // A repeated anchor joins two independent curves.
            int first = 0;
            for (int last = 1; last < anchors.Count; ++last)
            {
                if (last + 1 < anchors.Count && anchors[last] != anchors[last + 1]) continue;
                int count = last - first + 1;
                if (count > 33) throw new FormatException("Too many anchors in one Bézier segment.");
                var work = new Vector2[count];
                int steps = count == 2 ? 1 : 48;
                for (int i = 1; i <= steps; ++i)
                {
                    anchors.CopyTo(first, work, 0, count);
                    for (int n = count - 1; n > 0; --n)
                        for (int j = 0; j < n; ++j)
                            work[j] = Vector2.Lerp(work[j], work[j + 1], (float)i / steps);
                    output.Add(work[0]);
                }
                first = last + 1;
            }
        }

        static void Circle(Vector2 a, Vector2 b, Vector2 c, List<Vector2> output)
        {
            Vector2 u = b - a, v = c - a;
            float det = 2 * (u.X * v.Y - u.Y * v.X);
            if (Math.Abs(det) < .001f) { output.Add(b); output.Add(c); return; }
            Vector2 center = a + new Vector2(v.Y * u.LengthSquared() - u.Y * v.LengthSquared(),
                u.X * v.LengthSquared() - v.X * u.LengthSquared()) / det;
            double start = Math.Atan2(a.Y - center.Y, a.X - center.X);
            double sweep = Math.Atan2(c.Y - center.Y, c.X - center.X) - start;
            if (sweep * det < 0) sweep += Math.Sign(det) * 2 * Math.PI;
            float radius = Vector2.Distance(center, a);
            for (int i = 1; i < 64; ++i)
            {
                double angle = start + sweep * i / 64;
                output.Add(center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * radius);
            }
            output.Add(c);
        }

        static void Catmull(List<Vector2> anchors, List<Vector2> output)
        {
            static float Knot(Vector2 a, Vector2 b) => (float)Math.Sqrt(Vector2.Distance(a, b));
            for (int i = 1; i < anchors.Count; ++i)
            {
                Vector2 b = anchors[i - 1], c = anchors[i];
                if (b == c) continue;
                Vector2 a = i > 1 && anchors[i - 2] != b ? anchors[i - 2] : 2 * b - c;
                Vector2 d = i + 1 < anchors.Count && anchors[i + 1] != c ? anchors[i + 1] : 2 * c - b;
                float ab = Knot(a, b), bc = Knot(b, c), cd = Knot(c, d);
                for (int j = 1; j <= 16; ++j)
                {
                    float t = j / 16f, x = t * bc;
                    Vector2 mid = Vector2.Lerp(b, c, t);
                    Vector2 left = Vector2.Lerp(Vector2.Lerp(a, b, 1 + x / ab), mid, (ab + x) / (ab + bc));
                    Vector2 right = Vector2.Lerp(mid, Vector2.Lerp(c, d, (x - bc) / cd), x / (bc + cd));
                    output.Add(Vector2.Lerp(left, right, t));
                }
            }
        }
    }
}
