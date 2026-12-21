using System;
using System.Collections.Generic;
using System.Numerics;

namespace WashingVR.Core
{
    // Keep the exact corner positions. Rendering connects these vertices while
    // the marker and contact test advance by distance along the same segments.
    public sealed class SlideRoute
    {
        readonly Vector2[] points;
        readonly float[] distances;
        public int Segments => points.Length - 1;
        public int Spans { get; }
        public float Length => distances[Segments];

        public SlideRoute(IReadOnlyList<Vector2> vertices, int spans)
        {
            if (vertices.Count < 2 || spans < 1) throw new ArgumentException("Invalid slide route.");
            Spans = spans;
            points = new Vector2[vertices.Count];
            distances = new float[vertices.Count];
            points[0] = vertices[0];
            for (int i = 1; i < points.Length; ++i)
            {
                points[i] = vertices[i];
                distances[i] = distances[i - 1] + Vector2.Distance(points[i - 1], points[i]);
            }
            if (!(Length <= 8)) throw new FormatException("Slide path exceeds the board's drawing limit.");
        }

        public Vector2 Vertex(int index) => points[index];

        public Vector2 Point(float t)
        {
            if (t <= 0) return points[0];
            if (t >= 1) return points[Segments];
            float distance = Length * t;
            int index = Array.BinarySearch(distances, distance);
            if (index >= 0) return points[index];
            int next = ~index;
            float start = distances[next - 1];
            return Vector2.Lerp(points[next - 1], points[next], (distance - start) / (distances[next] - start));
        }
    }
}
