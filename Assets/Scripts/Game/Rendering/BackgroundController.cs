using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Dark gradient backdrop with slowly rotating sacred-geometry constructs and a dot grid.
    /// More prominent in menus, subdued during play so it never competes with gameplay.
    /// </summary>
    public sealed class BackgroundController : MonoBehaviour
    {
        private CameraController _cam;
        private MeshRenderer _gradient;
        private Transform _geometryRoot;
        private MeshRenderer[] _rings;
        private float[] _ringSpeeds;
        private MeshRenderer _grid;
        private MaterialPropertyBlock _mpb;
        private float _intensity = 1f, _targetIntensity = 1f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public void Init(CameraController cam)
        {
            _cam = cam;
            _mpb = new MaterialPropertyBlock();
            _gradient = MeshObject.Create("Gradient", transform, null, MaterialLibrary.Alpha, SortOrder.Background);
            _geometryRoot = new GameObject("Geometry").transform;
            _geometryRoot.SetParent(transform, false);

            var b = new NeonMeshBuilder();
            Color violet = Palette.Sniper.ToColor().WithAlpha(0.22f);
            Color cyan = Palette.Railgun.ToColor().WithAlpha(0.16f);
            Color blue = Palette.Laser.ToColor().WithAlpha(0.18f);
            _rings = new MeshRenderer[4];
            _ringSpeeds = new[] { 2.5f, -4f, 6f, -1.5f };
            _rings[0] = Construct(b, ShapeId.Hexagram, 6.5f, violet, 0.05f);
            _rings[1] = Construct(b, ShapeId.PortalEntrance, 4.2f, blue, 0.04f);
            _rings[2] = Construct(b, ShapeId.TowerGlyphRing, 3.1f, cyan, 0.04f);
            _rings[3] = Construct(b, ShapeId.Ring, 8.6f, violet, 0.03f);

            // Dot grid
            b.Clear();
            Color dot = new Color(0.55f, 0.6f, 1f, 0.12f);
            for (int y = -12; y <= 28; y++)
                for (int x = -8; x <= 18; x++)
                    b.AddDisc(new Vector2(x * 0.5f, y * 0.5f), 0.025f, dot, dot.WithAlpha(0f), 0f, 4);
            _grid = MeshObject.Create("Grid", transform, b.ToMesh(null, "Grid"), MaterialLibrary.Additive, SortOrder.BackgroundDetail);
            _cam.LayoutChanged += Rebuild;
            Rebuild();
        }

        private MeshRenderer Construct(NeonMeshBuilder b, ShapeId id, float scale, Color color, float width)
        {
            b.Clear();
            b.AddShape(ShapeLibrary.Get(id), Vector2.zero, scale, 0f, color, width, width * 3f, 0.1f, 0.5f);
            return MeshObject.Create(id.ToString(), _geometryRoot, b.ToMesh(null, id.ToString()), MaterialLibrary.Additive, SortOrder.BackgroundDetail);
        }

        private void OnDestroy()
        {
            if (_cam != null) _cam.LayoutChanged -= Rebuild;
        }

        private void Rebuild()
        {
            Rect r = _cam.VisibleWorldRect;
            r.xMin -= 1f; r.yMin -= 1f; r.xMax += 1f; r.yMax += 1f;
            var b = new NeonMeshBuilder();
            Color top = Palette.VeryDarkBlue.ToColor();
            Color mid = Palette.DarkPurple.ToColor();
            Color bottom = Palette.NearBlackNavy.ToColor();
            float midY = r.yMin + r.height * 0.45f;
            b.AddGradientRect(new Rect(r.xMin, r.yMin, r.width, midY - r.yMin), bottom, mid);
            b.AddGradientRect(new Rect(r.xMin, midY, r.width, r.yMax - midY), mid, top);
            MeshObject.SetMesh(_gradient, b.ToMesh(_gradient.GetComponent<MeshFilter>().sharedMesh, "BackgroundGradient"));
            Vec2 c = _cam.Field.Center;
            _geometryRoot.position = new Vector3(c.x, c.y, 0f);
            _grid.transform.position = Vector3.zero;
        }

        /// <summary>1 = menu prominence, ~0.45 = in-game.</summary>
        public void SetIntensity(float value) => _targetIntensity = value;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _intensity = Mathf.MoveTowards(_intensity, _targetIntensity, dt * 0.8f);
            float t = Time.unscaledTime;
            for (int i = 0; i < _rings.Length; i++)
            {
                _rings[i].transform.localRotation = Quaternion.Euler(0f, 0f, t * _ringSpeeds[i]);
                float breathe = 0.85f + 0.15f * Mathf.Sin(t * 0.4f + i * 1.7f);
                _mpb.SetColor(ColorId, new Color(1f, 1f, 1f, _intensity * breathe));
                _rings[i].SetPropertyBlock(_mpb);
            }
            _mpb.SetColor(ColorId, new Color(1f, 1f, 1f, 0.5f + 0.5f * _intensity));
            _grid.SetPropertyBlock(_mpb);
        }
    }
}
