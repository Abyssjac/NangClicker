using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NangClicker.HexWave.Editor
{
    public static class HexExpansionVerification
    {
        private static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        private static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Hidden).Invoke(o,args);
        private static HexCoordinate C(int a,int b)=>HexCoordinate.FromAxial(a,b);
        [MenuItem("Tools/Hex Wave/Verify Expansion Components")]
        public static void Menu()=>Debug.Log(Run());
        public static string Run()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Run outside Play Mode.");
            int count=0;Action<bool,string> check=(ok,why)=>{if(!ok)throw new InvalidOperationException(why);count++;};
            var db=AssetDatabase.LoadAssetAtPath<HexTurretDatabase>("Assets/A_Systems/HexTurretSystem/AllSOs/HexTurretSOs/HexTurretDB_main.asset");
            var buildings=AssetDatabase.LoadAssetAtPath<HexBuildableDatabase>("Assets/A_Systems/HexBuildableSystem/AllSOs/HexBuildableSOs/HexBuildableDB_main.asset");
            var shapes=AssetDatabase.LoadAssetAtPath<HexTurretWaveDatabase>("Assets/A_Systems/HexTurretSystem/AllSOs/HexTurretWaveSOs/HexTurretWaveDB_main.asset");
            var defs=new Dictionary<Key_HexTurretPP,HexTurretProperty>();
            foreach(var d in db.Entries){check(d.Validate(out _),d.name);defs.Add(d.EnumKey,Object.Instantiate(d));}
            var settings=new HexWaveSettings{mass=1,kOrigin=20,kNeighbor=35,cOrigin=2,cNeighbor=1,sleepHeight=0.001f,sleepVelocity=0.001f,sleepSteps=5,minimumSubsteps=1};
            var walls=new HashSet<HexCoordinate>();
            Func<HexWaveWorld> create=()=>new HexWaveWorld(c=>c.DistanceTo(C(0,0))<30&&!walls.Contains(c),null,HexSpellSceneSetup.ResolveProfile,null,k=>defs[k],k=>shapes.GetByEnum(k));
            Func<HexWaveWorld,Key_HexBuildablePP,HexCoordinate,int,HexTurretState> place=(w,key,cell,d)=>
            {check((bool)Call(w,"PlaceStructure",cell,buildings.GetByEnum(key),d),"Place "+key);check(w.Turrets.TryGet(cell,out var state),"State exists");return state;};
            Action<HexWaveWorld,HexTurretState,double> receive=(w,s,e)=>Call(w.Turrets,"Receive",s,0,e,1f,settings);
            try
            {
                for(int rotation=0;rotation<6;rotation++)
                {
                    var w=create();var splitter=place(w,Key_HexBuildablePP.OmniSplitter,C(0,0),rotation);
                    check(splitter.Data.inputs.Length==1&&splitter.Data.outputs.Length==5,"One in / five out");
                    receive(w,splitter,25);w.Step(0.06f);
                    check(w.Directed.ActiveCount==5&&splitter.OutputCount==1&&splitter.UsesLeft==splitter.Data.uses-1,"Five branches, one durability");
                    double total=0;foreach(var pulse in w.Directed.Pulses){total+=pulse.Energy;check(Math.Abs(pulse.Energy-5)<0.0001,"Equal energy share");}
                    check(Math.Abs(total-25)<0.0001,"No energy replication");
                    var rotor=place(w,Key_HexBuildablePP.RotaryRouter,C(-10,0),rotation);
                    check(rotor.Data.inputs.Length==5&&rotor.Data.outputs.Length==1,"Five in / one out");
                    receive(w,rotor,2);receive(w,rotor,10);w.Step(0.06f);
                    check(rotor.Routing&&rotor.Direction==rotation&&rotor.ReceivedCount==1&&rotor.LastInputEnergy==10,"Strongest simultaneous input, frozen output direction");
                    receive(w,rotor,999);check(rotor.ReceivedCount==1,"No queue while routing");
                    w.Step(3);check(!rotor.Routing&&rotor.Direction==(rotation+1)%6,"One clockwise turn after segment finishes");
                    w.Step(1);check(rotor.Direction==(rotation+1)%6,"No repeated turn from ended shot");
                }
                var world=create();var r=place(world,Key_HexBuildablePP.RotaryRouter,C(0,0),0);
                receive(world,r,3);world.Step(0.001f);check(r.Routing&&world.Turrets.PendingOutputs==1,"Queued shot is busy");
                world.ClearWaves(true);check(!r.Routing&&r.Direction==1&&world.Turrets.PendingOutputs==0,"Clear pending unlocks and rotates once");
                receive(world,r,3);world.Step(0.1f);world.ClearWaves(true);check(!r.Routing&&r.Direction==2,"Clear active segment completes once");
                world.ClearWaves(true);check(r.Direction==2,"Repeated clear cannot rotate twice");
                world=create();r=place(world,Key_HexBuildablePP.RotaryRouter,C(0,0),0);
                defs[Key_HexTurretPP.LineCannon].requiredEnergy=10000;
                var cannon=place(world,Key_HexBuildablePP.LineCannon,C(1,0),0);
                receive(world,r,8);world.Step(0.1f);world.Step(0.1f);
                check(r.Direction==1&&!r.Routing&&cannon.StoredEnergy>0,"Adjacent receiver terminates route immediately");
                world=create();r=place(world,Key_HexBuildablePP.RotaryRouter,C(0,0),0);
                receive(world,r,3);world.Step(0.1f);world.Step(0.1f);walls.Add(C(2,0));world.Step(2);
                check(r.Direction==1&&!r.Routing,"New wall truncates shot and finishes rotation");walls.Clear();
                world=create();r=place(world,Key_HexBuildablePP.RotaryRouter,C(0,0),0);receive(world,r,3);world.Step(0.1f);world.Step(0.1f);
                Call(world.Turrets,"Remove",r.Cell);world.Step(2);check(r.Direction==0,"Deleted source ignores stale callback");
                var obj=new GameObject("Layout serialization probe");
                try
                {
                    var layout=obj.AddComponent<HexInitialTurretLayout>();layout.SetEntry(new HexInitialTurret{cell=C(2,0),buildable=Key_HexBuildablePP.RotaryRouter,direction=7});
                    layout.SetEntry(new HexInitialTurret{cell=C(2,0),buildable=Key_HexBuildablePP.OmniSplitter,direction=2});
                    check(layout.Entries.Count==1&&layout.Entries[0].direction==2,"Authoring replaces one coordinate");
                    string saved=JsonUtility.ToJson(layout);layout.RemoveEntry(C(2,0));JsonUtility.FromJsonOverwrite(saved,layout);
                    check(layout.Entries.Count==1&&layout.Entries[0].buildable==Key_HexBuildablePP.OmniSplitter,"Initial layout survives serialization");
                }
                finally{Object.DestroyImmediate(obj);}
            }
            finally{foreach(var value in defs.Values)Object.DestroyImmediate(value);}
            return "Expansion verification passed: "+count+" checks.";
        }
    }
}
