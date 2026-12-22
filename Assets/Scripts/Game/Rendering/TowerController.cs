using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Presentation of a tower: summoning-circle base, rotating glyph ring, a type-specific head
    /// that turns toward its target with firing recoil, specialisation emblems that orbit the base,
    /// level pips, range ring and the laser beam.
    /// </summary>
    public sealed class TowerController : MonoBehaviour
    {
        private Tower _tower;
        private MapSettings _map;
        private MeshRenderer _base, _glyph, _head, _emblem, _range, _select, _pips;
        private LineRenderer _beamOuter, _beamInner;
        private Color _color;
        private float _glyphAngle, _headSpin;
        private bool _selected, _showRange;
        private MaterialPropertyBlock _mpb;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public Tower Tower => _tower;

        public static TowerController Create(Transform parent, Tower t, MapSettings map)
        {
            var go = new GameObject("Tower " + t.Type);
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<TowerController>();
            c.Init(t, map);
            return c;
        }

        private void Init(Tower t, MapSettings map)
        {
            _tower = t;
            _map = map;
            _mpb = new MaterialPropertyBlock();
            _color = Palette.ForTower(t.Type).ToColor();
            float r = map.towerRadius;
            transform.position = t.Position.ToV3();
            _base = MeshObject.Create("Base", transform, ShapeMeshCache.Get(ShapeId.TowerBase, _color.WithAlpha(0.85f), r, 0.02f, 0.054f, 0.2f), MaterialLibrary.Additive, SortOrder.TowerBase);
            _glyph = MeshObject.Create("Glyph", transform, ShapeMeshCache.Get(ShapeId.TowerGlyphRing, _color.WithAlpha(0.55f), r, 0.017f, 0.04f, 0.1f), MaterialLibrary.Additive, SortOrder.TowerBase + 1);
            _head = MeshObject.Create("Head", transform, ShapeMeshCache.Get(ShapeLibrary.HeadFor(t.Type), _color, r, 0.027f, 0.06f), MaterialLibrary.Additive, SortOrder.TowerHead);
            _emblem = MeshObject.Create("Emblem", transform, null, MaterialLibrary.Additive, SortOrder.TowerHead + 1);
            _pips = MeshObject.Create("Pips", transform, null, MaterialLibrary.Additive, SortOrder.TowerHead + 1);
            _range = MeshObject.Create("Range", transform, null, MaterialLibrary.Additive, SortOrder.Range);
            _select = MeshObject.Create("Select", transform, ShapeMeshCache.Get(ShapeId.PortalEntrance, Palette.White.ToColor().WithAlpha(0.7f), r * 1.35f, 0.016f, 0.04f), MaterialLibrary.Additive, SortOrder.Range + 1);
            _select.enabled = false;
            _range.enabled = false;

            if (t.Mode == AttackMode.Beam)
            {
                _beamOuter = CreateBeam("BeamGlow", _color.WithAlpha(0.45f), SortOrder.Beam);
                _beamInner = CreateBeam("BeamCore", _color.Whiten(0.7f), SortOrder.Beam + 1);
            }
            Refresh();
        }

        private LineRenderer CreateBeam(string name, Color c, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = MaterialLibrary.Additive;
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startColor = c;
            lr.endColor = c.WithAlpha(c.a * 0.6f);
            lr.numCapVertices = 4;
            lr.sortingOrder = order;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        /// <summary>Rebuilds visuals that depend on level, specialisation or range.</summary>
        public void Refresh()
        {
            float r = _map.towerRadius;
            var t = _tower;
            if (t.Specialization == Specialization.None) _emblem.enabled = false;
            else
            {
                _emblem.enabled = true;
                ShapeId id = t.Specialization == Specialization.PathA ? ShapeId.EmblemPathA : ShapeId.EmblemPathB;
                Color c = t.Specialization == Specialization.PathA ? _color.Whiten(0.45f) : _color;
                MeshObject.SetMesh(_emblem, ShapeMeshCache.Get(id, c, r * (t.Level >= 3 ? 1.08f : 1f), t.Level >= 3 ? 0.027f : 0.02f, 0.054f, 0.4f, 0.7f));
            }
            // Level pips below the tower.
            var b = new NeonMeshBuilder();
            for (int i = 0; i < t.Level; i++)
            {
                float x = (i - (t.Level - 1) * 0.5f) * 0.094f;
                b.AddDisc(new Vector2(x, -r - 0.087f), 0.024f, Color.white, _color.WithAlpha(0.8f), 0.034f, 10);
            }
            MeshObject.SetMesh(_pips, b.ToMesh(_pips.GetComponent<MeshFilter>().sharedMesh, "Pips"));
            MeshObject.SetMesh(_range, ShapeMeshCache.Get(ShapeId.RingThin, Palette.White.ToColor().WithAlpha(0.45f), t.Stats.range, 0.025f, 0.08f, 0.3f, 0.4f));
            float headScale = t.Level == 1 ? 1f : (t.Level == 2 ? 1.08f : 1.16f);
            _head.transform.localScale = new Vector3(headScale, headScale, 1f);
        }

        public void SetSelected(bool selected)
        {
            _selected = selected;
            _select.enabled = selected;
            UpdateRangeVisibility();
        }

        public void SetShowRange(bool show)
        {
            _showRange = show;
            UpdateRangeVisibility();
        }

        private void UpdateRangeVisibility() => _range.enabled = _selected || _showRange;

        public void Sync(float time, float dt)
        {
            var t = _tower;
            float readiness = t.Readiness;
            _glyphAngle += dt * (20f + 60f * readiness + (t.BeamActive ? 200f : 0f));
            _glyph.transform.localRotation = Quaternion.Euler(0f, 0f, _glyphAngle);
            _mpb.SetColor(ColorId, new Color(1f, 1f, 1f, 0.55f + 0.45f * readiness));
            _glyph.SetPropertyBlock(_mpb);

            float aim = t.AimAngle;
            float kick = Mathf.Clamp01(1f - t.TimeSinceFire / 0.12f);
            Vector3 dir = new Vector3(Mathf.Cos(aim * Mathf.Deg2Rad), Mathf.Sin(aim * Mathf.Deg2Rad), 0f);
            switch (t.Type)
            {
                case TowerType.Thumper:
                    _headSpin += dt * 40f;
                    float s = 1f + 0.25f * kick;
                    _head.transform.localRotation = Quaternion.Euler(0f, 0f, _headSpin);
                    _head.transform.localScale = new Vector3(s, s, 1f) * (t.Level == 1 ? 1f : (t.Level == 2 ? 1.08f : 1.16f));
                    break;
                case TowerType.MachineGun:
                    _head.transform.localRotation = Quaternion.Euler(0f, 0f, aim);
                    _head.transform.localPosition = -dir * 0.027f * kick;
                    break;
                default:
                    _head.transform.localRotation = Quaternion.Euler(0f, 0f, aim);
                    _head.transform.localPosition = -dir * 0.06f * kick;
                    break;
            }

            if (_emblem.enabled) _emblem.transform.localRotation = Quaternion.Euler(0f, 0f, time * (t.Specialization == Specialization.PathA ? 50f : -40f));
            if (_select.enabled) _select.transform.localRotation = Quaternion.Euler(0f, 0f, time * 30f);

            if (_beamOuter != null)
            {
                bool on = t.BeamActive;
                if (_beamOuter.enabled != on) { _beamOuter.enabled = on; _beamInner.enabled = on; }
                if (on)
                {
                    Vector3 a = t.Position.ToV3() + dir * (_map.towerRadius * 0.9f);
                    Vector3 b = t.BeamEnd.ToV3();
                    float w = t.Stats.beamWidth;
                    float flicker = 1f + 0.12f * Mathf.Sin(time * 60f) + 0.08f * Mathf.Sin(time * 37f);
                    _beamOuter.SetPosition(0, a); _beamOuter.SetPosition(1, b);
                    _beamInner.SetPosition(0, a); _beamInner.SetPosition(1, b);
                    _beamOuter.startWidth = _beamOuter.endWidth = Mathf.Max(0.12f, w * 2.2f) * flicker;
                    _beamInner.startWidth = _beamInner.endWidth = Mathf.Max(0.04f, w * 0.6f) * flicker;
                }
            }
        }
    }
}
