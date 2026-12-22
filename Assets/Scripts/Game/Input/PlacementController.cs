using System;
using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    public enum InteractionMode
    {
        Idle = 0,
        Placing = 1,
    }

    /// <summary>
    /// Battlefield interaction: free tower placement with a live validity ghost, and tower selection.
    /// Touch placement offsets the ghost above the finger so it stays visible.
    /// </summary>
    public sealed class PlacementController : MonoBehaviour
    {
        private GameSession _session;
        private CameraController _cam;
        private BattlefieldView _view;
        private AudioManager _audio;

        private MeshRenderer _ghostBase, _ghostHead, _ghostRange;
        private Transform _ghostRoot;
        private bool _ghostValidCached;
        private float _ghostRangeCached = -1f;

        public InteractionMode Mode { get; private set; }
        public TowerType PlacingType { get; private set; }
        public bool HasGhostPosition { get; private set; }
        public Vec2 GhostPosition { get; private set; }
        public PlacementResult GhostResult { get; private set; } = PlacementResult.OutOfBounds;
        public bool GhostValid => HasGhostPosition && GhostResult == PlacementResult.Valid;
        public Tower Selected { get; private set; }

        public event Action Changed;

        private bool _pendingConfirm;
        private bool _pointerOnField;
        private const float TouchOffset = 0.85f;

        public void Init(CameraController cam, BattlefieldView view, AudioManager audio)
        {
            _cam = cam;
            _view = view;
            _audio = audio;
            _ghostRoot = new GameObject("Ghost").transform;
            _ghostRoot.SetParent(transform, false);
            _ghostBase = MeshObject.Create("GhostBase", _ghostRoot, null, MaterialLibrary.Additive, SortOrder.Ghost);
            _ghostHead = MeshObject.Create("GhostHead", _ghostRoot, null, MaterialLibrary.Additive, SortOrder.Ghost + 1);
            _ghostRange = MeshObject.Create("GhostRange", _ghostRoot, null, MaterialLibrary.Additive, SortOrder.Ghost - 1);
            _ghostRoot.gameObject.SetActive(false);
        }

        public void Bind(GameSession session)
        {
            _session = session;
            Mode = InteractionMode.Idle;
            Selected = null;
            HasGhostPosition = false;
            _ghostRoot.gameObject.SetActive(false);
            if (_session != null) _session.Events.TowerSold += OnTowerSold;
            Changed?.Invoke();
        }

        public void Unbind()
        {
            if (_session != null) _session.Events.TowerSold -= OnTowerSold;
            _session = null;
            Mode = InteractionMode.Idle;
            Selected = null;
            _ghostRoot.gameObject.SetActive(false);
            if (_view != null && _view.Road != null) _view.Road.ShowBuildZone(false);
        }

        private void OnTowerSold(Tower t, int refund)
        {
            if (Selected == t) Select(null);
        }

        // ------------------------------------------------------------ Commands (from UI)

        public void BeginPlacement(TowerType type)
        {
            if (_session == null) return;
            Select(null);
            Mode = InteractionMode.Placing;
            PlacingType = type;
            HasGhostPosition = false;
            _pendingConfirm = false;
            var def = _session.Config.Tower(type);
            Color c = Palette.ForTower(type).ToColor();
            float r = _session.Config.map.towerRadius;
            MeshObject.SetMesh(_ghostBase, ShapeMeshCache.Get(ShapeId.TowerBase, c.WithAlpha(0.75f), r, 0.02f, 0.054f));
            MeshObject.SetMesh(_ghostHead, ShapeMeshCache.Get(ShapeLibrary.HeadFor(type), c.WithAlpha(0.8f), r, 0.027f, 0.06f));
            _ghostHead.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            _ghostRangeCached = -1f; // force refresh for the new tower type
            UpdateGhostVisual(def.range);
            _ghostRoot.gameObject.SetActive(false);
            _view.Road.ShowBuildZone(true);
            Changed?.Invoke();
        }

        public void CancelPlacement()
        {
            if (Mode != InteractionMode.Placing) return;
            Mode = InteractionMode.Idle;
            HasGhostPosition = false;
            _ghostRoot.gameObject.SetActive(false);
            _view.Road.ShowBuildZone(false);
            Changed?.Invoke();
        }

        public BuildResult ConfirmPlacement()
        {
            if (_session == null || Mode != InteractionMode.Placing || !HasGhostPosition) return BuildResult.InvalidPlacement;
            var result = _session.TryBuildTower(PlacingType, GhostPosition, out var tower);
            if (result == BuildResult.Success)
            {
                // Stay in placement mode if the player can afford another of the same tower.
                if (!_session.Economy.CanAfford(_session.Config.Tower(PlacingType).cost)) CancelPlacement();
                else
                {
                    HasGhostPosition = false;
                    _ghostRoot.gameObject.SetActive(false);
                }
            }
            else _audio.Play(SoundId.Invalid, 1f, 0f);
            Changed?.Invoke();
            return result;
        }

        public void Select(Tower t)
        {
            if (Selected == t) return;
            Selected = t;
            _view.SetSelected(t);
            Changed?.Invoke();
        }

        // ------------------------------------------------------------ Pointer handling

        /// <summary>Handles pointer input that the UI did not consume.</summary>
        public void HandlePointer(PointerInput input, bool consumedByUi, bool overUi)
        {
            if (_session == null) return;
            Vec2 world = _cam.ScreenToWorld(input.Position);

            // Desktop: hovering the mouse previews placement.
            if (Mode == InteractionMode.Placing && !input.IsTouch && !input.Held && !input.Down && !input.Up)
            {
                if (!overUi && _session.Map.Field.Contains(world) && (!HasGhostPosition || Vec2.SqrDistance(world, GhostPosition) > 1e-4f))
                    MoveGhost(world);
                return;
            }

            if (input.Down) _pointerOnField = !consumedByUi;
            if (!_pointerOnField) return;

            if (Mode == InteractionMode.Placing)
            {
                Vec2 target = input.IsTouch ? world + new Vec2(0f, TouchOffset) : world;
                if (input.Down)
                {
                    _pendingConfirm = HasGhostPosition && GhostValid && Vec2.Distance(world, GhostPosition) < (input.IsTouch ? 0.7f : 0.45f);
                    if (!_pendingConfirm) MoveGhost(target);
                }
                else if (input.Held && input.IsDrag)
                {
                    _pendingConfirm = false;
                    MoveGhost(target);
                }
                if (input.Up)
                {
                    if (_pendingConfirm && !input.IsDrag && !input.Cancelled) ConfirmPlacement();
                    _pendingConfirm = false;
                    _pointerOnField = false;
                }
                return;
            }

            if (input.Up)
            {
                _pointerOnField = false;
                if (input.IsDrag || input.Cancelled) return;
                Select(_session.TowerAt(world, 0.39f)); // keeps the tap area comfortable for a small tower;
            }
        }

        private void MoveGhost(Vec2 p)
        {
            HasGhostPosition = true;
            GhostPosition = p;
            GhostResult = _session.CheckPlacement(p);
            _ghostRoot.gameObject.SetActive(true);
            _ghostRoot.position = p.ToV3();
            UpdateGhostVisual(_session.Config.Tower(PlacingType).range);
            Changed?.Invoke();
        }

        private void UpdateGhostVisual(float range)
        {
            bool valid = GhostResult == PlacementResult.Valid;
            if (valid == _ghostValidCached && Mathf.Approximately(range, _ghostRangeCached)) return;
            _ghostValidCached = valid;
            _ghostRangeCached = range;
            Color ring = valid ? Palette.Valid.ToColor().WithAlpha(0.55f) : Palette.Invalid.ToColor().WithAlpha(0.8f);
            MeshObject.SetMesh(_ghostRange, ShapeMeshCache.Get(ShapeId.RingThin, ring, range, 0.03f, 0.09f, 0.3f, 0.5f));
            float a = valid ? 1f : 0.45f;
            _ghostBase.enabled = true;
            _ghostBase.transform.localScale = Vector3.one * (valid ? 1f : 0.92f);
            _ghostHead.transform.localScale = Vector3.one * (valid ? 1f : 0.92f);
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Color", valid ? new Color(1f, 1f, 1f, a) : new Color(1f, 0.35f, 0.4f, a));
            _ghostBase.SetPropertyBlock(mpb);
            _ghostHead.SetPropertyBlock(mpb);
        }

        private void Update()
        {
            if (Mode == InteractionMode.Placing && _ghostRoot.gameObject.activeSelf)
            {
                float s = 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 6f);
                _ghostRange.transform.localScale = new Vector3(s, s, 1f);
                // Placement validity can change while waiting (e.g. after selling).
                if (_session != null && HasGhostPosition)
                {
                    var r = _session.CheckPlacement(GhostPosition);
                    if (r != GhostResult) { GhostResult = r; UpdateGhostVisual(_session.Config.Tower(PlacingType).range); Changed?.Invoke(); }
                }
            }
        }
    }
}
