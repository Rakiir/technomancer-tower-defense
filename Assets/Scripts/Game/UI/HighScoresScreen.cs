using System;
using System.Globalization;
using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Local top-10 leaderboard and lifetime statistics. All data is stored on the device.</summary>
    public sealed class HighScoresScreen : UIScreen
    {
        protected override int SortBase => 20;

        private const int Rows = 10;
        private const int StatLines = 8;

        private UIPanel _bg;
        private UILabel _title, _empty;
        private UIButton _tabRecords, _tabStats, _back;
        private readonly UILabel[] _rank = new UILabel[Rows];
        private readonly UILabel[] _score = new UILabel[Rows];
        private readonly UILabel[] _wave = new UILabel[Rows];
        private readonly UILabel[] _detail = new UILabel[Rows];
        private UILabel _hRank, _hScore, _hWave;
        private readonly UILabel[] _statName = new UILabel[StatLines];
        private readonly UILabel[] _statValue = new UILabel[StatLines];
        private UILabel _usageTitle, _killsTitle;
        private readonly UITowerIcon[] _towerIcons = new UITowerIcon[EnumMeta.TowerTypeCount];
        private readonly UILabel[] _towerCounts = new UILabel[EnumMeta.TowerTypeCount];
        private readonly UIIcon[] _enemyIcons = new UIIcon[EnumMeta.EnemyTypeCount];
        private readonly UILabel[] _enemyCounts = new UILabel[EnumMeta.EnemyTypeCount];
        private bool _showStats;

        private static readonly string[] StatCaptions =
        {
            "Runs played", "Highest score", "Highest wave", "Enemies destroyed",
            "Towers built", "Upgrades bought", "Total play time", "Average wave",
        };

        protected override void Build()
        {
            Modal = true;
            _bg = new UIPanel(R, new Color(0.02f, 0.025f, 0.07f, 0.94f), Color.clear, 0f, 0f, 0);
            _title = new UILabel(R, "HIGH SCORES", S(52f), C(Palette.Credits), TextAnchor.MiddleCenter, true, 6);
            _tabRecords = Button("TOP 10", C(Palette.Credits), () => SetTab(false), 28f);
            _tabStats = Button("STATISTICS", C(Palette.Wave), () => SetTab(true), 28f);
            _back = Button("BACK", UIColors.White, () => M.CloseHighScores(), 30f).WithIcon(ShapeId.IconClose, 30f, UIColors.White);
            _empty = new UILabel(R, "No runs recorded yet.\nDefend the core to set a score!", S(28f), UIColors.Dim, TextAnchor.MiddleCenter, false, 6);

            _hRank = new UILabel(R, "#", S(20f), UIColors.Dim, TextAnchor.MiddleLeft, false, 6);
            _hScore = new UILabel(R, "SCORE", S(20f), UIColors.Dim, TextAnchor.MiddleLeft, false, 6);
            _hWave = new UILabel(R, "WAVE", S(20f), UIColors.Dim, TextAnchor.MiddleRight, false, 6);
            for (int i = 0; i < Rows; i++)
            {
                _rank[i] = new UILabel(R, (i + 1).ToString(), S(30f), C(Palette.Wave), TextAnchor.MiddleLeft, true, 6);
                _score[i] = new UILabel(R, "", S(30f), UIColors.White, TextAnchor.MiddleLeft, true, 6);
                _wave[i] = new UILabel(R, "", S(30f), C(Palette.Wave), TextAnchor.MiddleRight, true, 6);
                _detail[i] = new UILabel(R, "", S(18f), UIColors.Dim, TextAnchor.MiddleLeft, false, 6);
            }

            for (int i = 0; i < StatLines; i++)
            {
                _statName[i] = new UILabel(R, StatCaptions[i], S(26f), UIColors.Dim, TextAnchor.MiddleLeft, false, 6);
                _statValue[i] = new UILabel(R, "", S(28f), UIColors.White, TextAnchor.MiddleRight, false, 6);
            }
            _usageTitle = new UILabel(R, "TOWERS BUILT", S(22f), UIColors.Dim, TextAnchor.MiddleCenter, false, 6);
            _killsTitle = new UILabel(R, "ENEMIES DESTROYED", S(22f), UIColors.Dim, TextAnchor.MiddleCenter, false, 6);
            for (int i = 0; i < EnumMeta.TowerTypeCount; i++)
            {
                _towerIcons[i] = new UITowerIcon(R, (TowerType)i, 70f, 6);
                _towerCounts[i] = new UILabel(R, "0", S(22f), C(Palette.ForTower((TowerType)i)), TextAnchor.MiddleCenter, false, 6);
            }
            for (int i = 0; i < EnumMeta.EnemyTypeCount; i++)
            {
                _enemyIcons[i] = new UIIcon(R, EnemyShape((EnemyType)i), C(Palette.ForEnemy((EnemyType)i)), 56f, 6);
                _enemyCounts[i] = new UILabel(R, "0", S(22f), C(Palette.ForEnemy((EnemyType)i)), TextAnchor.MiddleCenter, false, 6);
            }
        }

        private static ShapeId EnemyShape(EnemyType t)
        {
            switch (t)
            {
                case EnemyType.Scout: return ShapeId.EnemyScout;
                case EnemyType.Tank: return ShapeId.EnemyTank;
                case EnemyType.Armored: return ShapeId.EnemyArmored;
                default: return ShapeId.EnemyStandard;
            }
        }

        private void SetTab(bool stats)
        {
            _showStats = stats;
            Refresh();
            Layout();
        }

        public override void OnShow()
        {
            _showStats = false;
            Refresh();
            Layout();
        }

        private void Refresh()
        {
            _tabRecords.Selected = !_showStats;
            _tabStats.Selected = _showStats;
            var records = G.Flow.HighScores.Records;
            for (int i = 0; i < Rows; i++)
            {
                bool has = i < records.Count;
                if (has)
                {
                    var r = records[i];
                    _score[i].SetText(Thousands(r.score));
                    _wave[i].SetText(r.highestWave.ToString());
                    _detail[i].SetText(string.Format("{0} #{1}  ·  {2} kills  ·  {3} lives  ·  {4}  ·  {5}",
                        r.mapPattern, r.mapSeed, Thousands(r.enemiesDestroyed), r.livesRemaining,
                        Duration(r.runDurationSeconds), FormatDate(r.dateUtc)));
                }
                bool rowVisible = has && !_showStats;
                _rank[i].SetVisible(rowVisible);
                _score[i].SetVisible(rowVisible);
                _wave[i].SetVisible(rowVisible);
                _detail[i].SetVisible(rowVisible);
            }
            bool headers = !_showStats && records.Count > 0;
            _hRank.SetVisible(headers); _hScore.SetVisible(headers); _hWave.SetVisible(headers);
            _empty.SetVisible(!_showStats && records.Count == 0);

            var st = G.Flow.Save.Data.statistics;
            st.EnsureArrays();
            long upgrades = 0;
            foreach (var u in st.upgradesByType) upgrades += u;
            string[] values =
            {
                Thousands(st.totalRuns), Thousands(st.highestScore), st.highestWave.ToString(),
                Thousands(st.totalEnemiesDestroyed), Thousands(st.totalTowersBuilt), Thousands(upgrades),
                Duration(st.totalPlaytimeSeconds), AverageWave(records),
            };
            for (int i = 0; i < StatLines; i++)
            {
                _statValue[i].SetText(values[i]);
                _statName[i].SetVisible(_showStats);
                _statValue[i].SetVisible(_showStats);
            }
            _usageTitle.SetVisible(_showStats);
            _killsTitle.SetVisible(_showStats);
            for (int i = 0; i < EnumMeta.TowerTypeCount; i++)
            {
                _towerCounts[i].SetText(Thousands(st.towersBuiltByType[i]));
                _towerIcons[i].SetVisible(_showStats);
                _towerCounts[i].SetVisible(_showStats);
            }
            for (int i = 0; i < EnumMeta.EnemyTypeCount; i++)
            {
                _enemyCounts[i].SetText(Thousands(st.enemiesDestroyedByType[i]));
                _enemyIcons[i].SetVisible(_showStats);
                _enemyCounts[i].SetVisible(_showStats);
            }
        }

        private static string AverageWave(System.Collections.Generic.IReadOnlyList<HighScoreRecord> records)
        {
            if (records.Count == 0) return "-";
            double sum = 0;
            foreach (var r in records) sum += r.highestWave;
            return (sum / records.Count).ToString("0.0", CultureInfo.InvariantCulture) + " (top 10)";
        }

        private static string FormatDate(string iso)
        {
            if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d))
                return d.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return "";
        }

        public override void Layout()
        {
            Rect s = Safe;
            _bg.SetRect(new Rect(0, 0, Screen.width, Screen.height));
            float cx = s.center.x;
            float w = Mathf.Min(S(940), s.width * 0.94f);
            float left = cx - w * 0.5f, right = cx + w * 0.5f;

            Cap(_title, 52f); _title.SetPosition(cx, s.yMax - S(90)); _title.FitWidth(w);
            float tabW = (w - S(24)) * 0.5f, tabH = S(90), tabY = s.yMax - S(250);
            _tabRecords.SetRect(new Rect(left, tabY, tabW, tabH));
            _tabStats.SetRect(new Rect(right - tabW, tabY, tabW, tabH));
            float bw = S(420), bh = S(100);
            _back.SetRect(new Rect(cx - bw * 0.5f, s.yMin + S(40), bw, bh));

            float top = tabY - S(50);
            float bottom = s.yMin + S(40) + bh + S(30);
            Cap(_empty, 28f); _empty.SetPosition(cx, (top + bottom) * 0.5f);

            // Records table.
            Cap(_hRank, 20f); Cap(_hScore, 20f); Cap(_hWave, 20f);
            float rankX = left + S(10), scoreX = left + S(90);
            _hRank.SetPosition(rankX, top); _hScore.SetPosition(scoreX, top); _hWave.SetPosition(right - S(10), top);
            float rowH = Mathf.Min(S(112), (top - S(30) - bottom) / Rows);
            float y = top - S(30) - rowH * 0.38f;
            for (int i = 0; i < Rows; i++)
            {
                Cap(_rank[i], 30f); Cap(_score[i], 30f); Cap(_wave[i], 30f); Cap(_detail[i], 18f);
                _rank[i].SetPosition(rankX, y);
                _score[i].SetPosition(scoreX, y);
                _wave[i].SetPosition(right - S(10), y);
                _detail[i].SetPosition(scoreX, y - rowH * 0.4f);
                _detail[i].FitWidth(right - scoreX - S(10));
                y -= rowH;
            }

            // Statistics.
            float sy = top - S(20);
            float lineH = S(62);
            for (int i = 0; i < StatLines; i++)
            {
                Cap(_statName[i], 26f); Cap(_statValue[i], 28f);
                _statName[i].SetPosition(left + S(20), sy);
                _statValue[i].SetPosition(right - S(20), sy);
                sy -= lineH;
            }
            sy -= S(10);
            Cap(_usageTitle, 22f); _usageTitle.SetPosition(cx, sy);
            sy -= S(70);
            float colW = w / EnumMeta.TowerTypeCount;
            for (int i = 0; i < EnumMeta.TowerTypeCount; i++)
            {
                float x = left + colW * (i + 0.5f);
                _towerIcons[i].SetType((TowerType)i, 70f);
                _towerIcons[i].SetPosition(new Vector2(x, sy));
                Cap(_towerCounts[i], 22f); _towerCounts[i].SetPosition(x, sy - S(60));
            }
            sy -= S(130);
            Cap(_killsTitle, 22f); _killsTitle.SetPosition(cx, sy);
            sy -= S(60);
            float ecol = w / EnumMeta.EnemyTypeCount;
            for (int i = 0; i < EnumMeta.EnemyTypeCount; i++)
            {
                float x = left + ecol * (i + 0.5f);
                _enemyIcons[i].SetShape(EnemyShape((EnemyType)i), C(Palette.ForEnemy((EnemyType)i)), 56f);
                _enemyIcons[i].SetPosition(new Vector2(x, sy));
                Cap(_enemyCounts[i], 22f); _enemyCounts[i].SetPosition(x, sy - S(55));
            }
        }

        public override bool OnBack()
        {
            M.CloseHighScores();
            return true;
        }
    }
}
