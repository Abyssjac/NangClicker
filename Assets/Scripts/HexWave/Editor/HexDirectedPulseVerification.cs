using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NangClicker.HexWave.Editor
{
    public static class HexDirectedPulseVerification
    {
        private static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private static object Call(object target,string method,params object[] args)=>target.GetType().GetMethod(method,Hidden).Invoke(target,args);
        private static HexCoordinate C(int a,int b)=>HexCoordinate.FromAxial(a,b);
        private static readonly HexWaveSettings Settings=new HexWaveSettings {mass=1,kOrigin=20,kNeighbor=35,cOrigin=8,cNeighbor=3,
            sleepHeight=0.0005f,sleepVelocity=0.0005f,sleepSteps=12,minimumSubsteps=1};
        private static void Until(HexWaveWorld world,double time) { if(time>world.Time+1e-8)world.Step((float)(time-world.Time)); }

        [MenuItem("Tools/Hex Wave/Verify Directed Pulses")]
        public static void Menu()=>Debug.Log(Run());
        public static string Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Run outside Play Mode.");
            int count=0;
            Action<bool,string> check=(ok,why)=>{if(!ok)throw new InvalidOperationException(why);count++;};
            string folder="Assets/A_Systems/HexTurretSystem/AllSOs/";
            var data=AssetDatabase.LoadAssetAtPath<HexTurretDatabase>(folder+"HexTurretSOs/HexTurretDB_main.asset");
            var waveDB=AssetDatabase.LoadAssetAtPath<HexTurretWaveDatabase>(folder+"HexTurretWaveSOs/HexTurretWaveDB_main.asset");
            var buildings=AssetDatabase.LoadAssetAtPath<HexBuildableDatabase>("Assets/A_Systems/HexBuildableSystem/AllSOs/HexBuildableSOs/HexBuildableDB_main.asset");
            var definitions=new Dictionary<Key_HexTurretPP,HexTurretProperty>();
            foreach(var value in data.Entries)definitions.Add(value.EnumKey,Object.Instantiate(value));
            var shape=Object.Instantiate(waveDB.GetByEnum(Key_HexTurretWavePP.TransferPath));
            check(shape.IsDirected&&shape.Validate(),"Production TransferPath must be a valid directed pulse.");
            var blocked=new HashSet<HexCoordinate>();
            Func<HexWaveWorld> create=()=>new HexWaveWorld(c=>c.DistanceTo(C(0,0))<=30&&!blocked.Contains(c),null,HexSpellSceneSetup.ResolveProfile,null,
                k=>definitions[k],k=>k==Key_HexTurretWavePP.TransferPath?shape:waveDB.GetByEnum(k));
            Func<HexWaveWorld,Key_HexTurretPP,HexCoordinate,int,HexTurretState> place=(w,key,cell,rotation)=>{
                var b=buildings.GetByEnum((Key_HexBuildablePP)Enum.Parse(typeof(Key_HexBuildablePP),key.ToString()));
                check((bool)Call(w,"PlaceStructure",cell,b,rotation),"Place "+key);w.Turrets.TryGet(cell,out var state);return state;};
            Action<HexWaveWorld,HexTurretState,double> receive=(w,s,e)=>Call(w.Turrets,"Receive",s,0,e,1f,Settings);
            try
            {
                definitions[Key_HexTurretPP.LineCannon].requiredEnergy=10000;
                var world=create();var source=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);
                var receiver=place(world,Key_HexTurretPP.LineCannon,C(7,0),0);
                var side=place(world,Key_HexTurretPP.LineCannon,C(3,1),0);
                receive(world,source,1);world.Step(0.05f);
                check(world.Casts.Count==0&&world.Directed.ActiveCount==1,"Directed output must not create a physical field.");
                var shot=world.Directed.Pulses[0];double energy=Math.Min(source.Data.energyGain,shape.maxOutputEnergy);
                check(Math.Abs(shot.Energy-energy)<0.00001,"Output energy gain/cap.");
                float expected=shape.maxPulseHeight*(float)Math.Sqrt(energy/shape.maxOutputEnergy);
                for(int i=0;i<6;i++)
                {
                    Until(world,shot.StartedAt+i*shape.secondsPerCell+shape.pulseDuration*0.5);
                    check(Math.Abs(world.Height(C(i+1,0))-expected)<0.0001,"Every cell must have the same peak despite high damping.");
                    check(Math.Abs(world.DamageHeight(C(i+1,0))-expected)<0.0001,"Released pulse height contributes authoritative damage.");
                }
                Until(world,shot.StartedAt+3);
                check(receiver.ReceivedCount==1&&Math.Abs(receiver.StoredEnergy-energy)<0.00001,"Terminal receiver gets exact energy once, including at maximum path length.");
                check(side.ReceivedCount==0,"A side inlet cannot steal energy from adjacent visual motion.");
                check(source.ReceivedCount==1&&source.OutputCount==1,"Pulse cannot reflect back to trigger its source.");
                check(world.Directed.ActiveCount==0&&world.Velocity(C(1,0))==0&&world.Height(C(6,0))==0,"Finished pulse has no residual height or velocity.");

                world=create();source=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);receive(world,source,double.MaxValue);world.Step(0.05f);
                check(!world.HasFault&&world.Directed.Pulses[0].Energy<=shape.maxOutputEnergy,"Cap must prevent gain overflow before multiplication.");
                check(world.Directed.Pulses[0].PeakHeight<=shape.maxPulseHeight,"Single-wave height is capped.");

                world=create();source=place(world,Key_HexTurretPP.Splitter,C(0,0),0);receive(world,source,shape.maxOutputEnergy*10);world.Step(0.05f);
                check(world.Directed.ActiveCount==3&&source.OutputCount==1,"Splitter launches three branches for one durability use.");
                double sum=0;foreach(var pulse in world.Directed.Pulses){sum+=pulse.Energy;check(Math.Abs(pulse.Energy-shape.maxOutputEnergy/3)<0.00001,"Split weights share capped total.");}
                check(Math.Abs(sum-shape.maxOutputEnergy)<0.00001,"Splitter cannot duplicate total energy.");

                for(int rotation=0;rotation<6;rotation++)foreach(int length in new[]{1,4,6})
                {
                    world=create();var axis=HexCoordinate.GetNeighborDirection(1).Rotate(rotation);
                    Call(world,"TryEmitTurretWave",axis,rotation,20d,1f,shape,Settings,length);
                    var path=shape.ResolveCells(world,axis,rotation,length);
                    check(path.Count==length&&world.Directed.Pulses[0].Path.Count==length,"Preview and directed path lengths match.");
                    for(int i=0;i<path.Count;i++)check(path[i]==world.Directed.Pulses[0].Path[i],"All rotated path cells match preview.");
                    world.Step(3);check(world.Directed.ActiveCount==0&&!world.HasFault,"Finite length finishes without sleeping/damping.");
                }

                world=create();source=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);receiver=place(world,Key_HexTurretPP.LineCannon,C(7,0),0);
                receive(world,source,1);world.Step(0.05f);world.Step(0.06f);blocked.Add(C(3,0));world.Step(2);
                check(receiver.ReceivedCount==0&&world.Height(C(4,0))==0&&source.ReceivedCount==1,"A new wall truncates the future path without reflection.");
                blocked.Clear();world.Step(1);check(world.Directed.ActiveCount==0&&receiver.ReceivedCount==0,"Removing wall cannot restart a completed pulse.");

                world=create();source=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);receiver=place(world,Key_HexTurretPP.LineCannon,C(4,0),3);
                receive(world,source,1);world.Step(0.05f);world.Step(2);check(receiver.ReceivedCount==0&&world.Directed.ActiveCount==0,"Wrong inlet direction blocks delivery.");
                world=create();source=place(world,Key_HexTurretPP.Amplifier,C(0,0),0);receiver=place(world,Key_HexTurretPP.LineCannon,C(1,0),0);
                receive(world,source,1);world.Step(0.05f);check(receiver.ReceivedCount==1&&world.Directed.ActiveCount==0,"Adjacent matching towers use the same capped handoff once.");

                world=create();Call(world,"TryEmitTurretWave",C(1,0),0,(double)shape.maxOutputEnergy,1f,shape,Settings,6);
                Call(world,"TryEmitTurretWave",C(1,0),0,(double)shape.maxOutputEnergy,1f,shape,Settings,6);world.Step(shape.pulseDuration*0.5f);
                check(Math.Abs(world.Height(C(1,0))-2*shape.maxPulseHeight)<0.0001,"Independent pulse contributions add; no global height clamp.");
                world.ClearWaves();check(world.Directed.ActiveCount==0&&world.Height(C(1,0))==0,"Clear waves removes controlled contributions.");
                Call(world,"TryEmitTurretWave",C(1,0),0,20d,1f,shape,Settings,6);world.Reset();
                check(world.Directed.ActiveCount==0,"Reset clears pulse state.");

                // Redirector changes the output axis without re-deriving charge from the motion speed.
                world=create();source=place(world,Key_HexTurretPP.Redirector,C(0,0),0);receive(world,source,25);world.Step(0.05f);
                check(world.Directed.ActiveCount==1&&Math.Abs(world.Directed.Pulses[0].Energy-25)<0.0001,"Redirector retains logical energy.");
                check(world.Directed.Pulses[0].Path[0]==source.OutputCell(0),"Redirector follows its configured outlet.");
                shape.pulseDuration*=2;world.Step(3);check(world.Directed.ActiveCount==0,"In-flight shot retains its snapshotted lifetime.");
            }
            finally {foreach(var value in definitions.Values)Object.DestroyImmediate(value);Object.DestroyImmediate(shape);}
            return $"Directed pulse verification passed: {count} checks; cap, constant energy, six rotations, single delivery, side inlets, dynamic walls, splitter, redirector, damage, overlap and cleanup.";
        }
    }
}
