using System;
using System.Collections.Generic;
using System.Windows;

namespace Ink_Canvas.Helpers
{
    /// <summary>
    /// Pure lasso hit-testing used by the WPF InkCanvas eraser.
    /// The default rule intentionally matches the supplied SpeedyNote behavior:
    /// a stroke is selected when at least one captured centerline sample is inside
    /// or exactly on the boundary of the polygon.
    /// </summary>
    public static class LassoEraserGeometry
    {
        private const double Epsilon = 0.000001;

        public static Rect GetBounds(IReadOnlyList<Point> points)
        {
            if (points == null || points.Count == 0) return Rect.Empty;

            double minX = points[0].X;
            double minY = points[0].Y;
            double maxX = points[0].X;
            double maxY = points[0].Y;

            for (int i = 1; i < points.Count; i++)
            {
                Point point = points[i];
                if (point.X < minX) minX = point.X;
                if (point.Y < minY) minY = point.Y;
                if (point.X > maxX) maxX = point.X;
                if (point.Y > maxY) maxY = point.Y;
            }

            return new Rect(new Point(minX, minY), new Point(maxX, maxY));
        }

        public static bool HasUsableArea(IReadOnlyList<Point> polygon)
        {
            if (polygon == null || polygon.Count < 3) return false;

            double twiceArea = 0.0;
            int previous = polygon.Count - 1;
            for (int current = 0; current < polygon.Count; current++)
            {
                Point a = polygon[previous];
                Point b = polygon[current];
                twiceArea += a.X * b.Y - b.X * a.Y;
                previous = current;
            }

            return Math.Abs(twiceArea) > Epsilon;
        }

        public static bool StrokeHasAnySampleInside(
            IEnumerable<Point> strokePoints,
            Rect strokeBounds,
            IReadOnlyList<Point> polygon,
            Rect polygonBounds)
        {
            if (strokePoints == null || polygon == null || polygon.Count < 3) return false;
            if (strokeBounds.IsEmpty || polygonBounds.IsEmpty) return false;
            if (!RectsOverlapOrTouch(strokeBounds, polygonBounds)) return false;

            foreach (Point point in strokePoints)
            {
                if (ContainsPointOrBoundary(polygon, point)) return true;
            }

            return false;
        }

        public static bool ContainsPointOrBoundary(IReadOnlyList<Point> polygon, Point point)
        {
            if (polygon == null || polygon.Count < 3) return false;

            bool inside = false;
            int previous = polygon.Count - 1;

            for (int current = 0; current < polygon.Count; current++)
            {
                Point a = polygon[previous];
                Point b = polygon[current];

                if (IsPointOnSegment(point, a, b)) return true;

                bool crossesRay = (a.Y > point.Y) != (b.Y > point.Y);
                if (crossesRay)
                {
                    double intersectionX = a.X +
                        (point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                    if (point.X < intersectionX) inside = !inside;
                }

                previous = current;
            }

            return inside;
        }

        private static bool IsPointOnSegment(Point point, Point a, Point b)
        {
            double cross = (point.X - a.X) * (b.Y - a.Y) -
                           (point.Y - a.Y) * (b.X - a.X);
            if (Math.Abs(cross) > Epsilon) return false;

            double minX = Math.Min(a.X, b.X) - Epsilon;
            double maxX = Math.Max(a.X, b.X) + Epsilon;
            double minY = Math.Min(a.Y, b.Y) - Epsilon;
            double maxY = Math.Max(a.Y, b.Y) + Epsilon;
            return point.X >= minX && point.X <= maxX &&
                   point.Y >= minY && point.Y <= maxY;
        }

        private static bool RectsOverlapOrTouch(Rect a, Rect b)
        {
            return a.Left <= b.Right && a.Right >= b.Left &&
                   a.Top <= b.Bottom && a.Bottom >= b.Top;
        }
    }
}
