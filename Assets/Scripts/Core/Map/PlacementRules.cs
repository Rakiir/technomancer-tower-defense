using System.Collections.Generic;

namespace Technomancer.Core
{
    public enum PlacementResult
    {
        Valid = 0,
        OutOfBounds = 1,
        OnRoad = 2,
        TooCloseToRoad = 3,
        OverlapsTower = 4,
        BlockedByPortal = 5,
    }

    /// <summary>Tower placement restrictions for a map.</summary>
    public sealed class PlacementRules
    {
        private readonly MapData _map;
        private readonly MapSettings _s;

        /// <summary>Minimum distance between a tower centre and the road centre line.</summary>
        public float MinRoadDistance { get; }
        public float TowerRadius => _s.towerRadius;

        public PlacementRules(MapData map, MapSettings settings)
        {
            _map = map;
            _s = settings;
            MinRoadDistance = settings.roadWidth * 0.5f + settings.placementMargin + settings.towerRadius;
        }

        public bool IsTerrainBuildable(Vec2 p) => CheckTerrain(p) == PlacementResult.Valid;

        public PlacementResult CheckTerrain(Vec2 p)
        {
            if (!_map.Field.Inset(_s.towerRadius).Contains(p)) return PlacementResult.OutOfBounds;
            float limit = _s.portalRadius + _s.towerRadius;
            if (Vec2.SqrDistance(p, _map.Entrance) < limit * limit) return PlacementResult.BlockedByPortal;
            if (Vec2.SqrDistance(p, _map.Exit) < limit * limit) return PlacementResult.BlockedByPortal;
            float d = _map.RoadIndex.DistanceToRoad(p, MinRoadDistance + 0.01f);
            if (d < _s.roadWidth * 0.5f + _s.towerRadius * 0.25f) return PlacementResult.OnRoad;
            if (d < MinRoadDistance) return PlacementResult.TooCloseToRoad;
            return PlacementResult.Valid;
        }

        public PlacementResult Check(Vec2 p, IReadOnlyList<Tower> towers)
        {
            var terrain = CheckTerrain(p);
            if (terrain != PlacementResult.Valid) return terrain;
            float min = 2f * _s.towerRadius - 0.001f;
            float min2 = min * min;
            for (int i = 0; i < towers.Count; i++)
                if (Vec2.SqrDistance(p, towers[i].Position) < min2) return PlacementResult.OverlapsTower;
            return PlacementResult.Valid;
        }
    }
}
