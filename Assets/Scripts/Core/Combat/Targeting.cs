using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>Selects a target from a candidate list according to a tower's priority.</summary>
    public static class Targeting
    {
        public static Enemy Select(TargetPriority priority, Vec2 towerPosition, float range, List<Enemy> candidates, float minDistanceAlongRoad = float.MinValue)
        {
            Enemy best = null;
            float bestScore = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                var e = candidates[i];
                if (!e.IsAlive || e.Distance < minDistanceAlongRoad) continue;
                float reach = range + e.Radius;
                float d2 = Vec2.SqrDistance(towerPosition, e.Position);
                if (d2 > reach * reach) continue;
                float score;
                switch (priority)
                {
                    case TargetPriority.First: score = e.Distance; break;
                    case TargetPriority.Last: score = -e.Distance; break;
                    case TargetPriority.Strongest: score = e.Health + e.Distance * 1e-4f; break;
                    case TargetPriority.Weakest: score = -e.Health + e.Distance * 1e-4f; break;
                    default: score = -d2; break;
                }
                if (best == null || score > bestScore)
                {
                    best = e;
                    bestScore = score;
                }
            }
            return best;
        }

        public static bool InRange(Vec2 towerPosition, float range, Enemy e)
        {
            float reach = range + e.Radius;
            return Vec2.SqrDistance(towerPosition, e.Position) <= reach * reach;
        }
    }
}
