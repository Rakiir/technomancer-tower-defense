using System;
using System.Collections.Generic;
using Technomancer.Core;

namespace Technomancer.Tests
{
    /// <summary>In-memory save storage for tests.</summary>
    public sealed class MemoryStorage : ISaveStorage
    {
        public readonly Dictionary<string, string> Files = new Dictionary<string, string>();
        public bool FailWrites;

        public bool Exists(string name) => Files.ContainsKey(name);
        public string Read(string name) => Files[name];
        public void Write(string name, string content)
        {
            if (FailWrites) throw new System.IO.IOException("disk full");
            Files[name] = content;
        }
        public void Delete(string name) => Files.Remove(name);
        public void Copy(string from, string to) => Files[to] = Files[from];
    }

    public static class TestUtil
    {
        public const float Dt = 1f / 60f;

        /// <summary>Config whose enemies barely move, for deterministic tower tests.</summary>
        public static GameConfig StationaryEnemies(float health = 100000f)
        {
            var cfg = DefaultGameConfig.Create();
            foreach (var e in cfg.enemies)
            {
                e.speed = 0.0001f;
                e.maxHealth = health;
            }
            cfg.economy.startingCredits = 100000;
            return cfg;
        }

        public static void Run(GameSession s, float seconds)
        {
            int steps = (int)Math.Round(seconds / Dt);
            for (int i = 0; i < steps; i++) s.Tick(Dt);
        }

        /// <summary>Finds a buildable position whose distance to a road point is within [min, max].</summary>
        public static Vec2 SpotNearRoadPoint(GameSession s, Vec2 roadPoint, float maxDistance)
        {
            Vec2 best = Vec2.Zero;
            float bestD = float.MaxValue;
            for (float r = s.Placement.MinRoadDistance; r <= maxDistance; r += 0.1f)
                for (int a = 0; a < 36; a++)
                {
                    Vec2 p = roadPoint + Vec2.FromAngleDegrees(a * 10f) * r;
                    if (s.CheckPlacement(p) != PlacementResult.Valid) continue;
                    float d = Vec2.Distance(p, roadPoint);
                    if (d < bestD) { bestD = d; best = p; }
                }
            if (bestD == float.MaxValue) throw new InvalidOperationException("No spot near " + roadPoint);
            return best;
        }

        /// <summary>Builds a tower next to the road at the given road distance (searching along the road if needed).</summary>
        public static Tower BuildNear(GameSession s, TowerType type, float roadDistance, out Vec2 roadPoint)
        {
            var map = s.Map;
            float range = s.Config.Tower(type).range;
            for (float offset = 0f; offset < 20f; offset += 0.5f)
            {
                foreach (float sign in new[] { 1f, -1f })
                {
                    float d = roadDistance + offset * sign;
                    if (d < map.EntranceDistance + 1f || d > map.ExitDistance - 1f) continue;
                    roadPoint = map.Road.Sample(d);
                    try
                    {
                        Vec2 spot = SpotNearRoadPoint(s, roadPoint, Math.Min(range * 0.8f, s.Placement.MinRoadDistance + 0.6f));
                        if (s.TryBuildTower(type, spot, out var t) == BuildResult.Success) return t;
                    }
                    catch (InvalidOperationException) { }
                }
            }
            throw new InvalidOperationException("Could not build " + type);
        }
    }
}
