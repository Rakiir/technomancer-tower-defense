using System.Collections.Generic;
using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Mirrors a <see cref="GameSession"/> on screen. Listens to simulation events, assigns pooled
    /// views to enemies and projectiles, creates tower views and triggers effects. Contains no
    /// gameplay logic.
    /// </summary>
    public sealed class BattlefieldView : MonoBehaviour
    {
        public RoadController Road { get; private set; }
        public EffectsController Effects { get; private set; }

        private GameSession _session;
        private Transform _enemyRoot, _towerRoot, _projectileRoot;
        private readonly Stack<EnemyController> _enemyPool = new Stack<EnemyController>();
        private readonly Stack<ProjectileController> _projectilePool = new Stack<ProjectileController>();
        private readonly Dictionary<Enemy, EnemyController> _enemies = new Dictionary<Enemy, EnemyController>();
        private readonly Dictionary<Projectile, ProjectileController> _projectiles = new Dictionary<Projectile, ProjectileController>();
        private readonly Dictionary<Tower, TowerController> _towers = new Dictionary<Tower, TowerController>();
        private readonly List<EnemyController> _activeEnemies = new List<EnemyController>(256);
        private readonly List<ProjectileController> _activeProjectiles = new List<ProjectileController>(256);
        private bool _showAllRanges;
        private Tower _selected;

        public void Init()
        {
            Road = new GameObject("Road").AddComponent<RoadController>();
            Road.transform.SetParent(transform, false);
            Effects = new GameObject("Effects").AddComponent<EffectsController>();
            Effects.transform.SetParent(transform, false);
            Effects.Init();
            _enemyRoot = new GameObject("Enemies").transform; _enemyRoot.SetParent(transform, false);
            _towerRoot = new GameObject("Towers").transform; _towerRoot.SetParent(transform, false);
            _projectileRoot = new GameObject("Projectiles").transform; _projectileRoot.SetParent(transform, false);
            for (int i = 0; i < 48; i++) { var e = EnemyController.Create(_enemyRoot); e.Unbind(); _enemyPool.Push(e); }
            for (int i = 0; i < 64; i++) { var p = ProjectileController.Create(_projectileRoot); p.Unbind(); _projectilePool.Push(p); }
        }

        public void Bind(GameSession session)
        {
            Unbind();
            _session = session;
            Road.Build(session.Map, session.Config.map);
            var ev = session.Events;
            ev.EnemySpawned += OnEnemySpawned;
            ev.EnemyKilled += OnEnemyKilled;
            ev.EnemyEscaped += OnEnemyEscaped;
            ev.ProjectileSpawned += OnProjectileSpawned;
            ev.ProjectileDespawned += OnProjectileDespawned;
            ev.ProjectileImpact += OnImpact;
            ev.TowerBuilt += OnTowerBuilt;
            ev.TowerUpgraded += OnTowerUpgraded;
            ev.TowerSold += OnTowerSold;
            ev.TowerPulsed += OnTowerPulsed;
            ev.TowerFired += OnTowerFired;
            ev.WaveStarted += OnWaveStarted;
        }

        public void Unbind()
        {
            if (_session != null)
            {
                var ev = _session.Events;
                ev.EnemySpawned -= OnEnemySpawned;
                ev.EnemyKilled -= OnEnemyKilled;
                ev.EnemyEscaped -= OnEnemyEscaped;
                ev.ProjectileSpawned -= OnProjectileSpawned;
                ev.ProjectileDespawned -= OnProjectileDespawned;
                ev.ProjectileImpact -= OnImpact;
                ev.TowerBuilt -= OnTowerBuilt;
                ev.TowerUpgraded -= OnTowerUpgraded;
                ev.TowerSold -= OnTowerSold;
                ev.TowerPulsed -= OnTowerPulsed;
                ev.TowerFired -= OnTowerFired;
                ev.WaveStarted -= OnWaveStarted;
            }
            _session = null;
            foreach (var kv in _enemies) { kv.Value.Unbind(); _enemyPool.Push(kv.Value); }
            foreach (var kv in _projectiles) { kv.Value.Unbind(); _projectilePool.Push(kv.Value); }
            foreach (var kv in _towers) Destroy(kv.Value.gameObject);
            _enemies.Clear(); _projectiles.Clear(); _towers.Clear();
            _activeEnemies.Clear(); _activeProjectiles.Clear();
            _selected = null;
            if (Road != null) Road.Clear();
            if (Effects != null) Effects.ClearAll();
        }

        // ------------------------------------------------------------ Event handlers

        private void OnEnemySpawned(Enemy e)
        {
            var view = _enemyPool.Count > 0 ? _enemyPool.Pop() : EnemyController.Create(_enemyRoot);
            view.Bind(e);
            _enemies[e] = view;
            _activeEnemies.Add(view);
        }

        private void ReleaseEnemy(Enemy e)
        {
            if (!_enemies.TryGetValue(e, out var view)) return;
            _enemies.Remove(e);
            _activeEnemies.Remove(view);
            view.Unbind();
            _enemyPool.Push(view);
        }

        private void OnEnemyKilled(Enemy e, Tower source)
        {
            int shards = e.Type == EnemyType.Tank ? 16 : (e.Type == EnemyType.Armored ? 12 : (e.Type == EnemyType.Scout ? 6 : 9));
            Effects.EnemyDeath(e.Position, Palette.ForEnemy(e.Type).ToColor(), e.Radius, shards);
            ReleaseEnemy(e);
        }

        private void OnEnemyEscaped(Enemy e)
        {
            Effects.Escape(_session.Map.Exit);
            Road.PulseExit();
            ReleaseEnemy(e);
        }

        private void OnProjectileSpawned(Projectile p)
        {
            var view = _projectilePool.Count > 0 ? _projectilePool.Pop() : ProjectileController.Create(_projectileRoot);
            view.Bind(p);
            _projectiles[p] = view;
            _activeProjectiles.Add(view);
        }

        private void OnProjectileDespawned(Projectile p)
        {
            if (!_projectiles.TryGetValue(p, out var view)) return;
            _projectiles.Remove(p);
            _activeProjectiles.Remove(view);
            view.Unbind();
            _projectilePool.Push(view);
        }

        private void OnImpact(Vec2 at, float radius, TowerType type) => Effects.Impact(at, Palette.ForTower(type).ToColor(), radius);

        private void OnTowerBuilt(Tower t)
        {
            var view = TowerController.Create(_towerRoot, t, _session.Config.map);
            view.SetShowRange(_showAllRanges);
            _towers[t] = view;
            Effects.Build(t.Position, Palette.ForTower(t.Type).ToColor(), _session.Config.map.towerRadius);
        }

        private void OnTowerUpgraded(Tower t)
        {
            if (_towers.TryGetValue(t, out var view)) view.Refresh();
            Effects.Upgrade(t.Position, Palette.ForTower(t.Type).ToColor(), _session.Config.map.towerRadius);
        }

        private void OnTowerSold(Tower t, int refund)
        {
            if (_towers.TryGetValue(t, out var view))
            {
                Destroy(view.gameObject);
                _towers.Remove(t);
            }
            if (_selected == t) _selected = null;
            Effects.Pulse(t.Position, Palette.Credits.ToColor(), 0.6f);
        }

        private void OnTowerPulsed(Tower t, float radius) => Effects.Pulse(t.Position, Palette.ForTower(t.Type).ToColor(), radius);

        private void OnTowerFired(Tower t)
        {
            if (t.Mode != AttackMode.Projectile) return;
            float size = t.Type == TowerType.MachineGun ? 0.15f : 0.26f;
            Vec2 muzzle = t.Position + Vec2.FromAngleDegrees(t.AimAngle) * (_session.Config.map.towerRadius * 1.1f);
            Effects.Muzzle(muzzle, Palette.ForTower(t.Type).ToColor(), size);
        }

        private void OnWaveStarted(WavePlan plan) => Effects.WaveStart(_session.Map.Entrance);

        // ------------------------------------------------------------ Selection & settings

        public void SetSelected(Tower t)
        {
            if (_selected != null && _towers.TryGetValue(_selected, out var old)) old.SetSelected(false);
            _selected = t;
            if (t != null && _towers.TryGetValue(t, out var view)) view.SetSelected(true);
        }

        public void SetShowAllRanges(bool show)
        {
            _showAllRanges = show;
            foreach (var kv in _towers) kv.Value.SetShowRange(show);
        }

        // ------------------------------------------------------------ Frame sync

        private void LateUpdate()
        {
            if (_session == null) return;
            float time = Time.time, dt = Time.deltaTime;
            for (int i = 0; i < _activeEnemies.Count; i++) _activeEnemies[i].Sync(time);
            for (int i = 0; i < _activeProjectiles.Count; i++) _activeProjectiles[i].Sync();
            foreach (var kv in _towers) kv.Value.Sync(time, dt);
        }
    }
}
