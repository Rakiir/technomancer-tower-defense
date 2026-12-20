using System.Collections.Generic;
using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Builds glowing "neon" vector meshes: every stroke gets a bright core and a soft glow falloff
    /// encoded in vertex colours. Designed for additive blending on a dark background.
    /// </summary>
    public sealed class NeonMeshBuilder
    {
        private readonly List<Vector3> _v = new List<Vector3>(1024);
        private readonly List<Color32> _c = new List<Color32>(1024);
        private readonly List<int> _t = new List<int>(2048);
        private readonly List<Vector2> _pts = new List<Vector2>(128);
        private readonly List<Vector2> _normals = new List<Vector2>(128);

        public void Clear()
        {
            _v.Clear(); _c.Clear(); _t.Clear();
        }

        public int VertexCount => _v.Count;

        /// <summary>Adds a polyline with a core of <paramref name="width"/> and glow extending <paramref name="glow"/> beyond it.</summary>
        public void AddStroke(IList<Vector2> pts, bool closed, float width, Color core, Color glow, float glowWidth)
        {
            int n = pts.Count;
            if (n < 2) return;
            _normals.Clear();
            float half = width * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vector2 prev, next;
                bool hasPrev = closed || i > 0, hasNext = closed || i < n - 1;
                prev = pts[(i - 1 + n) % n];
                next = pts[(i + 1) % n];
                Vector2 cur = pts[i];
                Vector2 dIn = hasPrev ? (cur - prev).normalized : (next - cur).normalized;
                Vector2 dOut = hasNext ? (next - cur).normalized : dIn;
                Vector2 nIn = new Vector2(-dIn.y, dIn.x), nOut = new Vector2(-dOut.y, dOut.x);
                Vector2 m = (nIn + nOut);
                if (m.sqrMagnitude < 1e-6f) m = nIn; else m.Normalize();
                float dot = Vector2.Dot(m, nIn);
                float scale = dot > 0.5f ? 1f / dot : 2f; // miter limit
                _normals.Add(m * scale);
            }

            int baseIndex = _v.Count;
            Color32 coreC = core;
            Color32 glowC = glow;
            Color32 clear = new Color(glow.r, glow.g, glow.b, 0f);
            for (int i = 0; i < n; i++)
            {
                Vector2 p = pts[i];
                Vector2 nm = _normals[i];
                // Rows: outerL, glowL, coreL, coreR, glowR, outerR
                _v.Add(p + nm * (half + glowWidth)); _c.Add(clear);
                _v.Add(p + nm * half); _c.Add(glowC);
                _v.Add(p + nm * half); _c.Add(coreC);
                _v.Add(p - nm * half); _c.Add(coreC);
                _v.Add(p - nm * half); _c.Add(glowC);
                _v.Add(p - nm * (half + glowWidth)); _c.Add(clear);
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int a = baseIndex + i * 6;
                int b = baseIndex + ((i + 1) % n) * 6;
                Quad(a + 0, a + 1, b + 1, b + 0); // glow left
                Quad(a + 2, a + 3, b + 3, b + 2); // core
                Quad(a + 4, a + 5, b + 5, b + 4); // glow right
            }
        }

        private void Quad(int a, int b, int c, int d)
        {
            _t.Add(a); _t.Add(b); _t.Add(c);
            _t.Add(a); _t.Add(c); _t.Add(d);
        }

        /// <summary>Adds a filled disc with radial fade, plus an optional outer halo.</summary>
        public void AddDisc(Vector2 center, float radius, Color centerColor, Color edgeColor, float halo = 0f, int segments = 24)
        {
            int c = _v.Count;
            _v.Add(center); _c.Add(centerColor);
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                _v.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                _c.Add(edgeColor);
            }
            for (int i = 0; i < segments; i++)
            {
                _t.Add(c); _t.Add(c + 1 + i); _t.Add(c + 1 + (i + 1) % segments);
            }
            if (halo > 0f)
            {
                int ring = _v.Count;
                Color32 clear = new Color(edgeColor.r, edgeColor.g, edgeColor.b, 0f);
                for (int i = 0; i < segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    _v.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + halo));
                    _c.Add(clear);
                }
                for (int i = 0; i < segments; i++)
                {
                    int i0 = c + 1 + i, i1 = c + 1 + (i + 1) % segments;
                    int o0 = ring + i, o1 = ring + (i + 1) % segments;
                    Quad(i0, o0, o1, i1);
                }
            }
        }

        public void AddTriangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            Color32 col = color;
            _c.Add(col); _c.Add(col); _c.Add(col);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        /// <summary>Axis aligned filled rectangle (for UI panels, bars).</summary>
        public void AddRect(Rect r, Color color)
        {
            int b = _v.Count;
            _v.Add(new Vector3(r.xMin, r.yMin)); _v.Add(new Vector3(r.xMin, r.yMax));
            _v.Add(new Vector3(r.xMax, r.yMax)); _v.Add(new Vector3(r.xMax, r.yMin));
            Color32 c = color;
            _c.Add(c); _c.Add(c); _c.Add(c); _c.Add(c);
            Quad(b, b + 1, b + 2, b + 3);
        }

        /// <summary>Vertical gradient rectangle.</summary>
        public void AddGradientRect(Rect r, Color bottom, Color top)
        {
            int b = _v.Count;
            _v.Add(new Vector3(r.xMin, r.yMin)); _v.Add(new Vector3(r.xMin, r.yMax));
            _v.Add(new Vector3(r.xMax, r.yMax)); _v.Add(new Vector3(r.xMax, r.yMin));
            _c.Add(bottom); _c.Add(top); _c.Add(top); _c.Add(bottom);
            Quad(b, b + 1, b + 2, b + 3);
        }

        /// <summary>Adds a library shape scaled/rotated/offset, in the given colour.</summary>
        public void AddShape(ShapeDef def, Vector2 offset, float scale, float rotationDeg, Color color, float lineWidth, float glowWidth, float coreWhiteness = 0.35f, float glowAlpha = 0.55f)
        {
            float rad = rotationDeg * Mathf.Deg2Rad;
            float cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            foreach (var stroke in def.strokes)
            {
                _pts.Clear();
                foreach (var p in stroke.points)
                {
                    float x = p.x * scale, y = p.y * scale;
                    _pts.Add(offset + new Vector2(x * cs - y * sn, x * sn + y * cs));
                }
                Color core = color.Whiten(Mathf.Clamp01(coreWhiteness + stroke.whiteness));
                core.a = color.a;
                Color glow = color.WithAlpha(glowAlpha * color.a);
                AddStroke(_pts, stroke.closed, lineWidth * stroke.width, core, glow, glowWidth * Mathf.Sqrt(stroke.width));
            }
            foreach (var disc in def.discs)
            {
                float x = disc.center.x * scale, y = disc.center.y * scale;
                Vector2 c = offset + new Vector2(x * cs - y * sn, x * sn + y * cs);
                Color centre = color.Whiten(0.7f).WithAlpha(disc.alpha * color.a);
                Color edge = color.WithAlpha(disc.alpha * 0.6f * color.a);
                AddDisc(c, disc.radius * scale, centre, edge, disc.radius * scale * 1.2f, 20);
            }
        }

        public Mesh ToMesh(Mesh mesh = null, string name = "Neon")
        {
            if (mesh == null) mesh = new Mesh { name = name };
            else mesh.Clear();
            if (_v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_v);
            mesh.SetColors(_c);
            mesh.SetTriangles(_t, 0, true);
            return mesh;
        }
    }

    /// <summary>Caches shape meshes by shape, colour and sizing so pooled views share meshes.</summary>
    public static class ShapeMeshCache
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();
        private static readonly NeonMeshBuilder Builder = new NeonMeshBuilder();

        public static Mesh Get(ShapeId id, Color color, float scale, float lineWidth, float glowWidth, float coreWhiteness = 0.35f, float glowAlpha = 0.55f)
        {
            string key = ((int)id).ToString() + "|" + ColorUtility.ToHtmlStringRGBA(color) + "|" + scale.ToString("0.###") + "|" +
                         lineWidth.ToString("0.####") + "|" + glowWidth.ToString("0.####") + "|" + coreWhiteness.ToString("0.##") + "|" + glowAlpha.ToString("0.##");
            if (Cache.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            Builder.Clear();
            Builder.AddShape(ShapeLibrary.Get(id), Vector2.zero, scale, 0f, color, lineWidth, glowWidth, coreWhiteness, glowAlpha);
            mesh = Builder.ToMesh(null, id.ToString());
            mesh.UploadMeshData(true);
            Cache[key] = mesh;
            return mesh;
        }
    }

    /// <summary>A GameObject with a MeshFilter + MeshRenderer, set up for the neon materials.</summary>
    public static class MeshObject
    {
        public static MeshRenderer Create(string name, Transform parent, Mesh mesh, Material material, int sortingOrder, int layer = 0)
        {
            var go = new GameObject(name);
            go.layer = layer;
            if (parent != null) go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.sortingOrder = sortingOrder;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return mr;
        }

        public static void SetMesh(MeshRenderer r, Mesh mesh)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf.sharedMesh != mesh) mf.sharedMesh = mesh;
        }
    }
}
