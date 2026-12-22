using System.Collections.Generic;
using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Presents the generated road: filled lane, neon edges, animated flow chevrons, entrance
    /// portal, exit core, field border, and the no-build boundary shown while placing towers.
    /// </summary>
    public sealed class RoadController : MonoBehaviour
    {
        private MapData _map;
        private MeshRenderer _fill, _edges, _border, _buildZone, _entrance, _exit;
        private readonly List<Transform> _chevrons = new List<Transform>();
        private float _flowOffset;
        private const float ChevronSpacing = 1.1f;
        private const float FlowSpeed = 0.7f;
        private MaterialPropertyBlock _mpb;
        private float _buildZoneAlpha, _buildZoneTarget, _exitPulse;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public MapData Map => _map;

        public void Build(MapData map, MapSettings settings)
        {
            Clear();
            _map = map;
            _mpb = new MaterialPropertyBlock();
            var b = new NeonMeshBuilder();
            // Drawn from the corners, not the dense samples, so every corner is a clean miter.
            var pts = ToV2(map.Waypoints);
            float half = map.RoadWidth * 0.5f;

            // Lane fill (alpha blended)
            Color fill = Palette.RoadFill.ToColor().WithAlpha(0.9f);
            b.AddStroke(pts, false, map.RoadWidth, fill, fill.WithAlpha(0f), 0.15f);
            _fill = MeshObject.Create("RoadFill", transform, b.ToMesh(null, "RoadFill"), MaterialLibrary.Alpha, SortOrder.RoadFill);

            // Neon edges (additive)
            b.Clear();
            Color edge = Palette.Road.ToColor().WithAlpha(0.85f);
            foreach (float side in new[] { half, -half })
                foreach (var piece in RoadOutline.Pieces(map.Waypoints, side))
                    b.AddStroke(ToV2(piece), false, 0.035f, edge.Whiten(0.25f), edge.WithAlpha(0.35f), 0.12f);
            _edges = MeshObject.Create("RoadEdges", transform, b.ToMesh(null, "RoadEdges"), MaterialLibrary.Additive, SortOrder.Road);

            // Field border
            b.Clear();
            Rect2 f = map.Field;
            var border = new List<Vector2> { new Vector2(f.xMin, f.yMin), new Vector2(f.xMin, f.yMax), new Vector2(f.xMax, f.yMax), new Vector2(f.xMax, f.yMin) };
            Color bc = new Color(0.45f, 0.5f, 0.9f, 0.25f);
            b.AddStroke(border, true, 0.02f, bc, bc.WithAlpha(0.1f), 0.08f);
            _border = MeshObject.Create("FieldBorder", transform, b.ToMesh(null, "FieldBorder"), MaterialLibrary.Additive, SortOrder.Road);

            // No-build boundary (tower footprints may not cross it) – visible while placing.
            b.Clear();
            float boundary = half + settings.placementMargin;
            Color zone = Palette.Invalid.ToColor().WithAlpha(0.45f);
            foreach (float side in new[] { boundary, -boundary })
                foreach (var piece in RoadOutline.Pieces(map.Waypoints, side, merge: true))
                    b.AddStroke(ToV2(piece), false, 0.018f, zone, zone.WithAlpha(0.15f), 0.06f);
            Color zoneFill = Palette.Invalid.ToColor().WithAlpha(0.07f);
            b.AddStroke(pts, false, boundary * 2f, zoneFill, zoneFill.WithAlpha(0f), 0.01f);
            _buildZone = MeshObject.Create("BuildZone", transform, b.ToMesh(null, "BuildZone"), MaterialLibrary.Additive, SortOrder.BuildZone);
            _buildZoneAlpha = 0f;
            ApplyBuildZoneAlpha();

            // Portals
            _entrance = MeshObject.Create("Entrance", transform,
                ShapeMeshCache.Get(ShapeId.PortalEntrance, Palette.White.ToColor().WithAlpha(0.8f), settings.portalRadius, 0.035f, 0.1f),
                MaterialLibrary.Additive, SortOrder.Portal);
            _entrance.transform.position = map.Entrance.ToV3();
            _exit = MeshObject.Create("Exit", transform,
                ShapeMeshCache.Get(ShapeId.PortalExit, Palette.Lives.ToColor(), settings.portalRadius, 0.04f, 0.12f),
                MaterialLibrary.Additive, SortOrder.Portal);
            _exit.transform.position = map.Exit.ToV3();

            // Flow chevrons
            Mesh chevron = ShapeMeshCache.Get(ShapeId.Chevron, Palette.Road.ToColor().WithAlpha(0.5f), 0.134f, 0.022f, 0.045f, 0.4f, 0.4f);
            int count = Mathf.CeilToInt(map.OnFieldLength / ChevronSpacing) + 1;
            for (int i = 0; i < count; i++)
                _chevrons.Add(MeshObject.Create("Chevron", transform, chevron, MaterialLibrary.Additive, SortOrder.RoadFlow).transform);
        }

        private static List<Vector2> ToV2(IReadOnlyList<Vec2> pts)
        {
            var result = new List<Vector2>(pts.Count);
            foreach (var p in pts) result.Add(p.ToV2());
            return result;
        }

        /// <summary>True where the road runs beneath a later section, so its chevrons must not show on top of it.</summary>
        private bool IsUnderpass(float distance)
        {
            for (int i = 0; i < _map.Underpasses.Count; i++)
                if (Mathf.Abs(_map.Underpasses[i] - distance) < _map.RoadWidth) return true;
            return false;
        }

        public void ShowBuildZone(bool show) => _buildZoneTarget = show ? 1f : 0f;

        private void ApplyBuildZoneAlpha()
        {
            if (_buildZone == null) return;
            _mpb.SetColor(ColorId, new Color(1f, 1f, 1f, _buildZoneAlpha));
            _buildZone.SetPropertyBlock(_mpb);
            _buildZone.enabled = _buildZoneAlpha > 0.01f;
        }

        public void Clear()
        {
            foreach (Transform child in transform) Destroy(child.gameObject);
            _chevrons.Clear();
            _map = null;
        }

        private void Update()
        {
            if (_map == null) return;
            float dt = Time.deltaTime, t = Time.unscaledTime;
            _flowOffset = (_flowOffset + FlowSpeed * dt) % ChevronSpacing;
            var road = _map.Road;
            int hint = 0;
            for (int i = 0; i < _chevrons.Count; i++)
            {
                float d = _map.EntranceDistance + 0.6f + i * ChevronSpacing + _flowOffset;
                var tr = _chevrons[i];
                bool on = d < _map.ExitDistance - 0.6f && !IsUnderpass(d);
                if (tr.gameObject.activeSelf != on) tr.gameObject.SetActive(on);
                if (!on) continue;
                Vec2 p = road.Sample(d, ref hint, out var dir);
                tr.position = p.ToV3();
                tr.rotation = Quaternion.Euler(0f, 0f, dir.AngleDegrees);
            }
            if (_entrance != null)
            {
                _entrance.transform.rotation = Quaternion.Euler(0f, 0f, t * 25f);
                _exit.transform.rotation = Quaternion.Euler(0f, 0f, -t * 18f);
                _exitPulse = Mathf.MoveTowards(_exitPulse, 0f, Time.unscaledDeltaTime * 2f);
                float pulse = 1f + 0.05f * Mathf.Sin(t * 3f) + _exitPulse;
                _exit.transform.localScale = new Vector3(pulse, pulse, 1f);
            }
            if (!Mathf.Approximately(_buildZoneAlpha, _buildZoneTarget))
            {
                _buildZoneAlpha = Mathf.MoveTowards(_buildZoneAlpha, _buildZoneTarget, Time.unscaledDeltaTime * 4f);
                ApplyBuildZoneAlpha();
            }
        }

        /// <summary>Short flash of the exit core when an enemy escapes.</summary>
        public void PulseExit()
        {
            _exitPulse = 0.6f;
        }
    }
}
