using System.Collections.Generic;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Unit quads (0..1 on X, -0.5..0.5 on Y) in solid colours, for bars.</summary>
    public static class QuadMeshes
    {
        private static readonly Dictionary<Color32, Mesh> Cache = new Dictionary<Color32, Mesh>();

        public static Mesh Get(Color color)
        {
            Color32 key = color;
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            var b = new NeonMeshBuilder();
            b.AddRect(new Rect(0f, -0.5f, 1f, 1f), color);
            m = b.ToMesh(null, "Quad");
            Cache[key] = m;
            return m;
        }
    }
}
