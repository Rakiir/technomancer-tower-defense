using System.Text;
using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// In-game HUD: top bar (wave, lives, credits, score, speed, pause) and a bottom panel that
    /// switches between the build bar, placement controls and the selected tower's upgrade panel.
    /// Nothing is drawn over the battlefield except brief wave banners.
    /// </summary>
    public sealed class HudScreen : UIScreen
    {
        // Top bar
        private UIPanel _top;
        private UIIcon _waveIcon, _livesIcon, _creditsIcon;
        private UILabel _waveValue, _livesValue, _creditsValue, _scoreCaption, _scoreValue;
        private UIButton _speedBtn, _pauseBtn;

        // Bottom panel
        private UIPanel _bottom;
        private GameObject _buildGroup, _infoGroup, _placeGroup;
        private UILabel _status;
        private UIButton _waveBtn;
        private readonly UIButton[] _towerBtns = new UIButton[EnumMeta.TowerTypeCount];
        private TowerType[] _towerOrder; // tower type of each build button, cheapest first

        private UITowerIcon _infoIcon;
        private UILabel _infoName, _infoLevel, _infoDesc;
        private UIButton _upgA, _upgB, _targetBtn, _sellBtn, _closeBtn;
        private int _inspected = -1; // 0 = path A / next level, 1 = path B
        private Tower _infoTower;
        private Rect _slotA, _slotAWide;

        private UITowerIcon _placeIcon;
        private UILabel _placeName, _placeCost, _placeDesc;
        private UIButton _buildBtn, _cancelBtn;

        // Banner
        private UILabel _banner, _bannerSub;
        private Color _bannerColor = Color.white;
        private float _bannerTime = 99f;

        private GameSession _session;
        private readonly UpgradeOption[] _options = new UpgradeOption[2];
        private readonly StringBuilder _sb = new StringBuilder(128);

        private int _lastLives = -1, _lastCredits = -1, _lastWave = -1;
        private long _lastScore = -1;
        private float _livesFlash, _creditsFlash;

        protected override void Build()
        {
            Color cyan = C(Palette.Wave), red = C(Palette.Lives), gold = C(Palette.Credits), white = UIColors.White;

            _top = Panel(UIColors.PanelFill, UIColors.PanelOutline);
            _waveIcon = new UIIcon(R, ShapeId.IconWave, cyan, 40f);
            _waveValue = Label("WAVE 0", 34f, cyan, TextAnchor.MiddleLeft);
            _livesIcon = new UIIcon(R, ShapeId.IconLives, red, 40f);
            _livesValue = Label("20", 38f, red, TextAnchor.MiddleLeft);
            _creditsIcon = new UIIcon(R, ShapeId.IconCredits, gold, 40f);
            _creditsValue = Label("0", 38f, gold, TextAnchor.MiddleLeft);
            _scoreCaption = Label("SCORE", 15f, UIColors.Dim, TextAnchor.MiddleLeft);
            _scoreValue = Label("0", 28f, white, TextAnchor.MiddleLeft);
            _speedBtn = Button("1x", cyan, () => G.CycleSpeed(), 30f);
            _pauseBtn = Button(null, white, () => G.TogglePause()).WithIcon(ShapeId.IconPause, 40f, white);

            _bottom = Panel(UIColors.PanelFill, UIColors.PanelOutline);

            // Build group
            _buildGroup = Group("Build");
            _status = Label("", 26f, white, TextAnchor.MiddleLeft, false, _buildGroup.transform);
            _waveBtn = Button("START WAVE", cyan, () => G.StartWave(), 30f, _buildGroup.transform).WithSubLabel("", 18f, gold);
            _towerOrder = G.Config.TowerTypesByCost();
            for (int i = 0; i < _towerOrder.Length; i++)
            {
                var type = _towerOrder[i];
                var def = G.Config.Tower(type);
                var b = Button(def.displayName.ToUpperInvariant(), C(Palette.ForTower(type)), () => OnTowerButton(type), 20f, _buildGroup.transform)
                    .WithTowerIcon(type, 84f).WithSubLabel(def.cost.ToString(), 22f, gold);
                _towerBtns[i] = b;
            }

            // Tower info group
            _infoGroup = Group("Info");
            _infoIcon = new UITowerIcon(_infoGroup.transform, TowerType.Railgun, 90f);
            _infoName = Label("", 34f, white, TextAnchor.MiddleLeft, false, _infoGroup.transform);
            _infoLevel = Label("", 22f, UIColors.Dim, TextAnchor.MiddleLeft, false, _infoGroup.transform);
            _infoDesc = Label("", 21f, white, TextAnchor.MiddleLeft, false, _infoGroup.transform);
            _upgA = Button("PATH A", cyan, () => OnUpgrade(0), 22f, _infoGroup.transform).WithSubLabel("", 20f, gold);
            _upgB = Button("PATH B", cyan, () => OnUpgrade(1), 22f, _infoGroup.transform).WithSubLabel("", 20f, gold);
            _targetBtn = Button("TARGET", white, () => { G.CyclePrioritySelected(); _inspected = -1; RefreshInfo(true); }, 22f, _infoGroup.transform).WithSubLabel("", 20f, cyan);
            _sellBtn = Button("SELL", gold, () => { G.SellSelected(); }, 22f, _infoGroup.transform).WithSubLabel("", 20f, gold);
            _closeBtn = Button(null, white, () => G.Placement.Select(null), 30f, _infoGroup.transform).WithIcon(ShapeId.IconClose, 34f, white);

            // Placement group
            _placeGroup = Group("Place");
            _placeIcon = new UITowerIcon(_placeGroup.transform, TowerType.Railgun, 90f);
            _placeName = Label("", 34f, white, TextAnchor.MiddleLeft, false, _placeGroup.transform);
            _placeCost = Label("", 22f, gold, TextAnchor.MiddleLeft, false, _placeGroup.transform);
            _placeDesc = Label("", 21f, white, TextAnchor.MiddleLeft, false, _placeGroup.transform);
            _buildBtn = Button("BUILD", cyan, () => G.Placement.ConfirmPlacement(), 30f, _placeGroup.transform).WithIcon(ShapeId.IconCheck, 40f, cyan);
            _cancelBtn = Button("CANCEL", red, () => G.Placement.CancelPlacement(), 30f, _placeGroup.transform).WithIcon(ShapeId.IconClose, 36f, red);

            _banner = Label("", 64f, cyan, TextAnchor.MiddleCenter, true);
            _bannerSub = Label("", 28f, gold, TextAnchor.MiddleCenter);

            G.Placement.Changed += () => { if (IsVisible) RefreshMode(); };
        }

        private GameObject Group(string name)
        {
            var go = new GameObject(name) { layer = Layers.UI };
            go.transform.SetParent(R, false);
            return go;
        }

        public void OnSessionStarted(GameSession s)
        {
            if (_session != null)
            {
                _session.Events.WaveStarted -= OnWaveStarted;
                _session.Events.WaveCompleted -= OnWaveCompleted;
                _session.Events.EarlyStartBonus -= OnEarlyBonus;
                _session.Events.TowerUpgraded -= OnTowerChanged;
            }
            _session = s;
            s.Events.WaveStarted += OnWaveStarted;
            s.Events.WaveCompleted += OnWaveCompleted;
            s.Events.EarlyStartBonus += OnEarlyBonus;
            s.Events.TowerUpgraded += OnTowerChanged;
            _lastLives = _lastCredits = _lastWave = -1;
            _lastScore = -1;
            _bannerTime = 99f;
            ShowBanner("WAVE 1 INCOMING", "Build towers beside the road", C(Palette.Wave));
            RefreshMode();
        }

        public void OnStateChanged(GameState s)
        {
            RefreshMode();
        }

        private void OnWaveStarted(WavePlan p) => ShowBanner("WAVE " + p.Number, p.Number == 4 ? "Tanks detected" : (p.Number == 8 ? "Armored units detected" : p.TotalEnemies + " hostiles"), C(Palette.Wave));
        private void OnWaveCompleted(int wave, int reward) => ShowBanner("WAVE " + wave + " CLEARED", "+" + reward + " credits", C(Palette.Credits));
        private void OnEarlyBonus(int credits, float seconds) { if (credits > 0) ShowBanner("EARLY START", "+" + credits + " credits", C(Palette.Credits)); }
        private void OnTowerChanged(Tower t) { if (t == _infoTower) { _inspected = -1; RefreshInfo(true); } }

        private void ShowBanner(string title, string sub, Color color)
        {
            _banner.SetText(title);
            _bannerSub.SetText(sub);
            _bannerColor = color;
            _banner.SetColor(color);
            _bannerTime = 0f;
        }

        private void OnTowerButton(TowerType type)
        {
            var p = G.Placement;
            if (p.Mode == InteractionMode.Placing && p.PlacingType == type) p.CancelPlacement();
            else p.BeginPlacement(type);
        }

        private void OnUpgrade(int option)
        {
            var t = G.Placement.Selected;
            if (t == null) return;
            // First tap inspects, second tap buys.
            if (_inspected != option)
            {
                _inspected = option;
                RefreshInfo(true);
                return;
            }
            var path = _options[option].path;
            if (G.UpgradeSelected(path)) _inspected = -1;
            RefreshInfo(true);
        }

        // ------------------------------------------------------------ Layout

        public override void Layout()
        {
            Rect safe = Safe;
            float topH = UILayout.TopBarHeight, botH = UILayout.BottomBarHeight;
            Rect top = new Rect(safe.xMin, safe.yMax - topH, safe.width, topH);
            Rect bottom = new Rect(safe.xMin, safe.yMin, safe.width, botH);
            Blockers.Clear();
            Blockers.Add(new Rect(top.xMin, top.yMin, top.width, Screen.height - top.yMin));
            Blockers.Add(new Rect(bottom.xMin, 0f, bottom.width, bottom.yMax));
            _top.SetRect(new Rect(top.xMin - S(4), top.yMin, top.width + S(8), top.height + S(4)));
            _bottom.SetRect(new Rect(bottom.xMin - S(4), bottom.yMin - S(4), bottom.width + S(8), bottom.height));

            float cy = top.center.y, x0 = top.xMin;
            _waveIcon.SetShape(ShapeId.IconWave, C(Palette.Wave), 40f); _waveIcon.SetPosition(new Vector2(x0 + S(48), cy));
            Cap(_waveValue, 34f); _waveValue.SetPosition(x0 + S(82), cy);
            _livesIcon.SetShape(ShapeId.IconLives, C(Palette.Lives), 40f); _livesIcon.SetPosition(new Vector2(x0 + S(300), cy));
            Cap(_livesValue, 38f); _livesValue.SetPosition(x0 + S(332), cy);
            _creditsIcon.SetShape(ShapeId.IconCredits, C(Palette.Credits), 40f); _creditsIcon.SetPosition(new Vector2(x0 + S(450), cy));
            Cap(_creditsValue, 38f); _creditsValue.SetPosition(x0 + S(482), cy);
            Cap(_scoreCaption, 15f); _scoreCaption.SetPosition(x0 + S(650), cy + S(22));
            Cap(_scoreValue, 28f); _scoreValue.SetPosition(x0 + S(650), cy - S(10));
            _scoreValue.FitWidth(S(190));
            float bw = S(96), bh = S(84);
            _pauseBtn.SetRect(new Rect(top.xMax - S(14) - bw, cy - bh * 0.5f, bw, bh));
            _speedBtn.SetRect(new Rect(top.xMax - S(14) - bw * 2f - S(12), cy - bh * 0.5f, bw, bh));

            float pad = S(20), gap = S(12);
            float bx0 = bottom.xMin + pad, bx1 = bottom.xMax - pad, by0 = bottom.yMin + pad, byTop = bottom.yMax - pad;
            float width = bx1 - bx0;

            // Build group
            Cap(_status, 26f);
            _status.SetPosition(bx0 + S(6), byTop - S(42));
            _status.FitWidth(width - S(400));
            _waveBtn.SetRect(new Rect(bx1 - S(380), byTop - S(86), S(380), S(86)));
            float tw = (width - gap * 5f) / 6f, th = S(196);
            for (int i = 0; i < _towerBtns.Length; i++)
                _towerBtns[i].SetRect(new Rect(bx0 + i * (tw + gap), by0, tw, th));

            // Info group
            float slot = (width - gap * 3f) / 4f, rowH = S(140);
            _infoIcon.SetPosition(new Vector2(bx0 + S(50), byTop - S(50)));
            Cap(_infoName, 34f); _infoName.SetPosition(bx0 + S(110), byTop - S(30));
            Cap(_infoLevel, 22f); _infoLevel.SetPosition(bx0 + S(112), byTop - S(72));
            Cap(_infoDesc, 21f); _infoDesc.SetPosition(bx0 + S(6), byTop - S(118)); _infoDesc.FitWidth(width - S(10));
            _closeBtn.SetRect(new Rect(bx1 - S(84), byTop - S(84), S(84), S(84)));
            _slotA = new Rect(bx0, by0, slot, rowH);
            _slotAWide = new Rect(bx0, by0, slot * 2f + gap, rowH);
            _upgA.SetRect(_slotA);
            _upgB.SetRect(new Rect(bx0 + (slot + gap), by0, slot, rowH));
            _targetBtn.SetRect(new Rect(bx0 + 2f * (slot + gap), by0, slot, rowH));
            _sellBtn.SetRect(new Rect(bx0 + 3f * (slot + gap), by0, slot, rowH));

            // Placement group
            _placeIcon.SetPosition(new Vector2(bx0 + S(50), byTop - S(50)));
            Cap(_placeName, 34f); _placeName.SetPosition(bx0 + S(110), byTop - S(30));
            Cap(_placeCost, 22f); _placeCost.SetPosition(bx0 + S(112), byTop - S(72));
            Cap(_placeDesc, 21f); _placeDesc.SetPosition(bx0 + S(6), byTop - S(118)); _placeDesc.FitWidth(width - S(10));
            _buildBtn.SetRect(new Rect(bx0, by0, slot * 2f + gap, rowH));
            _cancelBtn.SetRect(new Rect(bx0 + 2f * (slot + gap), by0, slot * 2f + gap, rowH));

            Rect field = UILayout.FieldArea;
            Cap(_banner, 58f); _banner.SetPosition(field.center.x, field.yMax - S(150));
            _banner.FitWidth(field.width * 0.9f);
            Cap(_bannerSub, 28f); _bannerSub.SetPosition(field.center.x, field.yMax - S(225));

            RefreshMode();
        }

        // ------------------------------------------------------------ Refresh

        private void RefreshMode()
        {
            if (_session == null || G.Session != _session) return;
            var p = G.Placement;
            bool over = G.Flow.State == GameState.GameOver;
            bool placing = p.Mode == InteractionMode.Placing && !over;
            bool info = !placing && p.Selected != null && !over;
            _placeGroup.SetActive(placing);
            _infoGroup.SetActive(info);
            _buildGroup.SetActive(!placing && !info);
            if (!info) { _infoTower = null; _inspected = -1; }
            if (placing) RefreshPlacement();
            if (info) RefreshInfo(p.Selected != _infoTower);
            RefreshBuildBar();
        }

        private void RefreshBuildBar()
        {
            var s = _session;
            var p = G.Placement;
            for (int i = 0; i < _towerBtns.Length; i++)
            {
                var def = s.Config.Tower(_towerOrder[i]);
                _towerBtns[i].Interactable = s.Economy.CanAfford(def.cost) && s.Phase != RunPhase.Over;
                _towerBtns[i].Selected = p.Mode == InteractionMode.Placing && p.PlacingType == _towerOrder[i];
            }
            bool canStart = s.Phase == RunPhase.Preparing || s.Phase == RunPhase.Intermission;
            _waveBtn.SetVisible(canStart && G.Flow.State != GameState.GameOver);
            if (s.Phase == RunPhase.Preparing)
            {
                _waveBtn.SetText("START WAVE 1");
                _waveBtn.SetSubLabel("", Color.white);
            }
            else if (s.Phase == RunPhase.Intermission)
            {
                _waveBtn.SetText("NEXT WAVE");
                int bonus = s.EarlyStartBonusPreview;
                _waveBtn.SetSubLabel(bonus > 0 ? "EARLY BONUS +" + bonus : "", C(Palette.Credits));
            }
        }

        private void RefreshPlacement()
        {
            var p = G.Placement;
            var def = _session.Config.Tower(p.PlacingType);
            _placeIcon.SetType(p.PlacingType, 90f);
            _placeName.SetText(def.displayName.ToUpperInvariant());
            _placeName.SetColor(C(Palette.ForTower(p.PlacingType)));
            _placeCost.SetText("COST " + def.cost + "  ·  " + def.role.ToUpperInvariant());
            string hint;
            if (!p.HasGhostPosition) hint = "Touch the battlefield to position the tower, then tap it again or press BUILD.";
            else switch (p.GhostResult)
            {
                case PlacementResult.Valid: hint = "Valid position. " + StatsLine(def.attackMode, UpgradeManager.ComputeStats(def, 1, Specialization.None)); break;
                case PlacementResult.OnRoad: hint = "Cannot build on the road."; break;
                case PlacementResult.TooCloseToRoad: hint = "Too close to the road."; break;
                case PlacementResult.OverlapsTower: hint = "Overlaps another tower."; break;
                case PlacementResult.BlockedByPortal: hint = "Too close to a portal."; break;
                default: hint = "Outside the battlefield."; break;
            }
            _placeDesc.SetText(hint);
            _placeDesc.SetColor(p.HasGhostPosition && !p.GhostValid ? C(Palette.Invalid) : UIColors.White);
            _buildBtn.Interactable = p.GhostValid && _session.Economy.CanAfford(def.cost);
        }

        private string StatsLine(AttackMode mode, TowerStats s)
        {
            _sb.Length = 0;
            switch (mode)
            {
                case AttackMode.Pulse:
                    _sb.Append("AREA DMG ").Append(s.damage.ToString("0.#")).Append("  ·  RADIUS ").Append(s.range.ToString("0.0"))
                       .Append("  ·  ").Append((1f / s.cooldown).ToString("0.0")).Append("/s");
                    if (s.slowAmount > 0f) _sb.Append("  ·  SLOW ").Append((s.slowAmount * 100f).ToString("0")).Append('%');
                    break;
                case AttackMode.Beam:
                    _sb.Append("DPS ").Append(s.damage.ToString("0.#")).Append("  ·  RANGE ").Append(s.range.ToString("0.0"))
                       .Append("  ·  BEAM ").Append(s.beamDuration.ToString("0.#")).Append("s / CD ").Append(s.cooldown.ToString("0.#")).Append('s')
                       .Append("  ·  WIDTH ").Append(s.beamWidth.ToString("0.00"));
                    break;
                default:
                    _sb.Append("DMG ").Append(s.damage.ToString("0.#"));
                    if (s.shotsPerBurst > 1) _sb.Append(" x").Append(s.shotsPerBurst);
                    _sb.Append("  ·  RANGE ").Append(s.range.ToString("0.0"));
                    _sb.Append("  ·  ").Append(s.cooldown < 1f ? (1f / s.cooldown).ToString("0.#") + "/s" : "CD " + s.cooldown.ToString("0.#") + "s");
                    if (s.aoeRadius > 0f) _sb.Append("  ·  AOE ").Append(s.aoeRadius.ToString("0.00"));
                    if (s.pierce > 0) _sb.Append("  ·  PIERCE ").Append(s.pierce);
                    if (s.executeThreshold > 0f) _sb.Append("  ·  x").Append(s.executeMultiplier.ToString("0.#")).Append(" <").Append((s.executeThreshold * 100f).ToString("0")).Append('%');
                    break;
            }
            if (s.armorPierce > 0f) _sb.Append("  ·  AP ").Append(s.armorPierce.ToString("0"));
            return _sb.ToString();
        }

        private void RefreshInfo(bool full)
        {
            var t = G.Placement.Selected;
            if (t == null) return;
            if (t != _infoTower) { _infoTower = t; _inspected = -1; full = true; }
            var def = t.Definition;
            Color towerColor = C(Palette.ForTower(t.Type));
            if (full)
            {
                _infoIcon.SetType(t.Type, 90f);
                _infoName.SetText(def.displayName.ToUpperInvariant());
                _infoName.SetColor(towerColor);
            }
            string spec = t.Specialization == Specialization.None ? "BASE" : def.GetPath(t.Specialization).name.ToUpperInvariant();
            _infoLevel.SetText("LEVEL " + t.Level + "  ·  " + spec + "  ·  " + t.Kills + " KILLS");

            int n = _session.Upgrades.GetOptions(t, _options);
            if (_inspected >= n) _inspected = -1;
            if (_inspected >= 0)
            {
                var o = _options[_inspected];
                _infoDesc.SetText(o.pathName.ToUpperInvariant() + (o.targetLevel == 3 ? " II" : "") + ": " + o.summary + ". Tap again to buy.");
                _infoDesc.SetColor(C(Palette.Credits));
            }
            else
            {
                _infoDesc.SetText(StatsLine(def.attackMode, t.Stats));
                _infoDesc.SetColor(UIColors.White);
            }

            Rect wantA = n == 2 ? _slotA : _slotAWide;
            if (_upgA.Rect != wantA) _upgA.SetRect(wantA);
            _upgA.SetVisible(true);
            _upgB.SetVisible(n == 2);
            if (n >= 1) ConfigureUpgrade(_upgA, _options[0], 0, towerColor);
            if (n == 2) ConfigureUpgrade(_upgB, _options[1], 1, towerColor);
            if (n == 0)
            {
                _upgA.SetText("MAX LEVEL");
                _upgA.SetSubLabel(spec, towerColor);
                _upgA.Interactable = false;
                _upgA.Selected = false;
            }

            bool pulse = t.Mode == AttackMode.Pulse;
            _targetBtn.Interactable = !pulse;
            _targetBtn.SetSubLabel(pulse ? "ALL IN RANGE" : EnumMeta.PriorityName(t.Priority).ToUpperInvariant(), C(Palette.Wave));
            _sellBtn.SetSubLabel("+" + _session.SellValue(t), C(Palette.Credits));
        }

        private void ConfigureUpgrade(UIButton b, UpgradeOption o, int index, Color towerColor)
        {
            string name = o.pathName.ToUpperInvariant() + (o.targetLevel == 3 ? " II" : "");
            b.SetText(name);
            bool inspected = _inspected == index;
            b.Selected = inspected;
            b.SetAccent(index == 0 ? towerColor.Whiten(0.35f) : towerColor);
            b.Interactable = true;
            bool affordable = _session.Economy.CanAfford(o.cost);
            b.SetSubLabel((inspected ? "BUY " : "") + o.cost, affordable ? C(Palette.Credits) : C(Palette.Invalid));
        }

        // ------------------------------------------------------------ Per-frame

        public override void Tick(float dt)
        {
            var s = _session;
            if (s == null || G.Session != s) return;

            if (s.Lives != _lastLives)
            {
                if (_lastLives >= 0 && s.Lives < _lastLives) _livesFlash = 1f;
                _lastLives = s.Lives;
                _livesValue.SetText(s.Lives.ToString());
            }
            if (s.Economy.Credits != _lastCredits)
            {
                if (_lastCredits >= 0 && s.Economy.Credits > _lastCredits) _creditsFlash = 0.6f;
                _lastCredits = s.Economy.Credits;
                _creditsValue.SetText(Thousands(s.Economy.Credits));
                RefreshBuildBar();
                if (G.Placement.Mode == InteractionMode.Placing) RefreshPlacement();
                if (G.Placement.Selected != null) RefreshInfo(false);
            }
            if (s.WaveNumber != _lastWave)
            {
                _lastWave = s.WaveNumber;
                _waveValue.SetText("WAVE " + Mathf.Max(1, s.WaveNumber));
            }
            if (s.Score.Score != _lastScore)
            {
                _lastScore = s.Score.Score;
                _scoreValue.SetText(Thousands(_lastScore));
            }
            _livesFlash = Mathf.MoveTowards(_livesFlash, 0f, dt * 2f);
            _creditsFlash = Mathf.MoveTowards(_creditsFlash, 0f, dt * 3f);
            _livesValue.SetColor(Color.Lerp(C(Palette.Lives), Color.white, _livesFlash));
            _livesIcon.T.localScale = Vector3.one * (1f + 0.35f * _livesFlash);
            _creditsIcon.T.localScale = Vector3.one * (1f + 0.2f * _creditsFlash);

            _speedBtn.SetText(G.Flow.GameSpeed.ToString("0") + "x");

            if (_buildGroup.activeSelf)
            {
                switch (s.Phase)
                {
                    case RunPhase.Preparing:
                        _status.SetText("Build your defenses, then start wave 1.");
                        break;
                    case RunPhase.WaveActive:
                        var plan = s.Waves.CurrentPlan;
                        int remaining = plan != null ? plan.TotalEnemies - s.Waves.SpawnedThisWave + s.Enemies.Count : s.Enemies.Count;
                        _status.SetText("Wave " + s.WaveNumber + "  ·  " + remaining + " hostiles remaining");
                        break;
                    case RunPhase.Intermission:
                        _status.SetText("Next wave in " + Mathf.CeilToInt(s.IntermissionRemaining) + "s");
                        RefreshBuildBar();
                        break;
                    default:
                        _status.SetText("");
                        break;
                }
            }
            if (_infoGroup.activeSelf && _infoTower != null) RefreshInfo(false);

            // Banner animation
            _bannerTime += dt;
            const float hold = 1.6f, fade = 0.6f;
            float a = _bannerTime < 0.2f ? _bannerTime / 0.2f : (_bannerTime < hold ? 1f : Mathf.Clamp01(1f - (_bannerTime - hold) / fade));
            bool showBanner = a > 0.001f;
            _banner.SetVisible(showBanner);
            _bannerSub.SetVisible(showBanner);
            if (showBanner)
            {
                _banner.SetColor(_bannerColor.WithAlpha(a));
                _bannerSub.SetColor(C(Palette.Credits).WithAlpha(a));
            }
        }

        public override bool OnBack()
        {
            var p = G.Placement;
            if (p.Mode == InteractionMode.Placing) { p.CancelPlacement(); return true; }
            if (p.Selected != null) { p.Select(null); return true; }
            if (G.Flow.States.IsSimulating) { G.TogglePause(); return true; }
            return false;
        }
    }
}
