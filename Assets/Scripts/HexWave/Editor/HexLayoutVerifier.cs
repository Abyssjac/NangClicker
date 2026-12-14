using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace NangClicker.HexWave.Editor
{
    public static class HexLayoutVerifier
    {
        private static Dictionary<TKey,T> Lookup<TKey,T>(Func<T,TKey> key) where T:ScriptableObject
        {
            var result=new Dictionary<TKey,T>();
            foreach(var id in AssetDatabase.FindAssets("t:"+typeof(T).Name))
            {
                var value=AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(id));
                if(value!=null)result[key(value)]=value;
            }
            return result;
        }
        [MenuItem("Tools/Hex Wave/Verify endgame layouts")]
        public static void Check()
        {
            var controller=UnityEngine.Object.FindFirstObjectByType<HexShowcaseController>();
            if(controller==null)throw new InvalidOperationException("Open S_SandBox_Endgame first.");
            foreach(var p in controller.layouts)Debug.Log(Verify(controller.GetComponent<HexWaveManager>(),p));
        }
        public static string Verify(HexWaveManager map,HexTurretLayoutPreset preset)
        {
            if(preset.entries.Count==0)return "PASS "+preset.displayName+" (empty field)";
            var tiles=new Dictionary<HexCoordinate,HexCellView>();
            foreach(var cell in map.CellsRoot.GetComponentsInChildren<HexCellView>())tiles.Add(cell.Coordinate,cell);
            var definitions=Lookup<Key_HexTurretPP,HexTurretProperty>(p=>p.EnumKey);
            var shapes=Lookup<Key_HexTurretWavePP,HexTurretWaveProperty>(p=>p.EnumKey);
            var builds=Lookup<Key_HexBuildablePP,HexBuildableProperty>(p=>p.EnumKey);
            var world=new HexWaveWorld(c=>tiles.TryGetValue(c,out var t)&&!t.IsWall,null,HexSpellSceneSetup.ResolveProfile,null,
                key=>definitions[key],key=>shapes[key]);
            object Invoke(string method,params object[] args)=>typeof(HexWaveWorld).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(world,args);
            var report=new StringBuilder(preset.displayName);
            foreach(var t in preset.entries)
            {
                if(!tiles.TryGetValue(t.cell,out var tile)||!tile.IsBuildableFloor||
                   !(bool)Invoke("PlaceStructure",t.cell,builds[t.buildable],t.direction))
                    throw new InvalidOperationException("Blocked or invalid tower at "+t.cell);
            }
            foreach(var t in world.Turrets.States.Values)
            {
                if(t.Data.kind==HexTurretKind.Cannon)continue;
                for(int i=0;i<t.Data.outputs.Length;i++)
                {
                    var axis=HexCoordinate.GetNeighborDirection(t.Data.outputs[i]).Rotate(t.Direction);
                    var c=t.OutputCell(i);
                    int remaining=t.Data.propagationLength;
                    while(remaining-->0&&!world.IsBlocked(c))c+=axis;
                    if(!world.Turrets.TryGet(c,out var target))continue;
                    bool accepts=false;
                    for(int j=0;j<target.Data.inputs.Length;j++)if(target.InputCell(j)==c+axis.Rotate(3))accepts=true;
                    if(!accepts)report.Append("\nUnused outlet ").Append(t.Cell).Append(" faces closed side of ").Append(c);
                }
            }
            for(int shot=0;shot<2;shot++)
            {
                if(!(bool)Invoke("TryEmitTurretWave",preset.activationCell,preset.activationRotation,10d,1f,shapes[Key_HexTurretWavePP.TransferPath],map.SimulationSettings,6))
                    throw new InvalidOperationException("Invalid pulse origin");
                for(int i=0;i<450;i++)world.Step(0.02f);
                if(world.HasFault)throw new InvalidOperationException(world.SimulationFault);
            }
            int failed=0;
            foreach(var t in world.Turrets.States.Values)
            {
                report.Append($"\n{t.Cell} {t.Data.displayName} in {t.ReceivedCount} out {t.OutputCount}");
                if(t.ReceivedCount==0||t.OutputCount==0)failed++;
            }
            if(failed>0)throw new InvalidOperationException("Unresponsive towers: "+failed+" "+report);
            return "PASS "+report;
        }
    }
}
