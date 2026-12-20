using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>
    /// Uniform spatial hash of live enemies, rebuilt once per simulation step.
    /// Lets towers and projectiles query nearby enemies without scanning the full list.
    /// </summary>
    public sealed class EnemyGrid
    {
        private readonly float _cell;
        private readonly float _originX, _originY;
        private readonly int _cols, _rows;
        private readonly List<Enemy>[] _cells;

        public EnemyGrid(Rect2 field, float cellSize)
        {
            _cell = cellSize;
            _originX = field.xMin - 2f;
            _originY = field.yMin - 2f;
            _cols = (int)Math.Ceiling((field.Width + 4f) / cellSize);
            _rows = (int)Math.Ceiling((field.Height + 4f) / cellSize);
            _cells = new List<Enemy>[_cols * _rows];
            for (int i = 0; i < _cells.Length; i++) _cells[i] = new List<Enemy>(8);
        }

        private int Col(float x) => MathUtil.Clamp((int)Math.Floor((x - _originX) / _cell), 0, _cols - 1);
        private int Row(float y) => MathUtil.Clamp((int)Math.Floor((y - _originY) / _cell), 0, _rows - 1);

        public void Rebuild(List<Enemy> enemies)
        {
            for (int i = 0; i < _cells.Length; i++) _cells[i].Clear();
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!e.IsAlive) continue;
                _cells[Row(e.Position.y) * _cols + Col(e.Position.x)].Add(e);
            }
        }

        /// <summary>Adds every live enemy whose body overlaps the circle to <paramref name="results"/>.</summary>
        public void QueryCircle(Vec2 center, float radius, List<Enemy> results)
        {
            const float maxEnemyRadius = 0.5f;
            float r = radius + maxEnemyRadius;
            int c0 = Col(center.x - r), c1 = Col(center.x + r);
            int r0 = Row(center.y - r), r1 = Row(center.y + r);
            for (int row = r0; row <= r1; row++)
                for (int col = c0; col <= c1; col++)
                {
                    var list = _cells[row * _cols + col];
                    for (int k = 0; k < list.Count; k++)
                    {
                        var e = list[k];
                        if (!e.IsAlive) continue;
                        float reach = radius + e.Radius;
                        if (Vec2.SqrDistance(center, e.Position) <= reach * reach) results.Add(e);
                    }
                }
        }

        /// <summary>Adds live enemies inside the axis-aligned box spanned by a and b (expanded by pad).</summary>
        public void QueryBox(Vec2 a, Vec2 b, float pad, List<Enemy> results)
        {
            const float maxEnemyRadius = 0.5f;
            pad += maxEnemyRadius;
            int c0 = Col(Math.Min(a.x, b.x) - pad), c1 = Col(Math.Max(a.x, b.x) + pad);
            int r0 = Row(Math.Min(a.y, b.y) - pad), r1 = Row(Math.Max(a.y, b.y) + pad);
            for (int row = r0; row <= r1; row++)
                for (int col = c0; col <= c1; col++)
                {
                    var list = _cells[row * _cols + col];
                    for (int k = 0; k < list.Count; k++)
                        if (list[k].IsAlive) results.Add(list[k]);
                }
        }
    }
}
