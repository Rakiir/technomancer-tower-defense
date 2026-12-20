using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>Buckets road segments into a coarse grid for fast distance-to-road queries.</summary>
    public sealed class RoadSpatialIndex
    {
        private readonly RoadPath _road;
        private readonly float _cell;
        private readonly int _cols, _rows;
        private readonly float _originX, _originY;
        private readonly List<int>[] _buckets;

        public RoadSpatialIndex(RoadPath road, Rect2 bounds, float cellSize = 1f)
        {
            _road = road;
            _cell = cellSize;
            // Pad bounds so off-field entry/exit segments are indexed too.
            _originX = bounds.xMin - 2f;
            _originY = bounds.yMin - 2f;
            _cols = (int)Math.Ceiling((bounds.Width + 4f) / cellSize) + 1;
            _rows = (int)Math.Ceiling((bounds.Height + 4f) / cellSize) + 1;
            _buckets = new List<int>[_cols * _rows];
            for (int i = 0; i < road.PointCount - 1; i++)
            {
                Vec2 a = road.Point(i), b = road.Point(i + 1);
                int c0 = CellX(Math.Min(a.x, b.x)), c1 = CellX(Math.Max(a.x, b.x));
                int r0 = CellY(Math.Min(a.y, b.y)), r1 = CellY(Math.Max(a.y, b.y));
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                    {
                        int idx = r * _cols + c;
                        if (_buckets[idx] == null) _buckets[idx] = new List<int>(8);
                        _buckets[idx].Add(i);
                    }
            }
        }

        private int CellX(float x) => MathUtil.Clamp((int)Math.Floor((x - _originX) / _cell), 0, _cols - 1);
        private int CellY(float y) => MathUtil.Clamp((int)Math.Floor((y - _originY) / _cell), 0, _rows - 1);

        /// <summary>
        /// Distance from p to the road centre line, exact when the result is below maxDistance;
        /// otherwise returns maxDistance.
        /// </summary>
        public float DistanceToRoad(Vec2 p, float maxDistance)
        {
            float best = maxDistance;
            int c0 = CellX(p.x - maxDistance), c1 = CellX(p.x + maxDistance);
            int r0 = CellY(p.y - maxDistance), r1 = CellY(p.y + maxDistance);
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    var list = _buckets[r * _cols + c];
                    if (list == null) continue;
                    for (int k = 0; k < list.Count; k++)
                    {
                        int i = list[k];
                        float d = MathUtil.DistancePointSegment(p, _road.Point(i), _road.Point(i + 1));
                        if (d < best) best = d;
                    }
                }
            return best;
        }
    }
}
