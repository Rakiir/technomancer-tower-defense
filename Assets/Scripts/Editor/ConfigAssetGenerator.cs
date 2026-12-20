using System.IO;
using Technomancer.Core;
using Technomancer.Game;
using UnityEditor;
using UnityEngine;

namespace Technomancer.EditorTools
{
    /// <summary>
    /// Writes the ScriptableObject configuration assets (one per tower and enemy, plus wave and
    /// balance settings) from <see cref="DefaultGameConfig"/>. Designers then tune the assets in the
    /// Inspector; the game loads them from Resources/TechnomancerConfig at startup.
    /// </summary>
    public static class ConfigAssetGenerator
    {
        public const string Folder = "Assets/Resources/Config";
        public const string DatabasePath = "Assets/Resources/" + ConfigDatabase.ResourcePath + ".asset";

        public static bool AssetsExist => File.Exists(DatabasePath);

        [MenuItem("Technomancer/Generate Default Config Assets")]
        public static void GenerateFromMenu()
        {
            if (AssetsExist && !EditorUtility.DisplayDialog("Regenerate config assets?",
                    "This overwrites all tower, enemy, wave and balance assets with the built-in defaults.", "Overwrite", "Cancel"))
                return;
            Generate();
        }

        public static void Generate()
        {
            var defaults = DefaultGameConfig.Create();
            Directory.CreateDirectory(Folder);

            var db = LoadOrCreate<ConfigDatabase>(DatabasePath);
            db.towers = new TowerConfig[EnumMeta.TowerTypeCount];
            for (int i = 0; i < EnumMeta.TowerTypeCount; i++)
            {
                var def = defaults.towers[i];
                var asset = LoadOrCreate<TowerConfig>(Folder + "/Tower_" + def.type + ".asset");
                asset.definition = def.Clone();
                EditorUtility.SetDirty(asset);
                db.towers[i] = asset;
            }
            db.enemies = new EnemyConfig[EnumMeta.EnemyTypeCount];
            for (int i = 0; i < EnumMeta.EnemyTypeCount; i++)
            {
                var def = defaults.enemies[i];
                var asset = LoadOrCreate<EnemyConfig>(Folder + "/Enemy_" + def.type + ".asset");
                asset.definition = def.Clone();
                EditorUtility.SetDirty(asset);
                db.enemies[i] = asset;
            }
            var waves = LoadOrCreate<WaveConfig>(Folder + "/Waves.asset");
            waves.settings = defaults.waves;
            EditorUtility.SetDirty(waves);
            db.waves = waves;

            var balance = LoadOrCreate<GameBalanceConfig>(Folder + "/Balance.asset");
            balance.map = defaults.map;
            balance.economy = defaults.economy;
            balance.scoring = defaults.scoring;
            balance.simulation = defaults.simulation;
            EditorUtility.SetDirty(balance);
            db.balance = balance;

            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var errors = ConfigProvider.FromDatabase(db).Validate();
            if (errors.Count > 0) Debug.LogError("[Technomancer] Generated config failed validation:\n" + string.Join("\n", errors.ToArray()));
            else Debug.Log("[Technomancer] Config assets written to " + Folder);
        }

        [MenuItem("Technomancer/Validate Config Assets")]
        public static void Validate()
        {
            var db = AssetDatabase.LoadAssetAtPath<ConfigDatabase>(DatabasePath);
            if (db == null) { Debug.LogWarning("[Technomancer] No config assets found; the game will use built-in defaults."); return; }
            var errors = ConfigProvider.FromDatabase(db).Validate();
            if (errors.Count == 0) Debug.Log("[Technomancer] Config assets are valid.");
            else Debug.LogError("[Technomancer] Config errors:\n" + string.Join("\n", errors.ToArray()));
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
