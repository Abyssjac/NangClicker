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
            check(towers!=null&&towers.Entries.Count==8,"Eight turret definitions must be registered.");
            check(shapes!=null&&shapes.Entries.Count==4,"Four output shapes must be registered.");
            var clones=new Dictionary<Key_HexTurretPP,HexTurretProperty>();
            foreach(var data in towers.Entries){check(data.Validate(out _),data.name+" must validate.");clones.Add(data.EnumKey,Object.Instantiate(data));}
            foreach(var data in shapes.Entries)check(data.Validate(),data.name+" must validate.");
            Func<HexWaveWorld> create=()=>new HexWaveWorld(_=>true,null,HexSpellSceneSetup.ResolveProfile,null,k=>clones[k],shapes.GetByEnum);
            Func<HexWaveWorld,Key_HexTurretPP,HexCoordinate,int,HexTurretState> place=(w,k,c,d)=>{
                var b=buildings.GetByEnum((Key_HexBuildablePP)Enum.Parse(typeof(Key_HexBuildablePP),k.ToString()));
                check((bool)Call(w,"PlaceStructure",c,b,d),"Tower placement failed: "+k);
                w.Turrets.TryGet(c,out var state);return state;
            };
            try{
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
                Tick(world,5.2);check(!amp.IsCooling(world.Time)&&amp.UsesLeft==3,"Cooldown must restore shared uses.");
                Receive(world,amp,0,1);int active=world.Casts.Count;
                world.LowerTerrain(C(0,0));check(world.Turrets.PendingOutputs==0&&!world.Turrets.TryGet(C(0,0),out _),"Demolition must cancel only buffered output.");
                check(world.Casts.Count==active,"Demolition must retain already emitted waves.");

                world=create();var split=place(world,Key_HexTurretPP.Splitter,C(0,0),0);
                Receive(world,split,0,10);Tick(world,0.1);
                double output=0;foreach(var wave in world.Casts)output+=Kinetic(wave);
                check(world.Casts.Count==2&&Math.Abs(output-10)<0.001,"Splitter must divide rather than duplicate energy.");
                check(split.OutputCount==1&&split.UsesLeft==2,"Two outputs consume one shared use.");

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
                check(reservoir.OutputCount==1&&reservoir.LastOutputEnergy==9&&reservoir.IsCooling(world.Time),"Reservoir must burst and cool after the third input.");
                world.Turrets.ResetCooldowns();Receive(world,reservoir,0,2);world.Turrets.ClearStorage();
                check(reservoir.StoredEnergy==0&&reservoir.Collected==0,"Storage reset must clear collection state.");

                world=create();var cannon=place(world,Key_HexTurretPP.LineCannon,C(0,0),0);
                Receive(world,cannon,0,1);double weak=cannon.LastOutputEnergy;Receive(world,cannon,0,2);
                check(cannon.LastOutputEnergy==2*weak,"Stronger input must increase cannon output.");

                // Reuse exactly the same physical wave instance before and after cooldown.
                var one=clones[Key_HexTurretPP.Amplifier];one.uses=1;one.captureSeconds=0.01f;
                world=create();amp=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);
                Call(world,"EmitTurretWave",C(-2,0),0,4d,1f,shapes.GetByEnum(Key_HexTurretWavePP.Pulse),Settings);
                var old=world.Casts[0];Snapshot(old,C(-1,0),true);Tick(world,0.01);Tick(world,0.03);
                check(amp.ReceivedCount==1&&amp.IsCooling(world.Time),"A wave-front episode must trigger once.");
                Snapshot(old,C(-1,0),true);Tick(world,0.05);Tick(world,0.07);
                check(amp.ReceivedCount==1,"An ongoing oscillation must not trigger each frame.");
                Snapshot(old,C(-1,0),false);Tick(world,0.1);Tick(world,0.3);
                Snapshot(old,C(-1,0),true);Tick(world,1);
                check(amp.ReceivedCount==1&&amp.ReflectedCount>0,"Cooldown contacts must reflect without buffering.");
                Snapshot(old,C(-1,0),false);Tick(world,5.2);Tick(world,5.4);
                Snapshot(old,C(-1,0),true);Tick(world,5.5);Tick(world,5.52);
                check(amp.ReceivedCount==2,"The same old wave must be eligible after rearming and cooldown.");
                world.ClearWaves();check(world.Casts.Count==0&&world.Turrets.PendingOutputs==0,"Clear waves must empty all output queues.");
            }
            finally{foreach(var clone in clones.Values)Object.DestroyImmediate(clone);}
            return $"Turret verification passed: {checks} checks; ports/rotation, energy split/gain, final output, cooldown, adjacent handoff, merge/timeout, reservoir, demolition, old-wave reentry and reset.";
        }
    }
}
