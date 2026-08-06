using System.Linq;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using ScreenInkMaster.Helpers;
using Xunit;

namespace ScreenInkMaster.Tests
{
    public class GeometricInkRecognizerTests
    {
        private static Stroke BuildStroke(params Point[] points)
        {
            var stylusPoints = new StylusPointCollection(points.Select(p => new StylusPoint(p.X, p.Y, 0.5f)));
            return new Stroke(stylusPoints);
        }

        [Fact]
        public void RecognizeLine_ReturnsLine()
        {
            var stroke = BuildStroke(
                new Point(100, 200),
                new Point(250, 205),
                new Point(400, 210),
                new Point(550, 215),
                new Point(700, 220));
            var result = GeometricInkRecognizer.Recognize(stroke, includeClosedShapes: true, upright: false);
            Assert.Equal(GeometricShapeKind.Line, result.Kind);
        }

        [Fact]
        public void RecognizeRectangle_ReturnsQuadrilateral()
        {
            var stroke = BuildClosedRectangle(120, 120, 320, 280);
            var result = GeometricInkRecognizer.Recognize(stroke, includeClosedShapes: true, upright: true);
            Assert.Equal(GeometricShapeKind.Quadrilateral, result.Kind);
            Assert.Equal(4, result.Points.Count);
        }

        [Fact]
        public void RecognizeSquare_IsSquareFlag()
        {
            var stroke = BuildClosedRectangle(100, 100, 300, 300);
            var result = GeometricInkRecognizer.Recognize(stroke, includeClosedShapes: true, upright: true);
            Assert.Equal(GeometricShapeKind.Quadrilateral, result.Kind);
            Assert.True(result.IsSquare);
        }

        [Fact]
        public void RecognizeTriangle_ReturnsTriangle()
        {
            var points = new[]
            {
                new Point(200, 120),
                new Point(360, 320),
                new Point(80, 320),
                new Point(200, 120)
            };
            var stroke = BuildStroke(points);
            var result = GeometricInkRecognizer.Recognize(stroke, includeClosedShapes: true, upright: true);
            Assert.Equal(GeometricShapeKind.Triangle, result.Kind);
        }

        [Fact]
        public void RecognizeCircle_ReturnsEllipseWithCircleFlag()
        {
            var stroke = BuildClosedCircle(new Point(250, 250), 120);
            var result = GeometricInkRecognizer.Recognize(stroke, includeClosedShapes: true, upright: false);
            Assert.Equal(GeometricShapeKind.Ellipse, result.Kind);
            Assert.True(result.IsCircle);
        }

        [Fact]
        public void RecognizeEllipse_ReturnsEllipse()
        {
            var stroke = BuildClosedEllipse(new Point(260, 240), 140, 80);
            var result = GeometricInkRecognizer.Recognize(stroke, includeClosedShapes: true, upright: false);
            Assert.Equal(GeometricShapeKind.Ellipse, result.Kind);
            Assert.False(result.IsCircle);
        }

        [Fact]
        public void MinimumSizeRejection_ReturnsNone()
        {
            var stroke = BuildClosedRectangle(10, 10, 40, 40);
            var result = GeometricInkRecognizer.Recognize(stroke, includeClosedShapes: true, upright: false);
            Assert.Equal(GeometricShapeKind.None, result.Kind);
        }

        [Fact]
        public void ScribbleRejection_ReturnsNone()
        {
            var stroke = BuildStroke(
                new Point(100, 100), new Point(140, 180), new Point(180, 120),
                new Point(220, 200), new Point(260, 130), new Point(300, 210));
            var result = GeometricInkRecognizer.Recognize(stroke, includeClosedShapes: true, upright: false);
            Assert.Equal(GeometricShapeKind.None, result.Kind);
        }

        [Fact]
        public void UprightOptionAlignsRectangle()
        {
            var stroke = BuildClosedRectangle(100, 140, 360, 320);
            var result = GeometricInkRecognizer.Recognize(stroke, includeClosedShapes: true, upright: true);
            Assert.Equal(GeometricShapeKind.Quadrilateral, result.Kind);
            Assert.True(result.Points.Count >= 4);
        }

        [Fact]
        public void InkRecognizeHelper_IsAlwaysAvailable()
        {
            Assert.True(InkRecognizeHelper.IsAvailable);
        }

        [Fact]
        public void NullStroke_DoesNotThrow()
        {
            var ex = Record.Exception(() => InkRecognizeHelper.RecognizeShape(null));
            Assert.Null(ex);
        }

        private static Stroke BuildClosedRectangle(double x1, double y1, double x2, double y2)
        {
            return BuildStroke(
                new Point(x1, y1),
                new Point(x2, y1),
                new Point(x2, y2),
                new Point(x1, y2),
                new Point(x1, y1));
        }

        private static Stroke BuildClosedCircle(Point center, double radius)
        {
            var points = new Point[36];
            for (int i = 0; i <= 35; i++)
            {
                double angle = i * (2 * System.Math.PI / 35);
                points[i] = new Point(center.X + radius * System.Math.Cos(angle), center.Y + radius * System.Math.Sin(angle));
            }
            return BuildStroke(points);
        }

        private static Stroke BuildClosedEllipse(Point center, double rx, double ry)
        {
            var points = new Point[36];
            for (int i = 0; i <= 35; i++)
            {
                double angle = i * (2 * System.Math.PI / 35);
                points[i] = new Point(center.X + rx * System.Math.Cos(angle), center.Y + ry * System.Math.Sin(angle));
            }
            return BuildStroke(points);
        }
    }
}
