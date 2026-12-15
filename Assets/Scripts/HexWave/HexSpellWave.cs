using System;
using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    [Serializable]
    public struct HexWaveSettings
    {
        public float mass, kOrigin, cOrigin, kNeighbor, cNeighbor;
        public float sleepHeight, sleepVelocity;
        public int sleepSteps, minimumSubsteps;
    }
    public enum HexMotionControl { Free = 0, Holding = 1, Charging = 2, Recovering = 3 }
    public enum HexCastPhase { Charging, Ready, Released, Cancelled, Finished }

    /// <summary>Immutable cast data and isolated contributions. Shared walls/boosts are coordinated by HexWaveWorld.</summary>
    public sealed class HexSpellWave
    {
        private sealed class Scheduled
        {
            public int index;
            public float delay, value;
            public HexSpellEventMode mode;
            public bool done;
        }
        private sealed class Recovery
        {
            public int index;
            public float height, velocity;
            public double start;
        }
        private sealed class Field
        {
            public int remainingRelayHops = 6;
            public HashSet<(int Cell, int Direction)> relayContacts;
            public float[] height, velocity, nextHeight, nextVelocity;
            public int quiet;
            public Field(int n) { height = new float[n]; velocity = new float[n]; nextHeight = new float[n]; nextVelocity = new float[n]; }
        }
        internal struct WallDefinition { public HexCoordinate cell; public HexBoundarySettings settings; public HexAmplifySettings amplification; }
        private readonly HexWaveWorld world;
        private readonly List<HexCoordinate> cells = new List<HexCoordinate>();
        private readonly Dictionary<HexCoordinate, int> indices = new Dictionary<HexCoordinate, int>();
        private readonly List<Scheduled> events = new List<Scheduled>();
        private readonly List<Field> fields = new List<Field>();
        private readonly List<Recovery> recoveries = new List<Recovery>();
        private readonly List<WallDefinition> walls = new List<WallDefinition>();
        private readonly HexBoundarySource defaultBoundary;
        private readonly bool singlePath;
        private readonly HexCoordinate pathAxis;
        private static readonly HexBoundarySource UnconnectedSide=new HexBoundarySource(
            new HexBoundarySettings{mode=HexSpellEdgeMode.Free,absorptionWidth=1},false);
        private readonly HexWaveSettings settings;
        private readonly int[,] neighbors;
        private readonly HexBoundarySource[,] boundaries;
        private readonly bool[] blocked;
        private readonly float[] damping;
        private int wallVersion = -1;
        private float chargeElapsed;
        private double releasedAt;
        private HexTurretWaveProperty turretShape;
        private int barrelLength;
        private double barrelEnergy;
        private float barrelSign;

        // Only exact, stationary matches are reusable. A scheduled burst must
        // finish before its event slots can be rearmed. Physical motion persists.
        internal bool Reignite(HexTurretWaveProperty shape, HexCoordinate cell, int rotation,
            double energy, float sign, int length)
        {
            if(Origin!=cell || Direction!=rotation || !ReferenceEquals(shape,turretShape) ||
                wallVersion!=world.WallVersion || barrelEnergy!=energy || barrelSign!=sign ||
                barrelLength!=length || Phase!=HexCastPhase.Released || PendingEventCount!=0)return false;
            releasedAt=world.Time;
            foreach(var seed in events)seed.done=false;
            ProcessEvents();
            return true;
        }

        private const float RecoveryDuration = 0.16f;
        internal bool AutoRelease { get; }
        internal float WallDuration { get; }
        internal HexTerrainRaiseSettings TerrainRaise { get; }
        public HexCastPhase Phase { get; private set; } = HexCastPhase.Charging;
        public float ChargeDuration { get; }
        public float ChargeProgress => Mathf.Clamp01(chargeElapsed / ChargeDuration);
        public float ChargeElapsed => chargeElapsed;
        public HexCoordinate Origin { get; }
        public int Direction { get; }
        public int CellCount => cells.Count;
        public bool IsFinished => Phase == HexCastPhase.Finished;
        public int PendingEventCount { get { int count = 0; foreach (var e in events) if (!e.done) count++; return count; } }
        internal HexWaveSettings Settings => settings;
        internal IReadOnlyList<WallDefinition> Walls => walls;

        internal HexSpellWave(HexWaveWorld world, HexSpellProperty spell, HexCoordinate origin, int direction,
            float multiplier, HexWaveSettings settings, bool autoRelease)
        {
            this.world = world; this.settings = settings; Origin = origin; Direction = (direction % 6 + 6) % 6;
            TerrainRaise = spell.terrainRaise;
            ChargeDuration = spell.chargeDuration; WallDuration = spell.wallDuration; AutoRelease = autoRelease;
            defaultBoundary = new HexBoundarySource(spell.Boundary, false);
            foreach (var offset in spell.region)
            {
                var c = origin + offset.Rotate(Direction);
                if (world.BaseMovable(c)) cells.Add(c);
            }
            cells.Sort();
            for (int i = 0; i < cells.Count; i++) indices.Add(cells[i], i);
            neighbors = new int[cells.Count, 6]; boundaries = new HexBoundarySource[cells.Count, 6];
            blocked = new bool[cells.Count]; damping = new float[cells.Count];
            foreach (var hit in spell.impulses)
                if (indices.TryGetValue(origin + hit.offset.Rotate(Direction), out int i))
                    events.Add(new Scheduled { index = i, delay = hit.releaseDelay, mode = hit.mode,
                        value = hit.mode == HexSpellEventMode.Impulse ? hit.impulse * spell.strength * multiplier : spell.LiftHeight(hit, multiplier) });
            events.Sort((a, b) => a.delay.CompareTo(b.delay));
            if (spell.walls != null) foreach (var wall in spell.walls)
            {
                var profile = world.ResolveProfile(wall.response);
                walls.Add(new WallDefinition { cell = origin + wall.offset.Rotate(Direction),
                    settings = profile.Settings, amplification = profile.amplification });
            }
            RefreshTopology();
        }

        internal HexSpellWave(HexWaveWorld world, HexTurretWaveProperty shape, HexCoordinate origin, int direction,
            double energy, float sign, HexWaveSettings settings, int propagationLength=6)
        {
            this.world = world;
            this.settings = settings;
            Origin = origin;
            Direction = (direction % 6 + 6) % 6;
            turretShape=shape; barrelLength=propagationLength; barrelEnergy=energy; barrelSign=sign;
            singlePath=shape.shape==HexTurretWaveShape.SinglePath;
            pathAxis=HexCoordinate.GetNeighborDirection(1).Rotate(Direction);
            ChargeDuration = HexSpellProperty.MinimumChargeDuration;
            chargeElapsed = ChargeDuration;
            releasedAt = world.Time;
            Phase = HexCastPhase.Released;
            defaultBoundary = new HexBoundarySource(new HexBoundarySettings
                { mode = singlePath?shape.pathEndMode:HexSpellEdgeMode.Absorb,
                    damping = shape.edgeDamping, absorptionWidth = shape.absorptionWidth }, false);
            cells.AddRange(shape.ResolveCells(world,origin,Direction,propagationLength));
            cells.Sort();
            for (int i = 0; i < cells.Count; i++) indices.Add(cells[i], i);
            neighbors = new int[cells.Count, 6];
            boundaries = new HexBoundarySource[cells.Count, 6];
            blocked = new bool[cells.Count];
            damping = new float[cells.Count];
            double total = 0;
            foreach (var seed in shape.seeds) total += seed.energyWeight;
            foreach (var seed in shape.seeds)
            {
                if (!indices.TryGetValue(origin + seed.offset.Rotate(Direction), out int index)) continue;
                double impulse = Math.Sqrt(2 * settings.mass * energy * seed.energyWeight / total) * sign;
                if (double.IsInfinity(impulse) || double.IsNaN(impulse) || Math.Abs(impulse) > float.MaxValue)
                { world.FailSimulation("Turret output exceeds the numeric range."); continue; }
                events.Add(new Scheduled { index = index, delay = seed.delay, value = (float)impulse, mode = HexSpellEventMode.Impulse });
            }
            events.Sort((a, b) => a.delay.CompareTo(b.delay));
            RefreshTopology();
            ProcessEvents();
        }


        internal static HexSpellWave FromRelay(HexWaveWorld world, HexWaveWorld.RelayPulse pulse) => new HexSpellWave(world, pulse);

        private HexSpellWave(HexWaveWorld world, HexWaveWorld.RelayPulse pulse)
        {
            this.world = world;
            settings = pulse.settings;
            Origin = pulse.exit;
            ChargeDuration = HexSpellProperty.MinimumChargeDuration;
            Phase = HexCastPhase.Released;
            chargeElapsed = ChargeDuration;
            releasedAt = world.Time;
            defaultBoundary = new HexBoundarySource(new HexBoundarySettings
                { mode = HexSpellEdgeMode.Absorb, damping = 5, absorptionWidth = 1 }, false);
            var queue = new Queue<HexCoordinate>();
            indices.Add(Origin, 0);
            cells.Add(Origin);
            queue.Enqueue(Origin);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                for (int d = 0; d < 6; d++)
                {
                    var next = cell.GetNeighbor(d);
                    if (next.DistanceTo(Origin) > 3 || world.IsBlocked(next) || indices.ContainsKey(next)) continue;
                    indices.Add(next, cells.Count);
                    cells.Add(next);
                    queue.Enqueue(next);
                }
            }
            neighbors = new int[cells.Count, 6];
            boundaries = new HexBoundarySource[cells.Count, 6];
            blocked = new bool[cells.Count];
            damping = new float[cells.Count];
            var field = new Field(cells.Count) { remainingRelayHops = pulse.hops };
            field.velocity[0] = pulse.impulse / settings.mass;
            fields.Add(field);
            RefreshTopology();
        }

        internal void InterceptRelays()
        {
            foreach (var field in fields)
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    if (blocked[i]) continue;
                    float height = field.height[i];
                    float velocity = field.velocity[i];
                    if (Mathf.Abs(height) < 0.025f || height * velocity <= 0) continue;

                    bool absorbed = false;
                    for (int d = 0; d < 6; d++)
                    {
                        var wall = cells[i].GetNeighbor(d);
                        if (!world.IsRelayWall(wall) || field.relayContacts != null && field.relayContacts.Contains((i, d))) continue;
                        if (!world.TryRelay(wall, cells[i], height, velocity, field.remainingRelayHops, settings)) continue;
                        if (field.relayContacts == null) field.relayContacts = new HashSet<(int, int)>();
                        field.relayContacts.Add((i, d));
                        absorbed = true;
                    }
                    if (absorbed) field.height[i] = field.velocity[i] = 0;
                }
            }
        }

        internal event Action<HexCoordinate, float> LiftReleased;

        public HexCoordinate GetCoordinate(int i) => cells[i];
        internal void CollectImpactCells(HashSet<HexCoordinate> result)
        {
            if (TerrainRaise.enabled) result.Add(Origin);
            foreach (var hit in events)
                result.Add(cells[hit.index]);
        }

        public float GetHeight(int i)
        {
            float h = 0; foreach (var f in fields) h += f.height[i];
            foreach (var e in events) if (e.index == i && !e.done && e.mode == HexSpellEventMode.LiftAndRelease) h += LiftValue(e, false);
            foreach (var r in recoveries) if (r.index == i) h += RecoveryValue(r, false);
            return h;
        }
        internal float DamageScale {get;set;} = 1f;
        public float GetDamageHeight(HexCoordinate cell)
        {
            if (!indices.TryGetValue(cell, out int index) || blocked[index]) return 0;
            float height = 0;
            foreach (var field in fields) height += field.height[index];
            return height * DamageScale;
        }

        public float GetVelocity(int i)
        {
            float v = 0; foreach (var f in fields) v += f.velocity[i];
            foreach (var e in events) if (e.index == i && !e.done && e.mode == HexSpellEventMode.LiftAndRelease) v += LiftValue(e, true);
            foreach (var r in recoveries) if (r.index == i) v += RecoveryValue(r, true);
            return v;
        }
        public float GetHeight(HexCoordinate cell) => indices.TryGetValue(cell, out int i) ? GetHeight(i) : 0;
        public float GetVelocity(HexCoordinate cell) => indices.TryGetValue(cell, out int i) ? GetVelocity(i) : 0;
        public HexMotionControl GetControl(HexCoordinate cell)
        {
            if (!indices.TryGetValue(cell, out int i)) return HexMotionControl.Free;
            foreach (var r in recoveries) if (r.index == i) return HexMotionControl.Recovering;
            foreach (var e in events) if (e.index == i && !e.done && e.mode == HexSpellEventMode.LiftAndRelease)
                return Phase == HexCastPhase.Charging ? HexMotionControl.Charging : HexMotionControl.Holding;
            return HexMotionControl.Free;
        }
        private float LiftValue(Scheduled e, bool velocity)
        {
            float u = ChargeProgress;
            if (velocity) return Phase == HexCastPhase.Charging ? e.value * 30 * u * u * (1 - u) * (1 - u) / ChargeDuration : 0;
            return e.value * u * u * u * (10 + u * (-15 + 6 * u));
        }
        private float RecoveryValue(Recovery r, bool velocity)
        {
            float u = Mathf.Clamp01((float)(world.Time - r.start) / RecoveryDuration);
            if (velocity) return r.height * (6 * u * u - 6 * u) / RecoveryDuration + r.velocity * (3 * u * u - 4 * u + 1);
            return r.height * (2 * u * u * u - 3 * u * u + 1) + r.velocity * RecoveryDuration * (u * u * u - 2 * u * u + u);
        }
        private void Recover(int i, float h, float v)
        {
            if (h != 0 || v != 0) recoveries.Add(new Recovery { index = i, height = h, velocity = v, start = world.Time });
        }
        public bool Cancel()
        {
            if (Phase != HexCastPhase.Charging && Phase != HexCastPhase.Ready) return false;
            foreach (var e in events)
            {
                if (!e.done && e.mode == HexSpellEventMode.LiftAndRelease) Recover(e.index, LiftValue(e, false), LiftValue(e, true));
                e.done = true;
            }
            Phase = HexCastPhase.Cancelled; return true;
        }
        internal bool CanCommit()
        {
            if (Phase != HexCastPhase.Ready) return false;
            if (world.IsBlocked(Origin)) return false;
            foreach (var e in events) if (world.IsBlocked(cells[e.index])) return false;
            return true;
        }
        internal void Commit()
        {
            Phase = HexCastPhase.Released; releasedAt = world.Time;
        }
        internal double NextBoundary()
        {
            double next = double.PositiveInfinity;
            if (Phase == HexCastPhase.Charging) next = world.Time + Math.Max(0, ChargeDuration - chargeElapsed);
            if (Phase == HexCastPhase.Released) foreach (var e in events) if (!e.done) next = Math.Min(next, releasedAt + e.delay);
            foreach (var r in recoveries) next = Math.Min(next, r.start + RecoveryDuration);
            return next;
        }
        internal void AdvanceControl(float dt)
        {
            if (Phase == HexCastPhase.Charging)
            {
                chargeElapsed = Mathf.Min(ChargeDuration, chargeElapsed + dt);
                if (chargeElapsed >= ChargeDuration - 1e-6f) { chargeElapsed = ChargeDuration; Phase = HexCastPhase.Ready; }
            }
            recoveries.RemoveAll(r => world.Time >= r.start + RecoveryDuration - 1e-8);
        }
        internal void ProcessEvents()
        {
            if (Phase != HexCastPhase.Released) return;
            foreach (var e in events)
            {
                if (e.done || world.Time + 1e-8 < releasedAt + e.delay) continue;
                e.done = true;
                if (blocked[e.index]) continue;
                if (e.mode == HexSpellEventMode.Impulse)
                {
                    if(world.CombineTurretFields && turretShape!=null && fields.Count>0)
                    {
                        // With fixed boundaries the spring system is linear.
                        // Add momentum at the firing time, leaving displacement intact.
                        fields[0].velocity[e.index]+=e.value/settings.mass;
                        fields[0].quiet=0;
                    }
                    else
                    {
                        var field = new Field(cells.Count);
                        field.velocity[e.index] = e.value / settings.mass;
                        fields.Add(field);
                    }
                }
                else
                {
                    var f = new Field(cells.Count); f.height[e.index] = e.value;
                    fields.Add(f); // Preserve target height and zero endpoint velocity; no additional impulse.
                    LiftReleased?.Invoke(cells[e.index], e.value);
                }
            }
        }
        internal void RefreshTopology()
        {
            if (wallVersion == world.WallVersion) return;
            wallVersion = world.WallVersion;
            for (int i = 0; i < cells.Count; i++)
            {
                bool nowBlocked = world.IsBlocked(cells[i]);
                if (nowBlocked && !blocked[i])
                {
                    foreach (var f in fields) { Recover(i, f.height[i], f.velocity[i]); f.height[i] = f.velocity[i] = 0; }
                    foreach (var e in events) if (e.index == i && !e.done && e.mode == HexSpellEventMode.LiftAndRelease)
                    { Recover(i, LiftValue(e, false), LiftValue(e, true)); e.done = true; }
                }
                blocked[i] = nowBlocked; damping[i] = 0;
            }
            var seeds = new Dictionary<HexBoundarySource, HashSet<int>>();
            for (int i = 0; i < cells.Count; i++) for (int d = 0; d < 6; d++)
            {
                var offset=HexCoordinate.GetNeighborDirection(d);
                if(singlePath&&offset!=pathAxis&&offset!=pathAxis.Rotate(3))
                {neighbors[i,d]=-1;boundaries[i,d]=UnconnectedSide;continue;}
                var next = cells[i]+offset;
                if (!blocked[i] && indices.TryGetValue(next, out int j) && !blocked[j])
                { neighbors[i, d] = j; boundaries[i, d] = null; continue; }
                neighbors[i, d] = -1;
                var source = world.IsBlocked(next) ? world.GetWallSource(next) : defaultBoundary;
                boundaries[i, d] = source;
                if (!blocked[i] && source.Settings.mode == HexSpellEdgeMode.Absorb)
                {
                    if (!seeds.TryGetValue(source, out var set)) { set = new HashSet<int>(); seeds.Add(source, set); }
                    set.Add(i);
                }
            }
            foreach (var pair in seeds)
            {
                int width = pair.Key.Settings.absorptionWidth;
                var distances = new int[cells.Count]; for (int i = 0; i < distances.Length; i++) distances[i] = -1;
                var queue = new Queue<int>();
                foreach (int i in pair.Value) { distances[i] = 0; queue.Enqueue(i); }
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    damping[i] = Mathf.Max(damping[i], pair.Key.Settings.damping * (1f - (float)distances[i] / width));
                    if (distances[i] + 1 >= width) continue;
                    for (int d = 0; d < 6; d++)
                    {
                        int j = neighbors[i, d]; if (j >= 0 && distances[j] < 0) { distances[j] = distances[i] + 1; queue.Enqueue(j); }
                    }
                }
            }
        }
        private bool FixedSupport(HexBoundarySource source) => source.IsSceneWall ||
            source.Settings.mode == HexSpellEdgeMode.Fixed || source.Settings.mode == HexSpellEdgeMode.Amplify;
        internal float MaximumDamping
        { get { float max = 0; foreach (float c in damping) max = Mathf.Max(max, c); return settings.cOrigin + max; } }
        internal void Integrate(float dt)
        {
            foreach (var f in fields)
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    if (blocked[i]) { f.nextHeight[i] = f.nextVelocity[i] = 0; continue; }
                    float force = -settings.kOrigin * f.height[i] - (settings.cOrigin + damping[i]) * f.velocity[i];
                    for (int d = 0; d < 6; d++)
                    {
                        int j = neighbors[i, d];
                        if (j < 0 && !FixedSupport(boundaries[i, d])) continue;
                        force += settings.kNeighbor * ((j >= 0 ? f.height[j] : 0) - f.height[i]) +
                            settings.cNeighbor * ((j >= 0 ? f.velocity[j] : 0) - f.velocity[i]);
                    }
                    f.nextVelocity[i] = f.velocity[i] + force / settings.mass * dt;
                    f.nextHeight[i] = f.height[i] + f.nextVelocity[i] * dt;
                    if (!HexSpellProperty.Finite(f.nextHeight[i]) || !HexSpellProperty.Finite(f.nextVelocity[i]))
                    { world.FailSimulation("Non-finite wave state at " + cells[i]); return; }
                }
                (f.height, f.nextHeight) = (f.nextHeight, f.height);
                (f.velocity, f.nextVelocity) = (f.nextVelocity, f.velocity);
            }
        }
        internal bool HasPhysicalFields => fields.Count > 0;

        internal bool SamplePhysical(HexCoordinate cell, out float height, out float velocity)
        {
            height = velocity = 0;
            if (!indices.TryGetValue(cell, out int i) || blocked[i]) return false;
            foreach (var field in fields) { height += field.height[i]; velocity += field.velocity[i]; }
            return true;
        }

        internal void ConsumePhysical(HexCoordinate cell)
        {
            if (!indices.TryGetValue(cell, out int i)) return;
            foreach (var field in fields) field.height[i] = field.velocity[i] = 0;
        }

        internal void CollectFree(Dictionary<HexCoordinate, Vector2> snapshot)
        {
            for (int i = 0; i < cells.Count; i++) if (!blocked[i])
            {
                Vector2 value = Vector2.zero;
                foreach (var f in fields) value += new Vector2(f.height[i], f.velocity[i]);
                if (value == Vector2.zero) continue;
                snapshot.TryGetValue(cells[i], out var previous); snapshot[cells[i]] = previous + value;
            }
        }
        internal void Boost(HexCoordinate cell, float factor)
        {
            if (indices.TryGetValue(cell, out int i) && !blocked[i]) foreach (var f in fields) f.velocity[i] *= factor;
        }
        internal void CheckSleep()
        {
            for (int fIndex = fields.Count - 1; fIndex >= 0; fIndex--)
            {
                var f = fields[fIndex]; bool quiet = true;
                for (int i = 0; quiet && i < cells.Count; i++)
                    quiet = Mathf.Abs(f.height[i]) <= settings.sleepHeight && Mathf.Abs(f.velocity[i]) <= settings.sleepVelocity;
                f.quiet = quiet ? f.quiet + 1 : 0;
                if (f.quiet < settings.sleepSteps) continue;
                fields.RemoveAt(fIndex);
            }
            if ((Phase == HexCastPhase.Released || Phase == HexCastPhase.Cancelled) &&
                PendingEventCount == 0 && fields.Count == 0 && recoveries.Count == 0) Phase = HexCastPhase.Finished;
        }
        public float MechanicalEnergy
        {
            get
            {
                float energy = 0;
                foreach (var f in fields) for (int i = 0; i < cells.Count; i++)
                {
                    energy += 0.5f * settings.mass * f.velocity[i] * f.velocity[i] + 0.5f * settings.kOrigin * f.height[i] * f.height[i];
                    for (int d = 0; d < 6; d++)
                    {
                        int j = neighbors[i, d]; if (j >= 0 && j <= i || j < 0 && !FixedSupport(boundaries[i, d])) continue;
                        float delta = f.height[i] - (j >= 0 ? f.height[j] : 0); energy += 0.5f * settings.kNeighbor * delta * delta;
                    }
                }
                foreach (var e in events) if (!e.done && e.mode == HexSpellEventMode.LiftAndRelease)
                {
                    float h = LiftValue(e, false), v = LiftValue(e, true);
                    energy += 0.5f * settings.mass * v * v + 0.5f * (settings.kOrigin + 6 * settings.kNeighbor) * h * h;
                }
                return energy;
            }
        }
    }
}