using System;
using System.Collections.Generic;
using System.Windows;

namespace ScreenInkMaster.Helpers
{
    /// <summary>
    /// Polygon hit-testing for the lasso eraser. A stroke counts as caught when any
    /// of its sample points falls inside the loop the user drew, which matches what
    /// people expect from a lasso: touch part of a stroke and the whole stroke goes.
    /// Pure geometry, so it is unit-testable and holds no canvas state.
    /// </summary>
    internal static class LassoEraserGeometry
    {
        /// <summary>
        /// Tolerance for the degenerate cases below. Ink coordinates are WPF device
        /// independent pixels, so anything this small is numerical noise.
        /// </summary>
        private const double Epsilon = 0.000001;

        /// <summary>Axis aligned bounds of a polygon, used as a cheap rejection test.</summary>
        public static Rect GetBounds(IReadOnlyList<Point> points)
        {
            if (points == null || points.Count == 0) return Rect.Empty;

            var minX = points[0].X;
            var minY = points[0].Y;
            var maxX = points[0].X;
            var maxY = points[0].Y;

            for (var i = 1; i < points.Count; i++)
            {
                var point = points[i];
                if (point.X < minX) minX = point.X;
                if (point.Y < minY) minY = point.Y;
                if (point.X > maxX) maxX = point.X;
                if (point.Y > maxY) maxY = point.Y;
            }

            return new Rect(new Point(minX, minY), new Point(maxX, maxY));
        }

        /// <summary>
        /// True when the loop encloses real area. A tap or a straight scribble produces
        /// a zero-area polygon, and erasing on those would feel like a misfire.
        /// </summary>
        public static bool HasUsableArea(IReadOnlyList<Point> polygon)
        {
            if (polygon == null || polygon.Count < 3) return false;

            // Shoelace formula; sign tells winding direction, which is irrelevant here.
            var twiceArea = 0.0;
            var previous = polygon.Count - 1;
            for (var current = 0; current < polygon.Count; current++)
            {
                var a = polygon[previous];
                var b = polygon[current];
                twiceArea += a.X * b.Y - b.X * a.Y;
                previous = current;
            }

            return Math.Abs(twiceArea) > Epsilon;
        }

        /// <summary>
        /// True when at least one sample of the stroke lies inside the polygon.
        /// Bounds are compared first so strokes far from the loop cost almost nothing.
        /// </summary>
        public static bool StrokeHasAnySampleInside(
            IEnumerable<Point> strokePoints,
            Rect strokeBounds,
            IReadOnlyList<Point> polygon,
            Rect polygonBounds)
        {
            if (strokePoints == null || polygon == null || polygon.Count < 3) return false;
            if (strokeBounds.IsEmpty || polygonBounds.IsEmpty) return false;
            if (!RectsOverlapOrTouch(strokeBounds, polygonBounds)) return false;

            foreach (var point in strokePoints)
            {
                if (ContainsPointOrBoundary(polygon, point)) return true;
            }

            return false;
        }

        /// <summary>
        /// Ray casting point-in-polygon test, with points exactly on an edge treated as
        /// inside so a stroke traced along the lasso outline is still caught.
        /// </summary>
        public static bool ContainsPointOrBoundary(IReadOnlyList<Point> polygon, Point point)
        {
            if (polygon == null || polygon.Count < 3) return false;

            var inside = false;
            var previous = polygon.Count - 1;

            for (var current = 0; current < polygon.Count; current++)
            {
                var a = polygon[previous];
                var b = polygon[current];

                if (IsPointOnSegment(point, a, b)) return true;

                // Count crossings of a ray cast in -X from the test point.
                var crossesRay = (a.Y > point.Y) != (b.Y > point.Y);
                if (crossesRay)
                {
                    var intersectionX = a.X + (point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                    if (point.X < intersectionX) inside = !inside;
                }

                previous = current;
            }

            return inside;
        }

        private static bool IsPointOnSegment(Point point, Point a, Point b)
        {
            // Collinear check via the 2D cross product, then a bounding-box test to
            // confirm the point is between the endpoints rather than on the extension.
            var cross = (point.X - a.X) * (b.Y - a.Y) - (point.Y - a.Y) * (b.X - a.X);
            if (Math.Abs(cross) > Epsilon) return false;

            var minX = Math.Min(a.X, b.X) - Epsilon;
            var maxX = Math.Max(a.X, b.X) + Epsilon;
            var minY = Math.Min(a.Y, b.Y) - Epsilon;
            var maxY = Math.Max(a.Y, b.Y) + Epsilon;
            return point.X >= minX && point.X <= maxX
                   && point.Y >= minY && point.Y <= maxY;
        }

        private static bool RectsOverlapOrTouch(Rect a, Rect b)
        {
            return a.Left <= b.Right && a.Right >= b.Left
                   && a.Top <= b.Bottom && a.Bottom >= b.Top;
        }
    }
}
