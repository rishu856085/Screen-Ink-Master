using Ink_Canvas.Helpers;
using System.Collections.Generic;
using System.Windows;
using Xunit;

namespace Ink_Canvas.Tests
{
    public class LassoEraserGeometryTests
    {
        private static readonly Point[] Square =
        {
            new Point(0, 0),
            new Point(10, 0),
            new Point(10, 10),
            new Point(0, 10)
        };

        [Fact]
        public void PointInside_IsSelected()
        {
            Assert.True(LassoEraserGeometry.ContainsPointOrBoundary(Square, new Point(5, 5)));
        }

        [Fact]
        public void PointOnBoundary_IsSelected()
        {
            Assert.True(LassoEraserGeometry.ContainsPointOrBoundary(Square, new Point(10, 4)));
        }

        [Fact]
        public void PointOutside_IsNotSelected()
        {
            Assert.False(LassoEraserGeometry.ContainsPointOrBoundary(Square, new Point(11, 4)));
        }

        [Fact]
        public void AnyCapturedSampleInside_RemovesStroke()
        {
            var stroke = new[] { new Point(-3, 5), new Point(5, 5), new Point(15, 5) };
            Assert.True(LassoEraserGeometry.StrokeHasAnySampleInside(
                stroke, new Rect(-3, 5, 18, 0), Square,
                LassoEraserGeometry.GetBounds(Square)));
        }

        [Fact]
        public void SparseCrossingWithNoSampleInside_PreservesReferenceBehavior()
        {
            var stroke = new[] { new Point(-3, 5), new Point(15, 5) };
            Assert.False(LassoEraserGeometry.StrokeHasAnySampleInside(
                stroke, new Rect(-3, 5, 18, 0), Square,
                LassoEraserGeometry.GetBounds(Square)));
        }


        [Fact]
        public void CollinearPath_HasNoUsableArea()
        {
            var line = new[] { new Point(0, 0), new Point(5, 0), new Point(10, 0) };
            Assert.False(LassoEraserGeometry.HasUsableArea(line));
        }

        [Fact]
        public void DistantBounds_AreRejected()
        {
            var stroke = new[] { new Point(100, 100) };
            Assert.False(LassoEraserGeometry.StrokeHasAnySampleInside(
                stroke, new Rect(100, 100, 1, 1), Square,
                LassoEraserGeometry.GetBounds(Square)));
        }
    }
}
