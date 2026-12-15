using System;
using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed class HexTurretState
    {
        public HexCoordinate Cell { get; internal set; }
        public int Direction { get; internal set; }
        public HexTurretProperty Data { get; internal set; }
        public int UsesLeft { get; internal set; }
        public double CooldownUntil { get; internal set; }
        public int ReceivedCount { get; internal set; }
        public int OutputCount { get; internal set; }
        public int ReflectedCount { get; internal set; }
        public double LastInputTime { get; internal set; } = double.NegativeInfinity;
        public double LastOutputTime { get; internal set; } = double.NegativeInfinity;
        public double LastInputEnergy { get; internal set; }
        public double LastOutputEnergy { get; internal set; }
        public double StoredEnergy { get; internal set; }
        public int Collected { get; internal set; }
        internal double windowEnd;
        internal HexWaveSettings lastSettings;
        internal double nextShotAt;
        internal bool shotPending;
        internal readonly Dictionary<int,double> inputs = new Dictionary<int,double>();
        internal readonly Dictionary<(HexSpellWave Wave,int Port),Gate> gates = new Dictionary<(HexSpellWave,int),Gate>();
        internal sealed class Gate { public bool armed=true, capturing; public double quietSince=double.NaN, until, peak; public float sign; }
        internal int pendingEmissions;
        public bool Routing { get; internal set; }
        internal double routeEnergy;
        internal float routeSign;
        internal HexWaveSettings routeSettings;
        public bool IsBroken => UsesLeft <= 0 && !EffectActive && !Routing && pendingEmissions == 0;
        public bool EffectActive { get; internal set; }
        public bool IsCooling(double time) => UsesLeft <= 0 || Routing || CooldownUntil>time;
        public HexCoordinate InputCell(int index)=>Cell+HexCoordinate.GetNeighborDirection(Data.inputs[index]).Rotate(Direction);
        public HexCoordinate OutputCell(int index)=>Cell+HexCoordinate.GetNeighborDirection(Data.outputs[index]).Rotate(Direction);
    }

    /// <summary>Port contacts are sampled from the same physical snapshot. Outputs are queued until all receivers finish.</summary>
    public sealed class HexTurretWorld
    {
        // Rune Vale uses explicit source, port and transfer events. Other boards
        // continue to harvest the motion of arbitrary physical wave fronts.
        internal bool DirectedPowerOnly { get; set; }
        internal bool FocusSplits { get; set; }
        const int MaxValeHops=12;
        private struct Output
        {
            public HexCoordinate source, cell;
            public HexTurretWaveProperty shape;
            public int direction;
            public int length, hops;
            public double energy, due;
            public float sign;
            public HexWaveSettings settings;
        }
        private struct Input
        {
            public HexTurretState target;
            public HexSpellWave wave;
            public int port, hops;
            public double energy;
            public float sign;
            public HexWaveSettings settings;
        }
        private readonly List<Input> received=new List<Input>();
        private readonly List<Input> directedInputs=new List<Input>();
        private readonly Dictionary<(HexSpellWave Wave,HexCoordinate Cell),int> sharedContacts=new Dictionary<(HexSpellWave,HexCoordinate),int>();
        private readonly HexWaveWorld world;
        private readonly Func<Key_HexTurretPP,HexTurretProperty> definitions;
        private readonly Func<Key_HexTurretWavePP,HexTurretWaveProperty> shapes;
        private readonly Dictionary<HexCoordinate,HexTurretState> states=new Dictionary<HexCoordinate,HexTurretState>();
        private readonly List<Output> pending=new List<Output>();
        private readonly List<(HexSpellWave Wave,int Port)> deadGates=new List<(HexSpellWave,int)>();
        public IReadOnlyDictionary<HexCoordinate,HexTurretState> States=>states;
        public int PendingOutputs {get{int count=pending.Count;foreach(var state in states.Values)if(state.shotPending)count++;return count;}}
        public int Version { get; private set; }

        internal HexTurretWorld(HexWaveWorld world,Func<Key_HexTurretPP,HexTurretProperty> definitions,
            Func<Key_HexTurretWavePP,HexTurretWaveProperty> shapes)
        { this.world=world;this.definitions=definitions;this.shapes=shapes; }

        internal bool Add(HexCoordinate cell,Key_HexTurretPP key,int direction)
        {
            var data=definitions?.Invoke(key);
            if(data==null||!data.Validate(out _)||states.ContainsKey(cell))return false;
            var shape=shapes?.Invoke(data.wave);
            if(shape==null||!shape.Validate())return false;
            states.Add(cell,new HexTurretState {Cell=cell,Data=data,Direction=(direction%6+6)%6,UsesLeft=data.uses});
            Version++;
            return true;
        }

        internal void Remove(HexCoordinate cell)
        {
            if(!states.Remove(cell))return;
            // Demolition cancels buffered outputs, while waves already in the world remain alive.
            pending.RemoveAll(output=>output.source==cell);
            world.Attraction.Stop(cell);
            Version++;
        }
        public bool TryGet(HexCoordinate cell,out HexTurretState state)=>states.TryGetValue(cell,out state);

        internal void Step(float dt,IReadOnlyList<HexSpellWave> waves)
        {
            received.Clear();sharedContacts.Clear();
            foreach(var state in states.Values)
            {
                if(state.EffectActive && !world.Attraction.IsActiveAt(state.Cell)) state.EffectActive=false;
                if(DirectedPowerOnly)continue;
                foreach(var wave in waves) Sample(state,wave);
                deadGates.Clear();
                foreach(var gate in state.gates)if(gate.Key.Wave.IsFinished||!gate.Key.Wave.HasPhysicalFields)deadGates.Add(gate.Key);
                foreach(var gate in deadGates)state.gates.Remove(gate);
            }
            foreach(var input in received)
            {
                var key=(input.wave,input.target.InputCell(input.port));
                sharedContacts.TryGetValue(key,out int count);sharedContacts[key]=count+1;
            }
            foreach(var input in received)
            {
                if(input.target.IsCooling(world.Time)){input.target.ReflectedCount++;continue;}
                var cell=input.target.InputCell(input.port);
                input.wave.ConsumePhysical(cell);
                Receive(input.target,input.port,input.energy/sharedContacts[(input.wave,cell)],input.sign,input.settings);
            }
            foreach(var input in directedInputs)
                if(states.TryGetValue(input.target.Cell,out var current)&&current==input.target)Receive(input.target,input.port,input.energy,1,input.settings,input.hops);
            directedInputs.Clear();
            foreach(var state in states.Values)
            {
                if(state.Data.kind==HexTurretKind.RotaryRouter && state.routeEnergy>0 && !state.IsCooling(world.Time))
                {
                    double energy=state.routeEnergy;state.routeEnergy=0;
                    state.ReceivedCount++;state.LastInputTime=world.Time;state.LastInputEnergy=energy;
                    Fire(state,energy,state.routeSign,state.routeSettings);
                }
                if(state.inputs.Count>0&&world.Time>=state.windowEnd)
                    Fire(state,state.StoredEnergy,1,state.lastSettings);
                if(state.Data.kind==HexTurretKind.Cannon)AdvanceCannon(state);
            }
            int dueCount=pending.Count;
            for(int i=dueCount-1;i>=0;i--)
            {
                var output=pending[i];
                if(world.Time+1e-8<output.due)continue;
                pending.RemoveAt(i);
                if(states.TryGetValue(output.source,out var sourceState)) sourceState.pendingEmissions=Math.Max(0,sourceState.pendingEmissions-1);
                if(states.TryGetValue(output.cell,out var target))
                {
                    int port=-1;
                    for(int p=0;p<target.Data.inputs.Length;p++)if(target.InputCell(p)==output.source){port=p;break;}
                    if(port>=0&&!target.IsCooling(world.Time))Receive(target,port,output.energy,output.sign,output.settings,output.hops);
                    else target.ReflectedCount++;
                }
                else if(!world.IsBlocked(output.cell))
                {
                    if(sourceState!=null && sourceState.Data.kind==HexTurretKind.RotaryRouter && output.shape.IsDirected)
                    {
                        if(world.Directed.Emit(output.cell,output.direction,output.length,output.energy,output.shape,output.settings,()=>CompleteRoute(sourceState)))continue;
                    }
                    else world.TryEmitTurretWave(output.cell,output.direction,output.energy,output.sign,output.shape,output.settings,output.length,hops:output.hops);
                }
                if(sourceState!=null)CompleteRoute(sourceState);
            }
        }

        internal bool ReceiveDirected(HexCoordinate cell,HexCoordinate from,double energy,HexWaveSettings settings,int hops=0)
        {
            if(!states.TryGetValue(cell,out var target))return false;
            if(target.IsCooling(world.Time)){target.ReflectedCount++;return false;}
            for(int i=0;i<target.Data.inputs.Length;i++)if(target.InputCell(i)==from)
            {directedInputs.Add(new Input{target=target,port=i,energy=energy,sign=1,settings=settings,hops=hops});return true;}
            target.ReflectedCount++;return false;
        }

        private void Sample(HexTurretState state,HexSpellWave wave)
        {
            int selected=-1;
            double strongest=0;
            float sign=1;
            for(int port=0;port<state.Data.inputs.Length;port++)
            {
                var cell=state.InputCell(port);
                if(!wave.SamplePhysical(cell,out float h,out float v))continue;
                var key=(wave,port);
                if(!state.gates.TryGetValue(key,out var gate)){gate=new HexTurretState.Gate();state.gates.Add(key,gate);}
                var settings=wave.Settings;
                float stiffness=settings.kOrigin+6*settings.kNeighbor;
                double energy=0.5*settings.mass*v*v+0.5*stiffness*h*h;
                float amplitude=(float)Math.Sqrt(2*energy/Math.Max(0.0001,stiffness));
                if(gate.capturing)
                {
                    if(state.IsCooling(world.Time)){gate.capturing=false;continue;}
                    gate.peak=Math.Max(gate.peak,energy);
                    if(world.Time>=gate.until)
                    {
                        gate.capturing=false;
                        if(gate.peak>strongest){strongest=gate.peak;selected=port;sign=gate.sign;}
                    }
                    continue;
                }
                if(amplitude<state.Data.triggerHeight*state.Data.rearmRatio)
                {
                    if(double.IsNaN(gate.quietSince))gate.quietSince=world.Time;
                    if(world.Time-gate.quietSince>=state.Data.rearmSeconds)gate.armed=true;
                    continue;
                }
                gate.quietSince=double.NaN;
                if(state.IsCooling(world.Time))
                {
                    if(gate.armed&&amplitude>=state.Data.triggerHeight){state.ReflectedCount++;gate.armed=false;}
                    continue;
                }
                var behind=cell+HexCoordinate.GetNeighborDirection(state.Data.inputs[port]).Rotate(state.Direction);
                wave.SamplePhysical(behind,out float backHeight,out _);
                double incoming=settings.kNeighbor*(backHeight-h)*v;
                if(!gate.armed||Mathf.Abs(h)<state.Data.triggerHeight||incoming<=0)continue;
                gate.armed=false;gate.capturing=true;gate.peak=energy;gate.sign=h<0?-1:1;
                gate.until=world.Time+state.Data.captureSeconds;
            }
            if(selected<0)return;
            // One wave-front episode is one tower interaction even when it touches several faces.
            for(int port=0;port<state.Data.inputs.Length;port++)
                if(state.gates.TryGetValue((wave,port),out var gate)){gate.armed=false;gate.capturing=false;}
            received.Add(new Input{target=state,wave=wave,port=selected,energy=strongest,sign=sign,settings=wave.Settings});
        }

        private void Receive(HexTurretState state,int port,double energy,float sign,HexWaveSettings settings,int hops=0)
        {
            if(state.IsCooling(world.Time)||state.UsesLeft<=0)return;
            if(state.Data.kind==HexTurretKind.RotaryRouter)
            {
                if(energy>state.routeEnergy){state.routeEnergy=energy;state.routeSign=sign;state.routeSettings=settings;}
                return;
            }
            state.ReceivedCount++;
            state.LastInputTime=world.Time;
            state.LastInputEnergy=energy;
            state.lastSettings=settings;
            if(state.Data.kind==HexTurretKind.Cannon)
            {
                double efficiency=state.Data.receptionEfficiency;
                if(FocusSplits && energy<100)efficiency*=1.5;
                double charged=state.StoredEnergy+energy*efficiency;
                if(double.IsNaN(charged)||double.IsInfinity(charged)){world.FailSimulation("Cannon charge overflow at "+state.Cell);return;}
                state.StoredEnergy=Math.Min(charged,state.Data.requiredEnergy);state.Collected++;
                return;
            }
            if(state.Data.kind==HexTurretKind.Merger)
            {
                if(state.inputs.Count==0)state.windowEnd=world.Time+state.Data.mergeWindow;
                state.inputs.TryGetValue(port,out double prior);
                state.inputs[port]=Math.Max(prior,energy);
                state.StoredEnergy=0;
                foreach(double value in state.inputs.Values)state.StoredEnergy+=value;
                state.Collected=state.inputs.Count;
                if(state.inputs.Count>=state.Data.inputs.Length)Fire(state,state.StoredEnergy,1,settings);
                return;
            }
            if(state.Data.kind==HexTurretKind.Reservoir)
            {
                state.StoredEnergy+=energy;state.Collected++;
                if(state.Collected>=state.Data.collectCount)
                { Fire(state,state.StoredEnergy,1,settings); }
                return;
            }
            // Feedback loops of Bends must eventually die even if perfectly closed.
            if(!DirectedPowerOnly || hops<MaxValeHops)Fire(state,energy,sign,settings,hops);
        }

        private void Fire(HexTurretState state,double energy,float sign,HexWaveSettings settings,int hops=0)
        {
            var shape=shapes(state.Data.wave);
            double total=shape!=null&&shape.IsDirected
                ? Math.Min(energy,shape.maxOutputEnergy/state.Data.energyGain)*state.Data.energyGain
                : energy*state.Data.energyGain;
            if(shape!=null&&shape.IsDirected)total=Math.Min(total,shape.maxOutputEnergy);
            if(double.IsNaN(total)||double.IsInfinity(total)||total<0){world.FailSimulation("Turret energy overflow at "+state.Cell);return;}
            float sum=0;foreach(float weight in state.Data.outputWeights)sum+=weight;
            int before=pending.Count;
            for(int i=0;i<state.Data.outputs.Length;i++)
                if(CanOutput(state,i)) pending.Add(new Output { source=state.Cell,cell=state.OutputCell(i),hops=hops+1,
                    direction=DirectionOf(HexCoordinate.GetNeighborDirection(state.Data.outputs[i]).Rotate(state.Direction)),
                    shape=shapes(state.Data.wave),length=state.Data.propagationLength,energy=total*state.Data.outputWeights[i]/sum,
                    sign=state.Data.kind==HexTurretKind.Cannon?1:sign,settings=settings,
                    due=world.Time+Math.Max(0.001,state.Data.outputDelay) });
            state.StoredEnergy=0;state.Collected=0;state.inputs.Clear();
            if(pending.Count==before)return; // A fully blocked transfer does not wear the tower.
            state.pendingEmissions+=pending.Count-before;
            if(state.Data.kind==HexTurretKind.RotaryRouter)state.Routing=true;
            state.LastOutputEnergy=total;
            state.LastOutputTime=world.Time;
            state.OutputCount++;state.UsesLeft--;
            if(state.UsesLeft<=0)state.CooldownUntil=0;
        }

        private void CompleteRoute(HexTurretState state)
        {
            if(!state.Routing || !states.TryGetValue(state.Cell,out var current)||current!=state)return;
            state.Routing=false;state.routeEnergy=0;state.Direction=(state.Direction+1)%6;Version++;
        }

        private bool CanOutput(HexTurretState state,int output)
        {
            var cell=state.OutputCell(output);
            if(!states.TryGetValue(cell,out var target))return !world.IsBlocked(cell);
            if(target.IsCooling(world.Time))return false;
            for(int i=0;i<target.Data.inputs.Length;i++)if(target.InputCell(i)==state.Cell)return true;
            return false;
        }

        private void AdvanceCannon(HexTurretState state)
        {
            var data=state.Data;
            if(state.IsCooling(world.Time)||state.EffectActive||state.StoredEnergy<data.requiredEnergy||world.HasFault)return;
            if(world.Time+1e-8<state.nextShotAt)return;
            if(!state.shotPending)
            {state.shotPending=true;state.nextShotAt=world.Time+Math.Max(0.001,data.outputDelay);return;}
            if(data.cannonEffect==HexCannonEffect.Attraction)
            {
                if(!world.Attraction.Activate(state)) {state.shotPending=false;state.nextShotAt=world.Time+0.1;return;}
                state.EffectActive=true;
                CompleteCannon(state,0);
                return;
            }
            var shape=shapes(data.wave);
            // A cannon attack needs open terrain at every outlet. No charge is spent on a blocked attempt.
            for(int i=0;i<data.outputs.Length;i++)
                if(shape==null||shape.ResolveCells(world,state.OutputCell(i),OutputRotation(state,i),data.propagationLength).Count==0)
                {state.shotPending=false;state.nextShotAt=world.Time+0.1;return;}
            float sum=0;foreach(float weight in data.outputWeights)sum+=weight;
            for(int i=0;i<data.outputs.Length;i++)
                if(!world.TryEmitTurretWave(state.OutputCell(i),OutputRotation(state,i),data.outputEnergy*data.outputWeights[i]/sum,
                    1,shape,state.lastSettings,data.propagationLength))return;
            CompleteCannon(state,data.outputEnergy);
        }

        private void CompleteCannon(HexTurretState state,double outputEnergy)
        {
            var data=state.Data;
            state.StoredEnergy=0;
            state.LastOutputEnergy=outputEnergy;state.LastOutputTime=world.Time;
            state.OutputCount++;state.UsesLeft--;state.Collected=0;state.shotPending=false;
            state.nextShotAt=world.Time+Math.Max(data.attackInterval,data.outputDelay);
            if(state.UsesLeft<=0)state.CooldownUntil=0;
        }

        internal static int OutputRotation(HexTurretState state,int index)=>DirectionOf(
            HexCoordinate.GetNeighborDirection(state.Data.outputs[index]).Rotate(state.Direction));

        internal static int DirectionOf(HexCoordinate offset)
        {
            for(int i=0;i<6;i++)if(HexCoordinate.GetNeighborDirection(1).Rotate(i)==offset)return i;
            return 0;
        }

        public bool Repair(HexTurretState state)
        {
            if(state==null || !state.IsBroken || !states.TryGetValue(state.Cell,out var current) || current!=state)return false;
            state.CooldownUntil=0;state.UsesLeft=state.Data.uses;state.nextShotAt=world.Time;
            state.StoredEnergy=0;state.Collected=0;state.inputs.Clear();state.shotPending=false;
            Version++;return true;
        }
        public void DebugRepairAll()
        {
            foreach(var state in states.Values){state.UsesLeft=state.Data.uses;state.CooldownUntil=0;}
            Version++;
        }
        public void ResetCooldowns() => DebugRepairAll(); // Compatibility for older editor tools; debug only.
        public void ClearStorage()
        {
            foreach(var state in states.Values){state.StoredEnergy=0;state.Collected=0;state.inputs.Clear();state.shotPending=false;}
        }
        public void ClearWaves(bool preserveStorage=false)
        {
            pending.Clear();directedInputs.Clear();
            foreach(var state in states.Values){CompleteRoute(state);state.routeEnergy=0;state.gates.Clear();state.pendingEmissions=0;state.shotPending=false;}
            if(!preserveStorage)ClearStorage();
        }
        internal void Reset(){states.Clear();pending.Clear();directedInputs.Clear();Version++;}
    }
}