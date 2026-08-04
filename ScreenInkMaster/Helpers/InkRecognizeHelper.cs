using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace ScreenInkMaster.Helpers
{
    public class InkRecognizeHelper
    {
        private static bool? _isAvailable;

        /// <summary>
        /// The InkAnalyzer behind <see cref="RecognizeShape"/> is backed by a 32 bit only
        /// native library. Probe it once so the caller can silently fall back to the
        /// managed <see cref="GeometricInkRecognizer"/> instead of losing recognition.
        /// </summary>
        public static bool IsAvailable
        {
            get
            {
                if (_isAvailable == null)
                {
                    if (Environment.Is64BitProcess)
                    {
                        _isAvailable = false;
                    }
                    else
                    {
                        try
                        {
                            var probe = new InkAnalyzer();
                            probe.Dispose();
                            _isAvailable = true;
                        }
                        catch
                        {
                            _isAvailable = false;
                        }
                    }
                }
                return _isAvailable.Value;
            }
        }

        //Recognize shapes
        public static ShapeRecognizeResult RecognizeShape(StrokeCollection strokes)
        {
            if (strokes == null || strokes.Count == 0)
                return default;

            var analyzer = new InkAnalyzer();
            analyzer.AddStrokes(strokes);
            analyzer.SetStrokesType(strokes, System.Windows.Ink.StrokeType.Drawing);

            AnalysisAlternate analysisAlternate = null;
            int strokesCount = strokes.Count;
            var sfsaf = analyzer.Analyze();
            if (sfsaf.Successful)
            {
                var alternates = analyzer.GetAlternates();
                if (alternates.Count > 0)
                {
                    while ((!alternates[0].Strokes.Contains(strokes.Last()) ||
                        !IsContainShapeType(((InkDrawingNode)alternates[0].AlternateNodes[0]).GetShapeName()))
                        && strokesCount >= 2)
                    {
                        analyzer.RemoveStroke(strokes[strokes.Count - strokesCount]);
                        strokesCount--;
                        sfsaf = analyzer.Analyze();
                        if (sfsaf.Successful)
                        {
                            alternates = analyzer.GetAlternates();
                        }
                    }
                    analysisAlternate = alternates[0];
                }
            }

            analyzer.Dispose();

            if (analysisAlternate != null && analysisAlternate.AlternateNodes.Count > 0)
            {
                var node = analysisAlternate.AlternateNodes[0] as InkDrawingNode;
                return new ShapeRecognizeResult(node.Centroid, node.HotPoints, analysisAlternate, node);
            }

            return default;
        }

        public static bool IsContainShapeType(string name)
        {
            if (name.Contains("Triangle") || name.Contains("Circle") ||
                name.Contains("Rectangle") || name.Contains("Diamond") ||
                name.Contains("Parallelogram") || name.Contains("Square")
                || name.Contains("Ellipse"))
            {
                return true;
            }
            return false;
        }
    }

    //Recognizer implementation

    public enum RecognizeLanguage
    {
        SimplifiedChinese = 0x0804,
        TraditionalChinese = 0x7c03,
        English = 0x0809
    }

    public class ShapeRecognizeResult
    {
        public ShapeRecognizeResult(Point centroid, PointCollection hotPoints, AnalysisAlternate analysisAlternate, InkDrawingNode node)
        {
            Centroid = centroid;
            HotPoints = hotPoints;
            AnalysisAlternate = analysisAlternate;
            InkDrawingNode = node;
        }

        public AnalysisAlternate AnalysisAlternate { get; }

        public Point Centroid { get; set; }

        public PointCollection HotPoints { get; }

        public InkDrawingNode InkDrawingNode { get; }
    }

    /// <summary>
    /// Shape recognition class
    /// </summary>
    //public class ShapeRecogniser
    //{
    //    public InkAnalyzer _inkAnalyzer = null;

    //    private ShapeRecogniser()
    //    {
    //        this._inkAnalyzer = new InkAnalyzer
    //        {
    //            AnalysisModes = AnalysisModes.AutomaticReconciliationEnabled
    //        };
    //    }

    //    /// <summary>
    //    /// Return shape name string from stroke collection
    //    /// </summary>
    //    /// <param name="strokeCollection"></param>
    //    /// <returns></returns>
    //    public InkDrawingNode Recognition(StrokeCollection strokeCollection)
    //    {
    //        if (strokeCollection == null)
    //        {
    //            //MessageBox.Show("dddddd");
    //            return null;
    //        }

    //        InkDrawingNode result = null;
    //        try
    //        {
    //            this._inkAnalyzer.AddStrokes(strokeCollection);
    //            if (this._inkAnalyzer.Analyze().Successful)
    //            {
    //                result = _internalAnalyzer(this._inkAnalyzer);
    //                this._inkAnalyzer.RemoveStrokes(strokeCollection);
    //            }
    //        }
    //        catch (System.Exception ex)
    //        {
    //            //result = ex.Message;
    //            System.Diagnostics.Debug.WriteLine(ex.Message);
    //        }

    //        return result;
    //    }

    //    /// <summary>
    //    /// Analyze strokes and return corresponding shape string
    //    /// Generate the corresponding Shape based on the returned string
    //    /// </summary>
    //    /// <param name="ink"></param>
    //    /// <returns></returns>
    //    private InkDrawingNode _internalAnalyzer(InkAnalyzer ink)
    //    {
    //        try
    //        {
    //            ContextNodeCollection nodecollections = ink.FindNodesOfType(ContextNodeType.InkDrawing);
    //            foreach (ContextNode node in nodecollections)
    //            {
    //                InkDrawingNode drawingNode = node as InkDrawingNode;
    //                if (drawingNode != null)
    //                {
    //                    return drawingNode;//.GetShapeName();
    //                }
    //            }
    //        }
    //        catch (System.Exception ex)
    //        {
    //            System.Diagnostics.Debug.WriteLine(ex.Message);
    //        }

    //        return null;
    //    }


    //    private static ShapeRecogniser instance = null;
    //    public static ShapeRecogniser Instance
    //    {
    //        get
    //        {
    //            return instance == null ? (instance = new ShapeRecogniser()) : instance;
    //        }
    //    }
    //}


    //Used to auto-control position of other shapes relative to circle

    public class Circle
    {
        public Circle(Point centroid, double r, Stroke stroke)
        {
            Centroid = centroid;
            R = r;
            Stroke = stroke;
        }

        public Point Centroid { get; set; }

        public double R { get; set; }

        public Stroke Stroke { get; set; }
    }

    public enum GeometricShapeKind
    {
        None,
        Line,
        Triangle,
        Quadrilateral,
        Ellipse
    }

    public class GeometricShapeResult
    {
        public GeometricShapeKind Kind { get; set; } = GeometricShapeKind.None;

        /// <summary>Corner points in drawing order. Closed shapes do not repeat the first point.</summary>
        public List<Point> Points { get; } = new List<Point>();

        public Point Center { get; set; }

        public double RadiusX { get; set; }

        public double RadiusY { get; set; }

        public double RotationDegrees { get; set; }

        public bool IsCircle { get; set; }

        public bool IsSquare { get; set; }
    }

    /// <summary>
    /// Fully managed geometric recognizer. It handles the cases the InkAnalyzer cannot
    /// (straight lines) and acts as a fallback when the native analyzer is unavailable.
    /// Everything it returns is already regularized: right angles are square, equal sides
    /// are made equal and almost horizontal / vertical / 45 degree edges are snapped.
    /// </summary>
    public static class GeometricInkRecognizer
    {
        /// <summary>Shortest chord that may be turned into a straight line.</summary>
        public const double MinLineLength = 100;

        /// <summary>Shortest bounding box edge that may be turned into a closed shape.</summary>
        public const double MinShapeSize = 90;

        private const double LineStraightnessTolerance = 0.042;
        private const double EllipseFitTolerance = 0.10;
        private const double AngleSnapDegrees = 6.0;

        /// <summary>
        /// Removes the tilt of a polygon so it ends up sitting at 0 degrees.
        /// The tilt is the length weighted circular mean of all edge angles folded into
        /// -45..45 degrees, so a rectangle drawn 7 degrees off comes out perfectly straight.
        /// </summary>
        public static List<Point> MakeUpright(IList<Point> corners)
        {
            if (corners == null || corners.Count < 3) return corners == null ? null : new List<Point>(corners);

            double sumSin = 0, sumCos = 0;
            for (int i = 0; i < corners.Count; i++)
            {
                Point a = corners[i], b = corners[(i + 1) % corners.Count];
                double length = Distance(a, b);
                if (length < 1e-6) continue;
                double angle = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
                double folded = angle - Math.Round(angle / 90) * 90; // -45..45
                // Multiplying by 4 makes the 90 degree periodicity a full circle, so the
                // average does not break down between +44 and -44 degrees.
                sumSin += Math.Sin(folded * 4 * Math.PI / 180) * length;
                sumCos += Math.Cos(folded * 4 * Math.PI / 180) * length;
            }

            double tilt = Math.Atan2(sumSin, sumCos) * 180 / Math.PI / 4;
            var result = new List<Point>(corners);
            if (Math.Abs(tilt) < 0.01) return result;

            Point center = Centroid(corners);
            var matrix = new Matrix();
            matrix.RotateAt(-tilt, center.X, center.Y);
            for (int i = 0; i < result.Count; i++) result[i] = matrix.Transform(result[i]);
            return result;
        }

        /// <summary>
        /// Straightens a shape by putting its most horizontal edge exactly on the horizontal.
        /// This is what a triangle needs: averaging all edges would tilt the base instead.
        /// </summary>
        public static List<Point> AlignFlattestEdgeToHorizontal(IList<Point> corners)
        {
            if (corners == null || corners.Count < 3) return corners == null ? null : new List<Point>(corners);

            double tilt = 0;
            double best = double.MaxValue;
            for (int i = 0; i < corners.Count; i++)
            {
                Point a = corners[i], b = corners[(i + 1) % corners.Count];
                if (Distance(a, b) < 1e-6) continue;
                double angle = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
                double folded = angle - Math.Round(angle / 180) * 180; // -90..90
                if (Math.Abs(folded) < best)
                {
                    best = Math.Abs(folded);
                    tilt = folded;
                }
            }

            var result = new List<Point>(corners);
            if (Math.Abs(tilt) < 0.01) return result;

            Point center = Centroid(corners);
            var matrix = new Matrix();
            matrix.RotateAt(-tilt, center.X, center.Y);
            for (int i = 0; i < result.Count; i++) result[i] = matrix.Transform(result[i]);
            return result;
        }

        /// <summary>Turns four corners into a perfectly axis aligned rectangle.</summary>
        public static List<Point> MakeAxisAlignedRectangle(IList<Point> corners, bool forceSquare)
        {
            List<Point> upright = MakeUpright(corners);
            if (upright == null || upright.Count < 3) return upright;

            Rect bounds = GetBounds(upright);
            double halfWidth = bounds.Width / 2;
            double halfHeight = bounds.Height / 2;
            if (forceSquare)
            {
                double half = (halfWidth + halfHeight) / 2;
                halfWidth = half;
                halfHeight = half;
            }

            double cx = bounds.X + bounds.Width / 2;
            double cy = bounds.Y + bounds.Height / 2;
            return new List<Point>
            {
                new Point(cx - halfWidth, cy - halfHeight),
                new Point(cx + halfWidth, cy - halfHeight),
                new Point(cx + halfWidth, cy + halfHeight),
                new Point(cx - halfWidth, cy + halfHeight)
            };
        }

        public static GeometricShapeResult Recognize(Stroke stroke, bool includeClosedShapes = true, bool upright = false)
        {
            var none = new GeometricShapeResult();
            if (stroke == null) return none;

            List<Point> points = Simplify(stroke);
            if (points.Count < 4) return none;

            Rect bounds = GetBounds(points);
            double diagonal = Math.Sqrt(bounds.Width * bounds.Width + bounds.Height * bounds.Height);
            if (diagonal < 1) return none;

            double pathLength = GetPathLength(points);
            double chord = Distance(points[0], points[points.Count - 1]);
            bool isClosed = pathLength > diagonal * 1.4 &&
                            chord <= Math.Max(pathLength * 0.22, diagonal * 0.16);

            if (!isClosed)
            {
                if (chord < MinLineLength || pathLength > chord * 1.07) return none;
                if (MaxDeviationFromLine(points, points[0], points[points.Count - 1]) / chord > LineStraightnessTolerance)
                    return none;

                var line = new GeometricShapeResult { Kind = GeometricShapeKind.Line };
                Point[] snapped = SnapSegment(points[0], points[points.Count - 1]);
                line.Points.Add(snapped[0]);
                line.Points.Add(snapped[1]);
                return line;
            }

            if (!includeClosedShapes) return none;
            if (bounds.Width < MinShapeSize && bounds.Height < MinShapeSize) return none;

            GeometricShapeResult ellipse = TryEllipse(points, bounds);
            if (ellipse != null) return ellipse;

            List<Point> corners = FindCorners(points, diagonal);
            if (corners.Count == 3) return RegularizeTriangle(corners, upright);
            if (corners.Count == 4) return RegularizeQuadrilateral(corners, upright);
            return none;
        }

        #region Shape fitting

        private static GeometricShapeResult TryEllipse(List<Point> points, Rect bounds)
        {
            double cx = bounds.X + bounds.Width / 2;
            double cy = bounds.Y + bounds.Height / 2;
            double rx = Math.Max(bounds.Width / 2, 1);
            double ry = Math.Max(bounds.Height / 2, 1);

            double error = 0;
            foreach (Point p in points)
            {
                double dx = (p.X - cx) / rx;
                double dy = (p.Y - cy) / ry;
                error += Math.Abs(Math.Sqrt(dx * dx + dy * dy) - 1);
            }
            error /= points.Count;
            if (error > EllipseFitTolerance) return null;

            var result = new GeometricShapeResult
            {
                Kind = GeometricShapeKind.Ellipse,
                Center = new Point(cx, cy),
                RadiusX = rx,
                RadiusY = ry
            };

            if (Math.Abs(rx - ry) / Math.Max(rx, ry) <= 0.12)
            {
                double r = (rx + ry) / 2;
                result.RadiusX = r;
                result.RadiusY = r;
                result.IsCircle = true;
            }
            return result;
        }

        private static GeometricShapeResult RegularizeTriangle(List<Point> corners, bool upright)
        {
            var result = new GeometricShapeResult { Kind = GeometricShapeKind.Triangle };

            double s0 = Distance(corners[0], corners[1]);
            double s1 = Distance(corners[1], corners[2]);
            double s2 = Distance(corners[2], corners[0]);
            double longest = Math.Max(s0, Math.Max(s1, s2));
            double shortest = Math.Min(s0, Math.Min(s1, s2));

            List<Point> shape;
            if (longest > 0 && (longest - shortest) / longest <= 0.16)
            {
                // Near equilateral: rebuild it exactly around the centroid.
                Point c = Centroid(corners);
                double radius = (Distance(c, corners[0]) + Distance(c, corners[1]) + Distance(c, corners[2])) / 3;
                double start = Math.Atan2(corners[0].Y - c.Y, corners[0].X - c.X);
                bool clockwise = SignedArea(corners) < 0;
                double step = (clockwise ? -1 : 1) * 2 * Math.PI / 3;

                shape = new List<Point>();
                for (int i = 0; i < 3; i++)
                {
                    double a = start + step * i;
                    shape.Add(new Point(c.X + radius * Math.Cos(a), c.Y + radius * Math.Sin(a)));
                }
            }
            else
            {
                shape = new List<Point>(corners);
            }

            if (upright) shape = AlignFlattestEdgeToHorizontal(shape);
            SnapPolygonEdges(shape);
            result.Points.AddRange(shape);
            return result;
        }

        private static GeometricShapeResult RegularizeQuadrilateral(List<Point> corners, bool upright)
        {
            var result = new GeometricShapeResult { Kind = GeometricShapeKind.Quadrilateral };

            bool isRectangle = true;
            for (int i = 0; i < 4; i++)
            {
                double angle = InteriorAngle(corners[(i + 3) % 4], corners[i], corners[(i + 1) % 4]);
                if (Math.Abs(angle - 90) > 14) { isRectangle = false; break; }
            }

            if (!isRectangle)
            {
                var shape = upright ? MakeUpright(corners) : new List<Point>(corners);
                SnapPolygonEdges(shape);
                result.Points.AddRange(shape);
                return result;
            }

            // Average both pairs of opposite edges to get a clean orthogonal frame.
            Vector u = (corners[1] - corners[0]) + (corners[2] - corners[3]);
            Vector v = (corners[3] - corners[0]) + (corners[2] - corners[1]);
            if (u.Length < 1e-6 || v.Length < 1e-6)
            {
                result.Points.AddRange(corners);
                return result;
            }
            u.Normalize();
            v -= u * (v * u);
            if (v.Length < 1e-6)
            {
                result.Points.AddRange(corners);
                return result;
            }
            v.Normalize();

            double angleDegrees = Math.Atan2(u.Y, u.X) * 180 / Math.PI;
            double snappedAngle = Math.Round(angleDegrees / 90) * 90;
            // "upright" always straightens the rectangle, otherwise only a small tilt is fixed.
            if (upright || Math.Abs(angleDegrees - snappedAngle) <= AngleSnapDegrees)
            {
                double rad = snappedAngle * Math.PI / 180;
                u = new Vector(Math.Cos(rad), Math.Sin(rad));
                v = new Vector(-u.Y, u.X) * (((corners[3] - corners[0]) * new Vector(-u.Y, u.X)) >= 0 ? 1 : -1);
            }

            Point center = Centroid(corners);
            double halfU = 0, halfV = 0;
            foreach (Point p in corners)
            {
                Vector d = p - center;
                halfU += Math.Abs(d * u);
                halfV += Math.Abs(d * v);
            }
            halfU /= 4;
            halfV /= 4;

            if (Math.Abs(halfU - halfV) / Math.Max(halfU, halfV) <= 0.12)
            {
                double half = (halfU + halfV) / 2;
                halfU = half;
                halfV = half;
                result.IsSquare = true;
            }

            result.Points.Add(center - u * halfU - v * halfV);
            result.Points.Add(center + u * halfU - v * halfV);
            result.Points.Add(center + u * halfU + v * halfV);
            result.Points.Add(center - u * halfU + v * halfV);
            return result;
        }

        #endregion

        #region Geometry helpers

        private static List<Point> Simplify(Stroke stroke)
        {
            var points = new List<Point>();
            foreach (StylusPoint sp in stroke.StylusPoints)
            {
                Point p = sp.ToPoint();
                if (points.Count == 0 || Distance(points[points.Count - 1], p) >= 1.0) points.Add(p);
            }
            return points;
        }

        private static Rect GetBounds(List<Point> points)
        {
            double minX = points[0].X, maxX = points[0].X, minY = points[0].Y, maxY = points[0].Y;
            foreach (Point p in points)
            {
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
            }
            return new Rect(minX, minY, maxX - minX, maxY - minY);
        }

        private static double GetPathLength(List<Point> points)
        {
            double length = 0;
            for (int i = 1; i < points.Count; i++) length += Distance(points[i - 1], points[i]);
            return length;
        }

        private static double Distance(Point a, Point b)
        {
            double dx = a.X - b.X, dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        private static Point Centroid(IList<Point> points)
        {
            double x = 0, y = 0;
            foreach (Point p in points) { x += p.X; y += p.Y; }
            return new Point(x / points.Count, y / points.Count);
        }

        private static double SignedArea(IList<Point> points)
        {
            double area = 0;
            for (int i = 0; i < points.Count; i++)
            {
                Point a = points[i];
                Point b = points[(i + 1) % points.Count];
                area += a.X * b.Y - b.X * a.Y;
            }
            return area / 2;
        }

        private static double PointToLineDistance(Point p, Point a, Point b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-9) return Distance(p, a);
            return Math.Abs((p.X - a.X) * dy - (p.Y - a.Y) * dx) / len;
        }

        private static double MaxDeviationFromLine(List<Point> points, Point a, Point b)
        {
            double max = 0;
            foreach (Point p in points)
            {
                double d = PointToLineDistance(p, a, b);
                if (d > max) max = d;
            }
            return max;
        }

        private static double InteriorAngle(Point previous, Point vertex, Point next)
        {
            Vector a = previous - vertex;
            Vector b = next - vertex;
            if (a.Length < 1e-9 || b.Length < 1e-9) return 180;
            double cos = (a * b) / (a.Length * b.Length);
            cos = Math.Max(-1, Math.Min(1, cos));
            return Math.Acos(cos) * 180 / Math.PI;
        }

        /// <summary>Snaps a segment to horizontal, vertical or 45 degrees when it is already close.</summary>
        private static Point[] SnapSegment(Point a, Point b)
        {
            double angle = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
            double snapped = Math.Round(angle / 45) * 45;
            if (Math.Abs(angle - snapped) > AngleSnapDegrees) return new[] { a, b };

            Point center = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            double half = Distance(a, b) / 2;
            double rad = snapped * Math.PI / 180;
            var direction = new Vector(Math.Cos(rad), Math.Sin(rad));
            return new[] { center - direction * half, center + direction * half };
        }

        /// <summary>Pulls almost horizontal / vertical polygon edges onto the axis.</summary>
        private static void SnapPolygonEdges(List<Point> polygon)
        {
            for (int i = 0; i < polygon.Count; i++)
            {
                int j = (i + 1) % polygon.Count;
                Point a = polygon[i], b = polygon[j];
                double dx = Math.Abs(a.X - b.X), dy = Math.Abs(a.Y - b.Y);
                double length = Distance(a, b);
                if (length < 1e-6) continue;

                double threshold = Math.Tan(AngleSnapDegrees * Math.PI / 180);
                if (dy / length < threshold && dx > dy)
                {
                    double mid = (a.Y + b.Y) / 2;
                    a.Y = mid;
                    b.Y = mid;
                }
                else if (dx / length < threshold && dy > dx)
                {
                    double mid = (a.X + b.X) / 2;
                    a.X = mid;
                    b.X = mid;
                }
                polygon[i] = a;
                polygon[j] = b;
            }
        }

        #endregion

        #region Corner detection

        private static List<Point> FindCorners(List<Point> points, double diagonal)
        {
            var closed = new List<Point>(points);
            if (Distance(closed[0], closed[closed.Count - 1]) > 1) closed.Add(closed[0]);

            List<Point> corners = ReducePolyline(closed, diagonal * 0.045);
            if (corners.Count > 1 && Distance(corners[0], corners[corners.Count - 1]) < 1e-6)
                corners.RemoveAt(corners.Count - 1);

            // Merge corners that ended up on top of each other.
            double mergeDistance = diagonal * 0.09;
            bool merged = true;
            while (merged && corners.Count > 3)
            {
                merged = false;
                for (int i = 0; i < corners.Count; i++)
                {
                    int j = (i + 1) % corners.Count;
                    if (Distance(corners[i], corners[j]) < mergeDistance)
                    {
                        var mid = new Point((corners[i].X + corners[j].X) / 2, (corners[i].Y + corners[j].Y) / 2);
                        corners[i] = mid;
                        corners.RemoveAt(j);
                        merged = true;
                        break;
                    }
                }
            }

            // Drop vertices that are practically on a straight edge.
            bool removed = true;
            while (removed && corners.Count > 3)
            {
                removed = false;
                for (int i = 0; i < corners.Count; i++)
                {
                    double angle = InteriorAngle(corners[(i + corners.Count - 1) % corners.Count], corners[i], corners[(i + 1) % corners.Count]);
                    if (angle > 168)
                    {
                        corners.RemoveAt(i);
                        removed = true;
                        break;
                    }
                }
            }

            return corners;
        }

        /// <summary>Ramer-Douglas-Peucker polyline reduction.</summary>
        private static List<Point> ReducePolyline(List<Point> points, double epsilon)
        {
            if (points.Count < 3) return new List<Point>(points);

            double maxDistance = 0;
            int index = 0;
            for (int i = 1; i < points.Count - 1; i++)
            {
                double d = PointToLineDistance(points[i], points[0], points[points.Count - 1]);
                if (d > maxDistance)
                {
                    maxDistance = d;
                    index = i;
                }
            }

            if (maxDistance <= epsilon)
                return new List<Point> { points[0], points[points.Count - 1] };

            List<Point> left = ReducePolyline(points.GetRange(0, index + 1), epsilon);
            List<Point> right = ReducePolyline(points.GetRange(index, points.Count - index), epsilon);
            left.RemoveAt(left.Count - 1);
            left.AddRange(right);
            return left;
        }

        #endregion
    }
}
