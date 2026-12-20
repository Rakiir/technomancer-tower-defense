using System;
using System.Collections.Generic;

namespace Technomancer.Core
{
    [Serializable]
    public class SettingsData
    {
        public float musicVolume = 0.6f;
        public float sfxVolume = 0.8f;
        public bool musicMuted;
        public bool sfxMuted;
        public bool showAllRanges;

        public SettingsData Clone() => (SettingsData)MemberwiseClone();
    }

    /// <summary>Everything persisted on the device. No accounts, no network.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public SettingsData settings = new SettingsData();
        public List<HighScoreRecord> highScores = new List<HighScoreRecord>();
        public PlayerStatistics statistics = new PlayerStatistics();

        public static SaveData CreateDefault() => new SaveData();
    }

    /// <summary>Converts <see cref="SaveData"/> to and from JSON, sanitising every value on load.</summary>
    public static class SaveSerializer
    {
        public static string ToJson(SaveData data)
        {
            var w = new MiniJson.Writer();
            w.BeginObject();
            w.Field("version", data.version);

            w.Key("settings").BeginObject();
            w.Field("musicVolume", data.settings.musicVolume);
            w.Field("sfxVolume", data.settings.sfxVolume);
            w.Field("musicMuted", data.settings.musicMuted);
            w.Field("sfxMuted", data.settings.sfxMuted);
            w.Field("showAllRanges", data.settings.showAllRanges);
            w.EndObject();

            w.Key("highScores").BeginArray();
            foreach (var r in data.highScores)
            {
                w.BeginObject();
                w.Field("score", r.score);
                w.Field("highestWave", r.highestWave);
                w.Field("enemiesDestroyed", r.enemiesDestroyed);
                w.Field("livesRemaining", r.livesRemaining);
                w.Field("runDurationSeconds", r.runDurationSeconds);
                w.Field("mapSeed", r.mapSeed);
                w.Field("mapPattern", r.mapPattern ?? "");
                w.Field("dateUtc", r.dateUtc ?? "");
                w.EndObject();
            }
            w.EndArray();

            var s = data.statistics;
            s.EnsureArrays();
            w.Key("statistics").BeginObject();
            w.Field("totalRuns", s.totalRuns);
            w.Field("totalEnemiesDestroyed", s.totalEnemiesDestroyed);
            w.Field("highestWave", s.highestWave);
            w.Field("highestScore", s.highestScore);
            w.Field("totalPlaytimeSeconds", s.totalPlaytimeSeconds);
            w.Field("totalTowersBuilt", s.totalTowersBuilt);
            w.Field("towersBuiltByType", s.towersBuiltByType);
            w.Field("upgradesByType", s.upgradesByType);
            w.Field("enemiesDestroyedByType", s.enemiesDestroyedByType);
            w.EndObject();

            w.EndObject();
            return w.ToString();
        }

        /// <summary>Parses and sanitises save JSON. Throws FormatException when the structure is unusable.</summary>
        public static SaveData FromJson(string json)
        {
            var root = MiniJson.Parse(json) as Dictionary<string, object>;
            if (root == null) throw new FormatException("Save root is not an object");
            var data = new SaveData();
            int version = (int)MiniJson.GetNumber(root, "version", -1);
            if (version < 1) throw new FormatException("Missing or invalid save version");
            if (version > SaveData.CurrentVersion) throw new FormatException("Save is from a newer version (" + version + ")");
            data.version = SaveData.CurrentVersion;

            var st = MiniJson.GetObject(root, "settings");
            data.settings.musicVolume = Clamp01((float)MiniJson.GetNumber(st, "musicVolume", data.settings.musicVolume));
            data.settings.sfxVolume = Clamp01((float)MiniJson.GetNumber(st, "sfxVolume", data.settings.sfxVolume));
            data.settings.musicMuted = MiniJson.GetBool(st, "musicMuted", false);
            data.settings.sfxMuted = MiniJson.GetBool(st, "sfxMuted", false);
            data.settings.showAllRanges = MiniJson.GetBool(st, "showAllRanges", false);

            var hs = MiniJson.GetArray(root, "highScores");
            if (hs != null)
            {
                foreach (var item in hs)
                {
                    var o = item as Dictionary<string, object>;
                    if (o == null) continue;
                    var r = new HighScoreRecord
                    {
                        score = NonNegLong(MiniJson.GetNumber(o, "score", 0)),
                        highestWave = NonNegInt(MiniJson.GetNumber(o, "highestWave", 0)),
                        enemiesDestroyed = NonNegInt(MiniJson.GetNumber(o, "enemiesDestroyed", 0)),
                        livesRemaining = NonNegInt(MiniJson.GetNumber(o, "livesRemaining", 0)),
                        runDurationSeconds = (float)Math.Max(0, MiniJson.GetNumber(o, "runDurationSeconds", 0)),
                        mapSeed = (int)MiniJson.GetNumber(o, "mapSeed", 0),
                        mapPattern = MiniJson.GetString(o, "mapPattern", ""),
                        dateUtc = MiniJson.GetString(o, "dateUtc", ""),
                    };
                    if (r.score > 0) data.highScores.Add(r);
                }
            }

            var so = MiniJson.GetObject(root, "statistics");
            var s = data.statistics;
            s.totalRuns = NonNegInt(MiniJson.GetNumber(so, "totalRuns", 0));
            s.totalEnemiesDestroyed = NonNegLong(MiniJson.GetNumber(so, "totalEnemiesDestroyed", 0));
            s.highestWave = NonNegInt(MiniJson.GetNumber(so, "highestWave", 0));
            s.highestScore = NonNegLong(MiniJson.GetNumber(so, "highestScore", 0));
            s.totalPlaytimeSeconds = Math.Max(0, MiniJson.GetNumber(so, "totalPlaytimeSeconds", 0));
            s.totalTowersBuilt = NonNegLong(MiniJson.GetNumber(so, "totalTowersBuilt", 0));
            s.towersBuiltByType = MiniJson.GetLongArray(so, "towersBuiltByType", EnumMeta.TowerTypeCount);
            s.upgradesByType = MiniJson.GetLongArray(so, "upgradesByType", EnumMeta.TowerTypeCount);
            s.enemiesDestroyedByType = MiniJson.GetLongArray(so, "enemiesDestroyedByType", EnumMeta.EnemyTypeCount);
            return data;
        }

        private static float Clamp01(float v) => float.IsNaN(v) ? 0f : MathUtil.Clamp01(v);
        private static int NonNegInt(double v) => v <= 0 || double.IsNaN(v) ? 0 : (v > int.MaxValue ? int.MaxValue : (int)v);
        private static long NonNegLong(double v) => v <= 0 || double.IsNaN(v) ? 0 : (v > 9e15 ? (long)9e15 : (long)v);
    }
}
