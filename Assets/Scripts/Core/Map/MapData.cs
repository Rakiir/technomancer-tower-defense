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
        /// <summary>World-space corners of the road, including its two off-screen or core end points.</summary>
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
        /// <summary>
        /// Degrees by which every corner of this map turns the road, to the left or right. 0 for the hand-designed
        /// shapes, which mix angles.
        /// </summary>
        public int TurnAngle { get; internal set; }
        public bool IsShape => TurnAngle == 0;
        public int TurnCount { get; internal set; }
        /// <summary>
        /// Distances along the road where it passes under a later section of itself, one per crossing.
        /// Enemies follow the road by distance, so they always go straight on at a crossing.
        /// </summary>
        public IReadOnlyList<float> Underpasses { get; internal set; }
        public int CrossingCount => Underpasses.Count;
        public float BuildableFraction { get; internal set; }
        public int UsefulBuildSpots { get; internal set; }
        /// <summary>The most road, in world units, that a single tower spot has within MapSettings.bestSpotRange.</summary>
        public float BestSpotCoverage { get; internal set; }
        public bool UsedFallback { get; internal set; }
    }
}
