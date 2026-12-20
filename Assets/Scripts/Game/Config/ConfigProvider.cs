using System;
using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Builds the runtime <see cref="GameConfig"/> from ScriptableObject assets, cloning the data so
    /// play sessions never modify the assets. Falls back to the built-in defaults (with a warning)
    /// if assets are missing or invalid.
    /// </summary>
    public static class ConfigProvider
    {
        public static GameConfig Load()
        {
            var db = Resources.Load<ConfigDatabase>(ConfigDatabase.ResourcePath);
            if (db == null)
            {
                Debug.LogWarning("[Technomancer] Config assets not found in Resources; using built-in defaults.");
                return DefaultGameConfig.Create();
            }
            try
            {
                var cfg = FromDatabase(db);
                var errors = cfg.Validate();
                if (errors.Count == 0) return cfg;
                Debug.LogError("[Technomancer] Invalid config assets, using defaults:\n" + string.Join("\n", errors.ToArray()));
            }
            catch (Exception e)
            {
                Debug.LogError("[Technomancer] Failed to read config assets, using defaults: " + e);
            }
            return DefaultGameConfig.Create();
        }

        public static GameConfig FromDatabase(ConfigDatabase db)
        {
            var defaults = DefaultGameConfig.Create();
            var cfg = new GameConfig();
            for (int i = 0; i < EnumMeta.TowerTypeCount; i++) cfg.towers[i] = defaults.towers[i];
            for (int i = 0; i < EnumMeta.EnemyTypeCount; i++) cfg.enemies[i] = defaults.enemies[i];
            if (db.towers != null)
                foreach (var t in db.towers)
                    if (t != null && t.definition != null) cfg.towers[(int)t.definition.type] = t.definition.Clone();
            if (db.enemies != null)
                foreach (var e in db.enemies)
                    if (e != null && e.definition != null) cfg.enemies[(int)e.definition.type] = e.definition.Clone();
            cfg.waves = db.waves != null ? Copy(db.waves.settings) : defaults.waves;
            if (db.balance != null)
            {
                cfg.map = Copy(db.balance.map);
                cfg.economy = Copy(db.balance.economy);
                cfg.scoring = Copy(db.balance.scoring);
                cfg.simulation = Copy(db.balance.simulation);
            }
            return cfg;
        }

        private static T Copy<T>(T source) where T : class, new()
        {
            if (source == null) return new T();
            return JsonUtility.FromJson<T>(JsonUtility.ToJson(source));
        }
    }
}
