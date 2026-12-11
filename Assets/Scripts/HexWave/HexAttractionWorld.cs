using System;
using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    /// <summary>Funnel offsets never enter oscillator energy, damage, velocity or navigation blocking.</summary>
    public sealed class HexAttractionWorld
    {
        public sealed class Field
        {
            public int Id { get; internal set; }
            public HexCoordinate Center { get; internal set; }
            public HexTurretProperty Data { get; internal set; }
            public double Start { get; internal set; }
            public double End { get; internal set; }
            public readonly Dictionary<HexCoordinate, int> Routes = new Dictionary<HexCoordinate, int>();
            internal int wallVersion = -1;
        }
        private readonly HexWaveWorld world;
        private readonly List<Field> fields = new List<Field>();
        private readonly Dictionary<HexCoordinate, float> offsets = new Dictionary<HexCoordinate, float>();
        private int nextId;
        public IReadOnlyList<Field> Fields => fields;
        public bool HasOffsets => fields.Count > 0;
        internal HexAttractionWorld(HexWaveWorld world) { this.world = world; }

        /// <summary>Multi-source BFS to walkable cells surrounding the blocked tower. Never crosses a wall.</summary>
        public static Dictionary<HexCoordinate, int> ResolveRegion(HexWaveWorld world, HexCoordinate center, int radius)
        {
            var routes = new Dictionary<HexCoordinate, int>();
            var queue = new Queue<HexCoordinate>();
            for (int i = 0; i < 6; i++)
            {
                var cell = center.GetNeighbor(i);
                if (world.IsBlocked(cell)) continue;
                routes[cell] = 0; queue.Enqueue(cell);
            }
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                for (int i = 0; i < 6; i++)
                {
                    var next = cell.GetNeighbor(i);
                    if (next == center || next.DistanceTo(center) > radius || routes.ContainsKey(next) || world.IsBlocked(next)) continue;
                    routes[next] = routes[cell] + 1; queue.Enqueue(next);
                }
            }
            return routes;
        }
        internal bool Activate(HexTurretState source)
        {
            var region = ResolveRegion(world, source.Cell, source.Data.attractionRadius);
            if (region.Count == 0 || IsActiveAt(source.Cell)) return false;
            var field = new Field { Id = ++nextId, Center = source.Cell, Data = source.Data,
                Start = world.Time, End = world.Time + source.Data.attractionSeconds, wallVersion = world.WallVersion };
            foreach (var item in region) field.Routes.Add(item.Key, item.Value);
            fields.Add(field);
            return true;
        }
        public bool IsActiveAt(HexCoordinate cell)
        { foreach (var field in fields) if (field.Center == cell && world.Time < field.End) return true; return false; }
        public Field Select(HexCoordinate cell, int previousId)
        {
            Field nearest = null; int distance = int.MaxValue;
            foreach (var field in fields)
            {
                if (world.Time >= field.End || !field.Routes.ContainsKey(cell)) continue;
                if (field.Id == previousId) return field;
                int d = cell.DistanceTo(field.Center);
                if (d < distance) { distance = d; nearest = field; }
            }
            return nearest;
        }
        public float Height(HexCoordinate cell) => offsets.TryGetValue(cell, out var value) ? value : 0;
        internal void Stop(HexCoordinate center)
        { foreach (var field in fields) if (field.Center == center) field.End = Math.Min(field.End, world.Time); }
        internal void Step()
        {
            offsets.Clear();
            for (int i = fields.Count - 1; i >= 0; i--)
            {
                var field = fields[i];
                if (world.Time >= field.End + field.Data.sinkTransitionSeconds) { fields.RemoveAt(i); continue; }
                if (field.wallVersion != world.WallVersion)
                {
                    field.Routes.Clear();
                    foreach (var item in ResolveRegion(world, field.Center, field.Data.attractionRadius)) field.Routes.Add(item.Key, item.Value);
                    field.wallVersion = world.WallVersion;
                }
                float t = field.Data.sinkTransitionSeconds;
                float blend = Mathf.SmoothStep(0, 1, (float)((world.Time - field.Start) / t)) *
                    Mathf.SmoothStep(1, 0, (float)((world.Time - field.End) / t));
                foreach (var cell in field.Routes.Keys)
                {
                    float depth = -field.Data.sinkDepth * (1 - (float)cell.DistanceTo(field.Center) / (field.Data.attractionRadius + 1)) * blend;
                    if (!offsets.TryGetValue(cell, out float prior) || depth < prior) offsets[cell] = depth;
                }
            }
        }
        internal void Reset() { fields.Clear(); offsets.Clear(); }
    }
}
