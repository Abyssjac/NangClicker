using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NangClicker.HexWave.Editor
{
    /// <summary>Deterministic checks for routing state and a real-physics pass through the authored sandbox.</summary>
    public static class HexTurretVerification
    {
        private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        private const string Root="Assets/A_Systems/HexTurretSystem/AllSOs/";
        private static HexCoordinate C(int a,int b)=>HexCoordinate.FromAxial(a,b);
        private static readonly HexWaveSettings Settings=new HexWaveSettings
        {mass=1,kOrigin=20,kNeighbor=35,cOrigin=1.8f,cNeighbor=0.6f,sleepHeight=0.0005f,sleepVelocity=0.0005f,sleepSteps=12,minimumSubsteps=1};
        private static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
        private static void TimeAt(HexWaveWorld world,double time)=>typeof(HexWaveWorld).GetField("<Time>k__BackingField",Hidden).SetValue(world,time);
        private static void Tick(HexWaveWorld world,double time)
        {TimeAt(world,time);Call(world.Turrets,"Step",0.01f,world.Casts);}
        private static void Receive(HexWaveWorld world,HexTurretState tower,int port,double energy)
            =>Call(world.Turrets,"Receive",tower,port,energy,1f,Settings);
        private static double Kinetic(HexSpellWave wave)
        {double energy=0;for(int i=0;i<wave.CellCount;i++)energy+=0.5*Settings.mass*wave.GetVelocity(i)*wave.GetVelocity(i);return energy;}
        private static void Snapshot(HexSpellWave wave,HexCoordinate port,bool active)
        {
            var fields=(IList)typeof(HexSpellWave).GetField("fields",Hidden).GetValue(wave);
            foreach(var field in fields){
                var h=(float[])field.GetType().GetField("height").GetValue(field);
                var v=(float[])field.GetType().GetField("velocity").GetValue(field);
                Array.Clear(h,0,h.Length);Array.Clear(v,0,v.Length);
                if(!active)continue;
                for(int i=0;i<wave.CellCount;i++){
                    if(wave.GetCoordinate(i)==port){h[i]=0.1f;v[i]=1;}
                    if(wave.GetCoordinate(i)==port+C(-1,0)){h[i]=0.2f;v[i]=1;}
                }
            }
        }

        private static void SnapshotContacts(HexSpellWave wave,HexTurretState tower,params int[] ports)
        {
            var fields=(IList)typeof(HexSpellWave).GetField("fields",Hidden).GetValue(wave);
            foreach(var field in fields)
            {
                var h=(float[])field.GetType().GetField("height").GetValue(field);
                var v=(float[])field.GetType().GetField("velocity").GetValue(field);
                Array.Clear(h,0,h.Length);Array.Clear(v,0,v.Length);
                foreach(int port in ports)
                {
                    var input=tower.InputCell(port);
                    var behind=input+HexCoordinate.GetNeighborDirection(tower.Data.inputs[port]).Rotate(tower.Direction);
                    for(int i=0;i<wave.CellCount;i++)
                    {
                        if(wave.GetCoordinate(i)==input){h[i]=0.1f;v[i]=1;}
                        if(wave.GetCoordinate(i)==behind)h[i]=0.2f;
                    }
                }
            }
        }

        [MenuItem("Tools/Hex Wave/Verify Turret Simulation")]
        public static void RunMenu()=>Debug.Log(Run());
        public static string Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Run outside Play Mode.");
            int checks=0;
            Action<bool,string> check=(ok,why)=>{if(!ok)throw new InvalidOperationException(why);checks++;};
            var towers=AssetDatabase.LoadAssetAtPath<HexTurretDatabase>(Root+"HexTurretSOs/HexTurretDB_main.asset");
            var shapes=AssetDatabase.LoadAssetAtPath<HexTurretWaveDatabase>(Root+"HexTurretWaveSOs/HexTurretWaveDB_main.asset");
            var buildings=AssetDatabase.LoadAssetAtPath<HexBuildableDatabase>("Assets/A_Systems/HexBuildableSystem/AllSOs/HexBuildableSOs/HexBuildableDB_main.asset");
            check(towers!=null&&towers.Entries.Count==System.Enum.GetValues(typeof(Key_HexTurretPP)).Length-1,"Every turret definition must be registered.");
            check(shapes!=null&&shapes.Entries.Count==5,"Five output shapes must be registered.");
            var legacyShapes=new Dictionary<Key_HexTurretWavePP,HexTurretWaveProperty>();
            foreach(var shape in shapes.Entries){var clone=Object.Instantiate(shape);clone.oneShot=false;legacyShapes.Add(shape.EnumKey,clone);}
            Func<Key_HexTurretWavePP,HexTurretWaveProperty> getShape=k=>legacyShapes[k];
            var clones=new Dictionary<Key_HexTurretPP,HexTurretProperty>();
            foreach(var data in towers.Entries){check(data.Validate(out _),data.name+" must validate.");var clone=Object.Instantiate(data);clone.uses=3;clones.Add(data.EnumKey,clone);}
            foreach(var data in shapes.Entries)check(data.Validate(),data.name+" must validate.");
            Func<HexWaveWorld> create=()=>new HexWaveWorld(_=>true,null,HexSpellSceneSetup.ResolveProfile,null,k=>clones[k],getShape);
            Func<HexWaveWorld,Key_HexTurretPP,HexCoordinate,int,HexTurretState> place=(w,k,c,d)=>{
                var b=buildings.GetByEnum((Key_HexBuildablePP)Enum.Parse(typeof(Key_HexBuildablePP),k.ToString()));
                check((bool)Call(w,"PlaceStructure",c,b,d),"Tower placement failed: "+k);
                w.Turrets.TryGet(c,out var state);return state;
            };
            try{
                var splitterData=clones[Key_HexTurretPP.Splitter];
                check(splitterData.inputs.Length==1&&splitterData.inputs[0]==4&&
                    splitterData.outputs.Length==3&&splitterData.outputs[0]==0&&splitterData.outputs[1]==1&&splitterData.outputs[2]==2,
                    "Splitter must have one inlet and left/forward/right outlets.");
                foreach(var key in new[]{Key_HexTurretPP.LineCannon,Key_HexTurretPP.FanCannon,Key_HexTurretPP.RingCannon})
                {
                    var data=clones[key];
                    check(data.inputs.Length==3&&data.inputs[0]==3&&data.inputs[1]==4&&data.inputs[2]==5,
                        "Every cannon must accept the original inlet and its two neighboring directions.");
                    float capture=data.captureSeconds,required=data.requiredEnergy,efficiency=data.receptionEfficiency;
                    data.captureSeconds=0.01f;data.requiredEnergy=100000;data.receptionEfficiency=1;
                    for(int rotation=0;rotation<6;rotation++)
                    {
                        var w=create();var tower=place(w,key,C(0,0),rotation);
                        Call(w,"EmitTurretWave",tower.InputCell(0),0,4d,1f,getShape(Key_HexTurretWavePP.Pulse),Settings);
                        SnapshotContacts(w.Casts[0],tower,0,1,2);Tick(w,0.01);Tick(w,0.03);
                        check(tower.ReceivedCount==1&&Math.Abs(tower.StoredEnergy-1.65)<0.0001,
                            "One broad wave touching three inlets must be charged once, not tripled.");
                        for(int port=0;port<3;port++)
                        {
                            Call(w,"EmitTurretWave",tower.InputCell(port),0,4d,1f,getShape(Key_HexTurretWavePP.Pulse),Settings);
                            SnapshotContacts(w.Casts[w.Casts.Count-1],tower,port);
                        }
                        Tick(w,0.05);Tick(w,0.07);
                        check(tower.ReceivedCount==4&&Math.Abs(tower.StoredEnergy-6.6)<0.0001&&tower.OutputCount==0,
                            "Independent waves from all three rotated ports must charge the shared store.");
                    }
                    data.captureSeconds=capture;data.requiredEnergy=required;data.receptionEfficiency=efficiency;
                }
                foreach(var data in towers.Entries)for(int d=0;d<6;d++){
                    var w=create();var s=place(w,data.EnumKey,C(0,0),d);
                    for(int p=0;p<data.inputs.Length;p++)check(s.InputCell(p)==HexCoordinate.GetNeighborDirection(data.inputs[p]).Rotate(d),"Input rotation mismatch.");
                    for(int p=0;p<data.outputs.Length;p++)check(s.OutputCell(p)==HexCoordinate.GetNeighborDirection(data.outputs[p]).Rotate(d),"Output rotation mismatch.");
                    check(w.IsBlocked(C(0,0)),"Turrets must remain physical obstacles.");
                }
                var world=create();var amp=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);
                Receive(world,amp,0,2);check(Math.Abs(amp.LastOutputEnergy-2*amp.Data.energyGain)<1e-7,"Amplification must scale energy.");
                Receive(world,amp,0,2);Receive(world,amp,0,2);
                check(amp.IsCooling(world.Time)&&amp.OutputCount==3&&amp.UsesLeft==0,"Last use must still create its output.");
                Receive(world,amp,0,20);check(amp.ReceivedCount==3,"Cooldown must not store inputs.");
                Tick(world,0.1);check(world.Casts.Count==3,"Cooldown must not revoke the last queued output.");
                check(world.Turrets.PendingOutputs==0,"Due outputs must drain.");
                Tick(world,5.2);check(amp.IsBroken&&amp.UsesLeft==0,"Broken towers must never automatically recover.");
                check(world.Turrets.Repair(amp)&&amp.UsesLeft==3&&amp.StoredEnergy==0,"Explicit repair restores durability and clears charge.");
                Receive(world,amp,0,1);int active=world.Casts.Count;
                world.LowerTerrain(C(0,0));check(world.Turrets.PendingOutputs==0&&!world.Turrets.TryGet(C(0,0),out _),"Demolition must cancel only buffered output.");
                check(world.Casts.Count==active,"Demolition must retain already emitted waves.");

                world=create();var split=place(world,Key_HexTurretPP.Splitter,C(0,0),0);
                Receive(world,split,0,10);Tick(world,0.1);
                double output=0;foreach(var wave in world.Casts)output+=Kinetic(wave);
                check(world.Casts.Count==3&&Math.Abs(output-10)<0.001,"Three-way splitter must divide rather than duplicate energy.");
                foreach(var wave in world.Casts)check(Math.Abs(Kinetic(wave)-10d/3)<0.001,"Each splitter branch must receive one third of the total.");
                check(split.OutputCount==1&&split.UsesLeft==2,"Three outputs consume one shared use.");

                world=create();amp=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);
                var turn=place(world,Key_HexTurretPP.Redirector,C(1,0),0);
                Receive(world,amp,0,2);Tick(world,0.1);
                check(turn.ReceivedCount==1&&world.Casts.Count==0,"Adjacent matching ports must hand off without penetrating a wall.");
                Tick(world,0.2);check(world.Casts.Count==1,"Adjacent handoff must defer the next output.");

                world=create();var merge=place(world,Key_HexTurretPP.Merger,C(0,0),0);
                Receive(world,merge,0,2);Receive(world,merge,0,3);
                check(merge.Collected==1&&merge.OutputCount==0&&merge.StoredEnergy==3,"A repeated port cannot impersonate another input.");
                Receive(world,merge,1,5);check(merge.OutputCount==1&&merge.LastOutputEnergy==8&&merge.UsesLeft==2,"Different ports must sum within the window.");
                Receive(world,merge,0,9);Tick(world,merge.Data.mergeWindow+0.1);
                check(merge.OutputCount==2&&merge.LastOutputEnergy==9,"A timed-out merger must emit its single input.");

                world=create();var reservoir=place(world,Key_HexTurretPP.Reservoir,C(0,0),0);
                Receive(world,reservoir,0,2);Receive(world,reservoir,0,3);
                check(reservoir.Collected==2&&reservoir.OutputCount==0&&reservoir.UsesLeft==3,"Collection count is separate from uses.");
                Receive(world,reservoir,0,4);
                check(reservoir.OutputCount==1&&reservoir.LastOutputEnergy==9&&reservoir.UsesLeft==2&&!reservoir.IsCooling(world.Time),"One reservoir burst consumes one durability, not its full lifetime.");
                world.Turrets.ResetCooldowns();Receive(world,reservoir,0,2);world.Turrets.ClearStorage();
                check(reservoir.StoredEnergy==0&&reservoir.Collected==0,"Storage reset must clear collection state.");

                var cannonData=clones[Key_HexTurretPP.LineCannon];
                cannonData.requiredEnergy=10;cannonData.outputEnergy=20;cannonData.receptionEfficiency=0.5f;
                cannonData.attackInterval=0.5f;cannonData.wave=Key_HexTurretWavePP.Pulse;
                world=create();var cannon=place(world,Key_HexTurretPP.LineCannon,C(0,0),0);
                Receive(world,cannon,0,6);Tick(world,0.01);
                check(cannon.StoredEnergy==3&&cannon.OutputCount==0&&cannon.UsesLeft==3,"Small inputs charge without firing or consuming a use.");
                Receive(world,cannon,0,18);Tick(world,0.02);Tick(world,0.1);
                check(cannon.StoredEnergy==0&&cannon.OutputCount==1&&cannon.LastOutputEnergy==20,"Threshold attack discards overflow, empties charge and emits fixed energy.");
                check(world.Casts.Count==1&&Math.Abs(Kinetic(world.Casts[0])-20)<0.001,"Actual output energy must match the cannon configuration.");
                Receive(world,cannon,0,100);Tick(world,0.2);
                check(cannon.OutputCount==1&&cannon.StoredEnergy==10,"Capped charge cannot bypass the attack interval.");
                Tick(world,0.61);Tick(world,0.7);Receive(world,cannon,0,100);Tick(world,1.21);Tick(world,1.3);
                check(cannon.OutputCount==3&&cannon.StoredEnergy==0&&cannon.IsBroken,"Each fixed shot empties storage and last shot completes before breaking.");
                Receive(world,cannon,0,100);check(cannon.StoredEnergy==0,"Broken tower rejects charging.");
                Tick(world,6.4);Tick(world,6.5);
                check(cannon.OutputCount==3&&cannon.StoredEnergy==0&&cannon.IsBroken,"Elapsed time cannot repair or refill a tower.");
                check(world.Turrets.Repair(cannon),"Broken cannon can be explicitly repaired.");
                Receive(world,cannon,0,100);Tick(world,6.6);Tick(world,6.7);
                check(cannon.OutputCount==4&&cannon.StoredEnergy==0&&cannon.LastOutputEnergy==20,"Repaired cannon starts empty and still emits fixed energy.");

                var blocked=new HashSet<HexCoordinate>{C(1,0)};
                var blockedTransfer=new HexWaveWorld(c=>!blocked.Contains(c),null,HexSpellSceneSetup.ResolveProfile,null,k=>clones[k],getShape);
                var blockedAmp=place(blockedTransfer,Key_HexTurretPP.Amplifier,C(0,0),0);
                Receive(blockedTransfer,blockedAmp,0,4);
                check(blockedAmp.UsesLeft==3&&blockedAmp.OutputCount==0&&blockedTransfer.Turrets.PendingOutputs==0,"Fully blocked transfer cannot consume durability or queue output.");
                world=new HexWaveWorld(c=>!blocked.Contains(c),null,HexSpellSceneSetup.ResolveProfile,null,k=>clones[k],getShape);
                cannon=place(world,Key_HexTurretPP.LineCannon,C(0,0),0);Receive(world,cannon,0,20);
                Tick(world,0.01);Tick(world,0.1);
                check(cannon.StoredEnergy==10&&cannon.UsesLeft==3&&cannon.OutputCount==0,"Blocked outlet must not consume charge or uses.");
                blocked.Clear();Tick(world,0.21);Tick(world,0.3);
                check(cannon.OutputCount==1&&cannon.StoredEnergy==0,"Unblocked cannon retries from its retained charge.");

                world=create();amp=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);
                cannon=place(world,Key_HexTurretPP.LineCannon,C(1,0),0);
                Receive(world,amp,0,2);Tick(world,0.1);
                check(cannon.StoredEnergy==10&&cannon.OutputCount==0,"Adjacent input must use the same cannon charge/efficiency rules.");
                Tick(world,0.11);Tick(world,0.2);
                check(cannon.LastOutputEnergy==20&&cannon.StoredEnergy==0,"Adjacent amplifier cannot scale the fixed cannon attack.");

                var pathShape=getShape(Key_HexTurretWavePP.TransferPath);
                for(int rotation=0;rotation<6;rotation++)foreach(int length in new[]{1,4,6})
                {
                    world=create();var axis=HexCoordinate.GetNeighborDirection(1).Rotate(rotation);
                    var expected=pathShape.ResolveCells(world,axis,rotation,length,C(0,0));
                    check(expected.Count==length,"Path length counts the outlet cell as one.");
                    Call(world,"TryEmitTurretWave",axis,rotation,4d,1f,pathShape,Settings,length);
                    var wave=world.Casts[0];var mask=new HashSet<HexCoordinate>(expected);
                    check(wave.CellCount==mask.Count,"Preview and physics must use the same path resolver.");
                    for(int i=0;i<wave.CellCount;i++)check(mask.Contains(wave.GetCoordinate(i)),"Path has escaped its authored direction.");
                    for(int step=0;step<100;step++)world.Step(0.01f);
                    check(!world.HasFault,"Path propagation must remain finite.");
                }
                blocked=new HashSet<HexCoordinate>{C(3,0)};
                world=new HexWaveWorld(c=>!blocked.Contains(c),null,HexSpellSceneSetup.ResolveProfile);
                var clipped=pathShape.ResolveCells(world,C(1,0),0,6);
                Call(world,"TryEmitTurretWave",C(1,0),0,4d,1f,pathShape,Settings,6);
                check(clipped.Count==2&&world.Casts[0].CellCount==2,"Wall must truncate the displayed and emitted path identically.");
                for(int step=0;step<150;step++)world.Step(0.01f);
                check(world.Height(C(4,0))==0&&world.Height(C(2,1))==0,"A path cannot pass the wall or spread sideways.");

                world=create();Call(world,"TryEmitTurretWave",C(1,0),0,4d,1f,pathShape,Settings,6);
                var pathWave=world.Casts[0];
                var pathFields=(IList)typeof(HexSpellWave).GetField("fields",Hidden).GetValue(pathWave);
                foreach(var field in pathFields){
                    var h=(float[])field.GetType().GetField("height").GetValue(field);
                    var v=(float[])field.GetType().GetField("velocity").GetValue(field);
                    Array.Clear(h,0,h.Length);Array.Clear(v,0,v.Length);
                    for(int i=0;i<pathWave.CellCount;i++)if(pathWave.GetCoordinate(i)==C(3,0))h[i]=0.2f;
                }
                var damping=(float[])typeof(HexSpellWave).GetField("damping",Hidden).GetValue(pathWave);
                foreach(float amount in damping)check(amount==0,"Path sides must not become an absorption band.");
                world.Step(0.01f);
                check(world.Height(C(2,0))>0&&world.Height(C(4,0))>0,"The path must retain bidirectional spring coupling, allowing returning waves.");

                // Reuse exactly the same physical wave instance before and after cooldown.
                var one=clones[Key_HexTurretPP.Amplifier];one.uses=1;one.captureSeconds=0.01f;
                world=create();amp=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);
                Call(world,"EmitTurretWave",C(-2,0),0,4d,1f,getShape(Key_HexTurretWavePP.Pulse),Settings);
                var old=world.Casts[0];Snapshot(old,C(-1,0),true);Tick(world,0.01);Tick(world,0.03);
                check(amp.ReceivedCount==1&&amp.IsCooling(world.Time),"A wave-front episode must trigger once.");
                Snapshot(old,C(-1,0),true);Tick(world,0.05);Tick(world,0.07);
                check(amp.ReceivedCount==1,"An ongoing oscillation must not trigger each frame.");
                Snapshot(old,C(-1,0),false);Tick(world,0.1);Tick(world,0.3);
                Snapshot(old,C(-1,0),true);Tick(world,1);
                check(amp.ReceivedCount==1&&amp.ReflectedCount>0,"Cooldown contacts must reflect without buffering.");
                Snapshot(old,C(-1,0),false);Tick(world,5.2);Tick(world,5.4);
                check(world.Turrets.Repair(amp),"Repair should preserve existing detection episode gates.");
                Snapshot(old,C(-1,0),true);Tick(world,5.5);Tick(world,5.52);
                check(amp.ReceivedCount==2,"The same old wave must be eligible after rearming and explicit repair.");
                world.ClearWaves();check(world.Casts.Count==0&&world.Turrets.PendingOutputs==0,"Clear waves must empty all output queues.");
            }
            finally{foreach(var clone in clones.Values)Object.DestroyImmediate(clone);foreach(var clone in legacyShapes.Values)Object.DestroyImmediate(clone);}
            return $"Legacy physics / turret verification passed: {checks} checks; ports/rotation, energy split/gain, final output, break/repair, adjacent handoff, merge/timeout, reservoir, fixed cannon charging, finite paths, demolition, old-wave reentry and reset.";
        }
    }
}
