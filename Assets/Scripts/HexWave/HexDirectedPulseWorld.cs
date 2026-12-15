using System;
using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    /// <summary>Finite one-way motion contributions. Energy is delivered as an event, never inferred from this curve's velocity.</summary>
    public sealed class HexDirectedPulseWorld
    {
        public sealed class Pulse
        {
            public long Id { get; internal set; }
            public double Energy { get; internal set; }
            public double StartedAt { get; internal set; }
            public float PeakHeight { get; internal set; }
            public IReadOnlyList<HexCoordinate> Path => path;
            internal readonly List<HexCoordinate> path = new List<HexCoordinate>();
            internal HexCoordinate origin, axis;
            internal int length, next, entered, hops;
            internal bool stopped;
            internal float interval, duration;
            internal AnimationCurve curve;
            internal readonly Dictionary<HexCoordinate,int> indices = new Dictionary<HexCoordinate,int>();
            internal HexWaveSettings settings;
            internal Action completed;
        }
        private readonly HexWaveWorld world;
        private readonly List<Pulse> pulses = new List<Pulse>();
        private long nextId;
        public IReadOnlyList<Pulse> Pulses => pulses;
        public int ActiveCount => pulses.Count;
        internal HexDirectedPulseWorld(HexWaveWorld world) { this.world = world; }

        internal bool Emit(HexCoordinate origin, int direction, int length, double energy, HexTurretWaveProperty shape, HexWaveSettings settings, Action completed = null, int hops = 0)
        {
            if (world.IsBlocked(origin) || length < 1 || energy <= 0 || double.IsNaN(energy) || double.IsInfinity(energy) || !shape.Validate()) return false;
            energy = Math.Min(energy, shape.maxOutputEnergy);
            var pulse = new Pulse { Id = ++nextId, Energy = energy, StartedAt = world.Time, origin = origin,
                axis = HexCoordinate.GetNeighborDirection(1).Rotate(direction), length = length, hops = hops,
                interval = shape.secondsPerCell, duration = shape.pulseDuration,
                curve = new AnimationCurve(shape.heightCurve.keys), settings = settings, completed = completed,
                PeakHeight = shape.maxPulseHeight * (float)Math.Sqrt(energy / shape.maxOutputEnergy) };
            // Snapshot geometry matches the range renderer. Later obstacles can only truncate this shot.
            pulse.path.AddRange(shape.ResolveCells(world, origin, direction, length));
            if (pulse.path.Count == 0) return false;
            for(int i=0;i<pulse.path.Count;i++)pulse.indices.Add(pulse.path[i],i);
            pulses.Add(pulse);
            return true;
        }
        internal double NextBoundary()
        {
            double next = double.PositiveInfinity;
            foreach (var pulse in pulses)
            {
                if (!pulse.stopped) next = Math.Min(next, pulse.StartedAt + pulse.next * pulse.interval);
                double end = pulse.StartedAt + Math.Max(0,pulse.entered - 1) * pulse.interval + pulse.duration;
                if (pulse.entered > 0 && end > world.Time + 1e-8) next = Math.Min(next, end);
            }
            return next;
        }
        internal void Step()
        {
            // Receivers enqueue outputs. They cannot recursively create and traverse a second pulse in this loop.
            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                var pulse = pulses[i];
                if (!pulse.stopped && world.Time + 1e-8 >= pulse.StartedAt + pulse.next * pulse.interval)
                {
                    HexCoordinate cell = pulse.next < pulse.path.Count ? pulse.path[pulse.next] : pulse.path[pulse.path.Count - 1] + pulse.axis;
                    if (world.IsBlocked(cell))
                    {
                        world.Turrets.ReceiveDirected(cell, cell + pulse.axis.Rotate(3), pulse.Energy, pulse.settings, pulse.hops);
                        pulse.stopped = true;
                    }
                    else if (pulse.next >= pulse.path.Count)
                        pulse.stopped = true;
                    else
                    { pulse.entered++; pulse.next++; }
                }
                double finishedAt = pulse.StartedAt + Math.Max(0, pulse.entered - 1) * pulse.interval + pulse.duration;
                if (pulse.stopped && world.Time + 1e-8 >= finishedAt) { pulses.RemoveAt(i); pulse.completed?.Invoke(); }
            }
        }
        public float Height(HexCoordinate cell)
        {
            if (world.IsBlocked(cell)) return 0;
            float total = 0;
            foreach (var pulse in pulses)
                if (pulse.indices.TryGetValue(cell,out int i) && i < pulse.entered)
                {
                    float t = (float)((world.Time - pulse.StartedAt - i * pulse.interval) / pulse.duration);
                    if (t > 0 && t < 1) total += pulse.PeakHeight * Mathf.Clamp01(pulse.curve.Evaluate(t));
                }
            return total;
        }
        public float Velocity(HexCoordinate cell)
        {
            if (world.IsBlocked(cell)) return 0;
            float total = 0;
            foreach (var pulse in pulses)
                if (pulse.indices.TryGetValue(cell,out int i) && i < pulse.entered)
                {
                    float t = (float)((world.Time - pulse.StartedAt - i * pulse.interval) / pulse.duration);
                    if (t > 0 && t < 1)
                    {
                        float a = Mathf.Max(0, t - 0.001f), b = Mathf.Min(1, t + 0.001f);
                        total += pulse.PeakHeight * (Mathf.Clamp01(pulse.curve.Evaluate(b)) - Mathf.Clamp01(pulse.curve.Evaluate(a))) / ((b - a) * pulse.duration);
                    }
                }
            return total;
        }
        internal void Clear() { var old=pulses.ToArray(); pulses.Clear(); foreach(var pulse in old)pulse.completed?.Invoke(); }
    }
}