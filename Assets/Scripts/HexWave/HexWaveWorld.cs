using System;
using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    /// <summary>Shared deterministic coordinator used by the game and editor. Wall contacts are evaluated
    /// once from the combined free-wave snapshot, then the same additive multiplier is applied to all contributions.</summary>
    public sealed class HexWaveWorld
    {
        private sealed class Lease
        {
            public HexBoundarySource source;
            public double start, end;
            public long order;
        }
        private sealed class RaisedTerrain
        {
            public HexBoundarySource source;
            public float height;
            public double start, fallStart;
            public HexBuildableKind kind;
            public readonly Dictionary<HexCoordinate, HexCoordinate> exits = new Dictionary<HexCoordinate, HexCoordinate>();
            public readonly Dictionary<HexCoordinate, double> flashes = new Dictionary<HexCoordinate, double>();
            public float relayGain;
            public int relayHops;
        }

        private const double TerrainBlendSeconds = 0.24;
        private readonly Dictionary<HexCoordinate, RaisedTerrain> raisedTerrain = new Dictionary<HexCoordinate, RaisedTerrain>();
        private readonly Predicate<HexCoordinate> canOccupyTerrain;
        private readonly Predicate<HexCoordinate> baseMovable;
        private readonly Func<HexCoordinate, HexBoundarySource> sceneBoundary;
        private readonly Func<Key_HexBoundaryProfilePP, HexBoundaryProfileProperty> profiles;
        private readonly Dictionary<HexCoordinate, List<Lease>> wallLeases = new Dictionary<HexCoordinate, List<Lease>>();
        private readonly List<HexSpellWave> casts = new List<HexSpellWave>();
        private readonly Dictionary<HexCoordinate, Vector2> freeSnapshot = new Dictionary<HexCoordinate, Vector2>();
        private readonly List<RelayPulse> relayPulses = new List<RelayPulse>();
        private readonly List<HexCoordinate> expiredCells = new List<HexCoordinate>();
        private readonly HexBoundarySource fixedBoundary = new HexBoundarySource(HexBoundarySettings.Fixed);
        private long nextOrder;
        private int relayWallCount;
        public HexTurretWorld Turrets { get; }
        public HexDirectedPulseWorld Directed { get; }
        public HexAttractionWorld Attraction { get; }
        public string SimulationFault { get; private set; }
        public bool HasFault => SimulationFault != null;
        public double Time { get; private set; }
        // Maps with only fixed and absorbing walls can skip the per-substep gain scan.
        internal bool HasGainBoundaries { get; set; } = true;
        internal bool CombineTurretFields { get; set; }
        public int WallVersion { get; private set; }
        public int TerrainVersion { get; private set; }
        public int ActiveWallCount => wallLeases.Count + raisedTerrain.Count;
        public int RuntimeStructureCount => raisedTerrain.Count;
        public IReadOnlyList<HexSpellWave> Casts => casts;
        public bool IsIdle => casts.Count == 0 && wallLeases.Count == 0 && raisedTerrain.Count == 0 && !Attraction.HasOffsets && Directed.ActiveCount == 0;
        public string LastError { get; private set; }
        public HexWaveWorld(Predicate<HexCoordinate> baseMovable, Func<HexCoordinate, HexBoundarySource> sceneBoundary,
            Func<Key_HexBoundaryProfilePP, HexBoundaryProfileProperty> profiles, Predicate<HexCoordinate> canOccupyTerrain = null,
            Func<Key_HexTurretPP, HexTurretProperty> turrets = null, Func<Key_HexTurretWavePP, HexTurretWaveProperty> shapes = null)
        {
            this.baseMovable = baseMovable; this.sceneBoundary = sceneBoundary; this.profiles = profiles; this.canOccupyTerrain = canOccupyTerrain;
            Turrets = new HexTurretWorld(this, turrets, shapes);
            Attraction = new HexAttractionWorld(this);
            Directed = new HexDirectedPulseWorld(this);
        }
        public bool BaseMovable(HexCoordinate cell) => baseMovable(cell);
        public bool IsRaisedTerrain(HexCoordinate cell) => raisedTerrain.ContainsKey(cell);
        public bool IsBlocked(HexCoordinate cell) => !baseMovable(cell) || IsTemporaryWall(cell);
        public bool IsTemporaryWall(HexCoordinate cell) => baseMovable(cell) && (wallLeases.ContainsKey(cell) || IsRaisedTerrain(cell));
        public float TerrainHeight(HexCoordinate cell)
        {
            if (!raisedTerrain.TryGetValue(cell, out var terrain)) return 0;
            float up = Mathf.SmoothStep(0, 1, (float)((Time - terrain.start) / TerrainBlendSeconds));
            float down = Mathf.SmoothStep(1, 0, (float)((Time - terrain.fallStart) / TerrainBlendSeconds));
            return terrain.height * up * down;
        }

        internal struct RelayPulse
        {
            public HexCoordinate exit;
            public float impulse;
            public int hops;
            public HexWaveSettings settings;
        }

        internal bool PlaceStructure(HexCoordinate cell, HexBuildableProperty structure, int direction)
        {
            if (structure == null || IsBlocked(cell) || !HexSpellProperty.Finite(structure.height) || structure.height <= 0 ||
                !HexSpellProperty.Finite(structure.holdSeconds) || structure.holdSeconds < 0) return false;
            var response = ResolveProfile(Key_HexBoundaryProfilePP.Absorb);
            if (response == null || !response.IsValid || response.mode != HexSpellEdgeMode.Absorb) return false;
            var terrain = new RaisedTerrain
            {
                kind = structure.kind,
                height = structure.height,
                start = Time,
                fallStart = structure.holdSeconds > 0 ? Time + TerrainBlendSeconds + structure.holdSeconds : double.PositiveInfinity,
                source = new HexBoundarySource(response.Settings, true, response.amplification),
                relayGain = Mathf.Clamp(structure.relayGain, 1, 3),
                relayHops = Mathf.Clamp(structure.relayHops, 1, 6)
            };
            if (structure.kind == HexBuildableKind.RelayWall)
            {
                if (structure.inputDirections == null) return false;
                foreach (int input in structure.inputDirections)
                {
                    if (input < 0 || input > 5) return false;
                    var offset = HexCoordinate.GetNeighborDirection(input).Rotate(direction);
                    terrain.exits[cell + offset] = cell + HexCoordinate.GetNeighborDirection((input + 3) % 6).Rotate(direction);
                }
                if (terrain.exits.Count == 0) return false;
                relayWallCount++;
            }
            if (structure.kind == HexBuildableKind.Turret)
            {
                if (!Turrets.Add(cell, structure.turret, direction)) return false;
                terrain.source = new HexBoundarySource(HexBoundarySettings.Fixed);
            }
            raisedTerrain.Add(cell, terrain);
            TerrainVersion++;
            WallVersion++;
            RefreshTopology();
            return true;
        }

        internal bool IsRelayWall(HexCoordinate cell) => raisedTerrain.TryGetValue(cell, out var terrain) &&
            terrain.kind == HexBuildableKind.RelayWall;

        internal bool TryRelay(HexCoordinate wall, HexCoordinate input, float h, float v, int remainingHops, HexWaveSettings settings)
        {
            if (!raisedTerrain.TryGetValue(wall, out var terrain) || !terrain.exits.TryGetValue(input, out var exit))
                return false;

            terrain.flashes[input] = Time;
            if (!IsBlocked(exit) && remainingHops > 0)
            {
                // Convert the intercepted local oscillator energy into an equivalent impulse.
                float stiffness = settings.kOrigin + 6 * settings.kNeighbor;
                float speed = Mathf.Sqrt(v * v + h * h * stiffness / settings.mass);
                float impulse = Mathf.Sign(h) * settings.mass * speed * terrain.relayGain;
                relayPulses.Add(new RelayPulse
                { exit = exit, impulse = impulse, hops = Mathf.Min(remainingHops, terrain.relayHops) - 1, settings = settings });
                terrain.flashes[exit] = Time;
            }
            return true;
        }

        private void RelayWaves()
        {
            if (relayWallCount == 0) return;
            foreach (var cast in casts) cast.InterceptRelays();
            foreach (var pulse in relayPulses)
                casts.Add(HexSpellWave.FromRelay(this, pulse));
            relayPulses.Clear();
        }

        public bool LowerTerrain(HexCoordinate cell)
        {
            if (!raisedTerrain.TryGetValue(cell, out var terrain) || terrain.fallStart <= Time) return false;
            // Let the ascent complete before starting a dispelled wall's descent.
            terrain.fallStart = Math.Max(Time, terrain.start + TerrainBlendSeconds);
            Turrets.Remove(cell);
            return true;
        }

        public int RemoveAllStructures()
        {
            int count=raisedTerrain.Count;
            Turrets.Reset();Attraction.Reset();
            raisedTerrain.Clear();relayPulses.Clear();relayWallCount=0;
            if(count>0){TerrainVersion++;WallVersion++;RefreshTopology();}
            return count;
        }

        private bool CanRaise(HexCoordinate cell)
        {
            var absorb = ResolveProfile(Key_HexBoundaryProfilePP.Absorb);
            if (absorb == null || !absorb.IsValid || absorb.mode != HexSpellEdgeMode.Absorb)
            { LastError = "The Absorb wall profile is unavailable."; return false; }
            if (canOccupyTerrain?.Invoke(cell) == false)
            { LastError = "This cell is occupied, reserved, or needed for an enemy route."; return false; }
            return true;
        }
        internal HexBoundaryProfileProperty ResolveProfile(Key_HexBoundaryProfilePP key) => profiles?.Invoke(key);
        public bool CanBegin(HexSpellProperty spell, HexCoordinate origin, int direction, float multiplier = 1)
        {
            LastError = null;
            if (spell == null) { LastError = "No spell selected."; return false; }
            if (!spell.Validate(out string error)) { LastError = error; return false; }
            if (!HexSpellProperty.Finite(multiplier) || !HexSpellProperty.Finite(spell.strength * multiplier))
            { LastError = "Invalid cast strength."; return false; }
            if (IsBlocked(origin)) { LastError = "The anchor is blocked."; return false; }
            if (spell.terrainRaise.enabled && !CanRaise(origin)) return false;
            foreach (var e in spell.impulses)
            {
                if (IsBlocked(origin + e.offset.Rotate(direction)))
                { LastError = "An event cell overlaps a wall or is outside the map."; return false; }
                float value = e.mode == HexSpellEventMode.Impulse ? e.impulse * spell.strength * multiplier : spell.LiftHeight(e, multiplier);
                if (!HexSpellProperty.Finite(value)) { LastError = "An event exceeds the supported numeric range."; return false; }
            }
            if (spell.walls != null) foreach (var wall in spell.walls)
            {
                var profile = ResolveProfile(wall.response);
                if (profile == null || !profile.IsValid || profile.mode == HexSpellEdgeMode.Free)
                { LastError = "Missing or invalid boundary profile: " + wall.response; return false; }
            }
            return true;
        }
        public HexSpellWave BeginCast(HexSpellProperty spell, HexCoordinate origin, int direction,
            HexWaveSettings settings, float multiplier = 1, bool autoRelease = false)
        {
            if (!CanBegin(spell, origin, direction, multiplier)) return null;
            if (!HexSpellProperty.Finite(settings.mass) || settings.mass <= 0) { LastError = "Mass must be positive."; return null; }
            var cast = new HexSpellWave(this, spell, origin, direction, multiplier, settings, autoRelease);
            casts.Add(cast); return cast;
        }
        public bool ReleaseCast(HexSpellWave cast)
        {
            if (cast == null || !casts.Contains(cast)) return false;
            if (!cast.CanCommit() || (cast.TerrainRaise.enabled && !CanRaise(cast.Origin)))
            {
                cast.Cancel();
                return false;
            }
            cast.Commit();
            if (cast.TerrainRaise.enabled)
            {
                var spec = cast.TerrainRaise;
                var profile = ResolveProfile(Key_HexBoundaryProfilePP.Absorb);
                raisedTerrain.Add(cast.Origin, new RaisedTerrain
                {
                    height = spec.height,
                    start = Time,
                    fallStart = spec.infinite ? double.PositiveInfinity : Time + TerrainBlendSeconds + spec.holdSeconds,
                    source = new HexBoundarySource(profile.Settings, true, profile.amplification)
                });
                TerrainVersion++;
                WallVersion++;
            }
            foreach (var wall in cast.Walls)
            {
                if (!baseMovable(wall.cell)) continue; // Authored geometry always wins.
                if (!wallLeases.TryGetValue(wall.cell, out var leases))
                { leases = new List<Lease>(); wallLeases.Add(wall.cell, leases); }
                leases.Add(new Lease { start = Time, end = Time + cast.WallDuration, order = nextOrder++,
                    source = new HexBoundarySource(wall.settings, true, wall.amplification) });
                WallVersion++;
            }
            RefreshTopology();
            cast.ProcessEvents();
            return true;
        }
        // Same-cell overlaps do not stack. Fixed > Absorb > Amplify; ties use latest creation.
        private static int Priority(HexSpellEdgeMode mode) => mode == HexSpellEdgeMode.Fixed ? 3 : mode == HexSpellEdgeMode.Absorb ? 2 : 1;
        private Lease Effective(List<Lease> leases)
        {
            Lease result = null;
            foreach (var lease in leases)
                if (result == null || Priority(lease.source.Settings.mode) > Priority(result.source.Settings.mode) ||
                    Priority(lease.source.Settings.mode) == Priority(result.source.Settings.mode) && lease.order > result.order)
                    result = lease;
            return result;
        }
        public HexBoundarySource GetWallSource(HexCoordinate cell)
        {
            if (!baseMovable(cell)) return sceneBoundary?.Invoke(cell) ?? fixedBoundary;
            if (raisedTerrain.TryGetValue(cell, out var terrain)) return terrain.source;
            return wallLeases.TryGetValue(cell, out var leases) ? Effective(leases).source : fixedBoundary;
        }
        public float WallRemaining01(HexCoordinate cell)
        {
            if (raisedTerrain.TryGetValue(cell, out var terrain))
                return Mathf.Clamp01((float)((terrain.fallStart - Time + TerrainBlendSeconds) / TerrainBlendSeconds));
            if (!wallLeases.TryGetValue(cell, out var leases)) return 1;
            var lease = Effective(leases);
            return Mathf.Clamp01((float)((lease.end - Time) / (lease.end - lease.start)));
        }
        public float WallFlash(HexCoordinate cell) => Mathf.Clamp01(1 - (float)(Time - GetWallSource(cell).LastTriggerTime) / 0.16f);
        public float ContactFlash(HexCoordinate wall, HexCoordinate contact)
        {
            if (raisedTerrain.TryGetValue(wall, out var terrain) && terrain.flashes.TryGetValue(contact, out double flash))
                return Mathf.Clamp01(1 - (float)(Time - flash) / 0.22f);
            var source = GetWallSource(wall);
            return source.ContactFlash(contact, Time);
        }
        public float Height(HexCoordinate cell) { float h = Directed.Height(cell); foreach (var cast in casts) h += cast.GetHeight(cell); return h; }
        public float DamageHeight(HexCoordinate cell)
        {
            float height = Directed.Height(cell);
            foreach (var cast in casts) height += cast.GetDamageHeight(cell);
            return height;
        }

        public float Velocity(HexCoordinate cell) { float v = Directed.Velocity(cell); foreach (var cast in casts) v += cast.GetVelocity(cell); return v; }
        public HexMotionControl Control(HexCoordinate cell)
        {
            var control = HexMotionControl.Free;
            foreach (var cast in casts) control = (HexMotionControl)Mathf.Max((int)control, (int)cast.GetControl(cell));
            return control;
        }
        private void RefreshTopology() { foreach (var cast in casts) cast.RefreshTopology(); }
        private void ProcessBoundaries()
        {
            expiredCells.Clear();
            foreach (var pair in wallLeases)
            {
                if (pair.Value.RemoveAll(x => Time + 1e-8 >= x.end) > 0) WallVersion++;
                if (pair.Value.Count == 0) expiredCells.Add(pair.Key);
            }
            foreach (var c in expiredCells) wallLeases.Remove(c);
            expiredCells.Clear();
            foreach (var pair in raisedTerrain)
                if (Time + 1e-8 >= pair.Value.fallStart + TerrainBlendSeconds) expiredCells.Add(pair.Key);
            foreach (var cell in expiredCells)
            {
                if (IsRelayWall(cell)) relayWallCount--;
                Turrets.Remove(cell);
                raisedTerrain.Remove(cell);
                TerrainVersion++;
                WallVersion++;
            }
            RefreshTopology();
            foreach (var cast in casts)
            {
                if (cast.AutoRelease && cast.Phase == HexCastPhase.Ready) ReleaseCast(cast);
                cast.ProcessEvents();
            }
        }
        private void Amplify()
        {
            freeSnapshot.Clear();
            foreach (var cast in casts) cast.CollectFree(freeSnapshot);
            foreach (var pair in freeSnapshot)
            {
                float gain = 0;
                for (int d = 0; d < 6; d++)
                {
                    var wall = pair.Key.GetNeighbor(d);
                    if (IsBlocked(wall)) gain += GetWallSource(wall).ConsumeGain(pair.Key, pair.Value.x, pair.Value.y, Time);
                }
                if (gain > 0) foreach (var cast in casts) cast.Boost(pair.Key, 1 + gain);
            }
        }
        public void Step(float deltaTime)
        {
            if (HasFault || !HexSpellProperty.Finite(deltaTime) || deltaTime <= 0) return;
            double end = Time + deltaTime;
            ProcessBoundaries();
            while (Time < end - 1e-8 && !HasFault)
            {
                double stop = Math.Min(end, Directed.NextBoundary());
                foreach (var pair in wallLeases) foreach (var lease in pair.Value) stop = Math.Min(stop, lease.end);
                foreach (var terrain in raisedTerrain.Values) stop = Math.Min(stop, terrain.fallStart + TerrainBlendSeconds);
                foreach (var cast in casts)
                {
                    stop = Math.Min(stop, cast.NextBoundary());
                    var s = cast.Settings;
                    float frequency = Mathf.Sqrt((s.kOrigin + 12 * s.kNeighbor) / s.mass);
                    float rate = Mathf.Max(frequency / 0.35f, (cast.MaximumDamping + 12 * s.cNeighbor) / (0.5f * s.mass));
                    if (rate > 0) stop = Math.Min(stop, Time + 1.0 / rate);
                    stop = Math.Min(stop, Time + deltaTime / Mathf.Max(1, s.minimumSubsteps));
                }
                if (stop <= Time + 1e-8) stop = Math.Min(end, Time + 1e-6);
                float dt = (float)(stop - Time);
                foreach (var cast in casts) cast.Integrate(dt);
                Time = stop;
                foreach (var cast in casts) cast.AdvanceControl(dt);
                Directed.Step();
                Turrets.Step(dt, casts);
                Attraction.Step();
                RelayWaves();
                if (HasGainBoundaries) Amplify();
                ProcessBoundaries();
            }
            foreach (var cast in casts) cast.CheckSleep();
            casts.RemoveAll(x => x.IsFinished);
        }
        internal void FailSimulation(string reason) { if (SimulationFault == null) SimulationFault = reason; }

        // The soft ripple deals damage. Its centre sends one distinct signal per aligned
        // inlet, even when two towers share the same tile. Ring-down never recharges it.
        public bool TryEmitValePulse(HexCoordinate target, HexTurretWaveProperty shape, HexWaveSettings settings)
        {
            if(!Turrets.DirectedPowerOnly || !shape || shape.IsDirected ||
                !TryEmitTurretWave(target,0,96,1,shape,settings,6,.08f))return false;
            for(int side=0;side<6;side++)
            {
                if(!Turrets.TryGet(target.GetNeighbor(side),out var tower))continue;
                for(int port=0;port<tower.Data.inputs.Length;port++)
                {
                    if(tower.InputCell(port)!=target)continue;
                    Turrets.ReceiveDirected(tower.Cell,target,100,settings);
                    break;
                }
            }
            return true;
        }

        internal void EmitTurretWave(HexCoordinate origin, int direction, double energy, float sign,
            HexTurretWaveProperty shape, HexWaveSettings settings)
            =>TryEmitTurretWave(origin,direction,energy,sign,shape,settings,6);

        internal bool TryEmitTurretWave(HexCoordinate origin,int direction,double energy,float sign,
            HexTurretWaveProperty shape,HexWaveSettings settings,int propagationLength,float damageScale=1f,int hops=0)
        {
            if(shape==null||IsBlocked(origin)||energy<=0||double.IsInfinity(energy)||double.IsNaN(energy)||HasFault||
                settings.mass<=0||!HexSpellProperty.Finite(settings.mass)||shape.ResolveCells(this,origin,direction,propagationLength).Count==0)return false;
            if(shape.IsDirected) return Directed.Emit(origin,direction,propagationLength,energy,shape,settings,hops:hops);
            // The Eclipse board stays fixed in combat. A barrel can reuse its linear
            // wave field while it rings down instead of allocating a field per shot.
            if(CombineTurretFields)
                foreach(var wave in casts)
                    if(wave.DamageScale==damageScale && wave.Reignite(shape,origin,direction,energy,sign,propagationLength))return true;
            casts.Add(new HexSpellWave(this,shape,origin,direction,energy,sign,settings,propagationLength){DamageScale=damageScale});
            return !HasFault;
        }

        public void ClearWaves(bool preserveTurretStorage=false)
        {
            Directed.Clear();
            foreach (var cast in casts) cast.Cancel();
            casts.Clear();
            freeSnapshot.Clear();
            relayPulses.Clear();
            Turrets.ClearWaves(preserveTurretStorage);
            if(wallLeases.Count>0){wallLeases.Clear();WallVersion++;RefreshTopology();}
            SimulationFault = null;
        }

        public void Reset()
        {
            Turrets.Reset();
            Directed.Clear();
            Attraction.Reset();
            SimulationFault = null;
            foreach (var cast in casts) cast.Cancel();
            if (raisedTerrain.Count > 0) TerrainVersion++;
            casts.Clear(); wallLeases.Clear(); raisedTerrain.Clear(); freeSnapshot.Clear(); relayPulses.Clear(); relayWallCount = 0; Time = 0; WallVersion++;
        }
    }
}