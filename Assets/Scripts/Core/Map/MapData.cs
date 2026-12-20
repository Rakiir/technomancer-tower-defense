using System.Collections.Generic;

namespace Technomancer.Core
{
    /// <summary>A finalised, validated battlefield. Immutable for the duration of a run.</summary>
    public sealed class MapData
    {
        public int Seed { get; internal set; }
        public string PatternName { get; internal set; }
        public int Attempt { get; internal set; }
        public Rect2 Field { get; internal set; }
        public RoadPath Road { get; internal set; }
        public RoadSpatialIndex RoadIndex { get; internal set; }
        public float RoadWidth { get; internal set; }
        /// <summary>World-space waypoints before smoothing (useful for debugging and rendering accents).</summary>
        public List<Vec2> Waypoints { get; internal set; }
        /// <summary>Where the road crosses into the visible field.</summary>
        public Vec2 Entrance { get; internal set; }
        /// <summary>Where enemies leave the field (edge crossing or interior core).</summary>
        public Vec2 Exit { get; internal set; }
        public bool ExitIsInterior { get; internal set; }
        /// <summary>Distance along the road at which enemies become visible.</summary>
        public float EntranceDistance { get; internal set; }
        public float ExitDistance { get; internal set; }
        public float OnFieldLength => ExitDistance - EntranceDistance;
        public int TurnCount { get; internal set; }
        public float BuildableFraction { get; internal set; }
        public int UsefulBuildSpots { get; internal set; }
        public bool UsedFallback { get; internal set; }
    }
}
