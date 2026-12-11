using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace NangClicker.HexWave.Editor
{
    public static class HexSandboxVerification
    {
        private static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        private static HexCoordinate C(int a,int b)=>HexCoordinate.FromAxial(a,b);
        private static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,Hidden).Invoke(obj,args);
        private static void SetUses(HexTurretState state,int uses)=>typeof(HexTurretState).GetProperty("UsesLeft").GetSetMethod(true).Invoke(state,new object[]{uses});

        [MenuItem("Tools/Hex Wave/Verify Manual Sandbox (Play Mode)")]
        public static void Menu()=>Debug.Log(RunPlayMode());
        public static string RunPlayMode()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Run in S_SandBox Play Mode.");
            var ui=UnityEngine.Object.FindFirstObjectByType<HexSandboxController>();
            if(ui==null||ui.gameObject.scene.name!="S_SandBox")throw new InvalidOperationException("Wrong scene.");
            var map=ui.GetComponent<HexWaveManager>();var enemies=ui.GetComponent<HexEnemyManager>();
            var money=ui.GetComponent<HexEconomyManager>();
            int checks=0;Action<bool,string> check=(ok,why)=>{if(!ok)throw new InvalidOperationException(why);checks++;};
            Time.timeScale=0;
            ui.RemoveAllTowers();ui.ResetAllWaves();ui.ClearEnemies();
            check(enemies.IsManualSandbox&&enemies.NavigationReady,"Sandbox must initialize without a core or portal.");
            check(UnityEngine.Object.FindObjectsByType<HexEnemyPortal>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length==0,"Sandbox has no gate objects.");
            check(UnityEngine.Object.FindObjectsByType<HexGameUIController>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length==0,"Sandbox has no goal/failure controller.");
            check(ui.SelectCell(C(4,0)),"Select open floor.");
            var selected=ui.SelectedCell;ui.SetVisible(false);ui.SetVisible(true);
            check(ui.SelectedCell==selected,"F1 preserves the locked spawn coordinate.");
            for(int i=0;i<map.CellCount;i++)if(map.GetCellView(i).IsWall){check(!ui.SelectCell(map.GetCellView(i).Coordinate)&&ui.SelectedCell==selected,"Wall click cannot replace a valid selection.");break;}
            check(ui.SpawnSelected(Key_HexEnemyPP.Swift,false,false),"Spawn static vulnerable Goblin.");
            check(ui.SpawnSelected(Key_HexEnemyPP.Moss,true,true),"Spawn moving invincible Slime at the same locked cell.");
            check(ui.SelectCell(C(5,0))&&ui.SpawnSelected(Key_HexEnemyPP.Granite,false,true),"Spawn Book with instance options.");
            var before=enemies.GetSandboxEnemies();
            for(int i=0;i<25;i++){map.AdvanceSimulation(0.02f);enemies.AdvanceSimulation(0.02f);}
            var moved=enemies.GetSandboxEnemies();
            check(Vector3.Distance(before[0].Position,moved[0].Position)<0.001f,"Static enemy cannot wander.");
            check(Vector3.Distance(before[1].Position,moved[1].Position)>0.01f,"Moving enemy wanders without 000 routing.");
            var db=JackyUtility.PropertyDatabaseManager.Instance.GetDatabase<HexEnemyDatabase>();
            check(!db.GetByEnum(Key_HexEnemyPP.Moss).infiniteHealth,"Per-instance invincibility cannot mutate the SO.");

            var shape=map.GetTurretWave(Key_HexTurretWavePP.TransferPath);
            Call(map.World,"TryEmitTurretWave",C(4,0),0,100d,1f,shape,map.SimulationSettings,6);map.AdvanceSimulation(0.2f);
            long funds=money.Wallet.Balance;enemies.ApplyHurtStepNow();var hurt=enemies.GetSandboxEnemies();
            check(hurt[0].Health<before[0].Health&&hurt[0].Damage>0,"Vulnerable enemy loses health and records damage.");
            check(hurt[1].Health==before[1].Health&&hurt[1].Damage>0,"Invincible enemy records damage without losing health.");
            enemies.ApplyHurtStepNow();check(enemies.SandboxEnemyCount==2&&money.Wallet.Balance==funds+db.GetByEnum(Key_HexEnemyPP.Swift).currencyReward,"Manual enemy death awards exactly once.");
            enemies.ResetSandboxDamage();foreach(var enemy in enemies.GetSandboxEnemies())check(enemy.Damage==0,"Reset damage only clears counters.");
            ui.ResetAllWaves();
            var builds=JackyUtility.PropertyDatabaseManager.Instance.GetDatabase<HexBuildableDatabase>();
            check(map.PlaceStructure(C(7,0),builds.GetByEnum(Key_HexBuildablePP.Attractor),0),"Place gravity tower.");
            ui.SelectCell(C(5,-1));ui.SpawnSelected(Key_HexEnemyPP.Swift,false,true);
            map.World.Turrets.TryGet(C(7,0),out var well);Call(map.World.Turrets,"Receive",well,0,100d,1f,map.SimulationSettings);
            map.AdvanceSimulation(0.05f);map.AdvanceSimulation(0.05f);
            var start=enemies.GetSandboxEnemies()[2].Position;enemies.AdvanceSimulation(0.4f);
            check(Vector3.Distance(start,enemies.GetSandboxEnemies()[2].Position)>0.1f,"Static setting still permits attraction takeover.");

            check(map.PlaceStructure(C(-8,0),builds.GetByEnum(Key_HexBuildablePP.LineCannon),0),"Place cannon.");
            map.World.Turrets.TryGet(C(-8,0),out var cannon);SetUses(cannon,1);Call(map.World.Turrets,"Receive",cannon,0,12d,1f,map.SimulationSettings);
            long balance=money.Wallet.Balance;ui.RepairAllTowers();
            check(cannon.UsesLeft==cannon.Data.uses&&cannon.StoredEnergy==12&&money.Wallet.Balance==balance,"Repair all restores partial durability and preserves charge for free.");
            Call(map.World,"TryEmitTurretWave",C(-3,0),0,4d,1f,map.GetTurretWave(Key_HexTurretWavePP.Pulse),map.SimulationSettings,6);
            ui.ResetAllWaves();check(map.ActiveWaveCount==0&&cannon.StoredEnergy==12&&cannon.UsesLeft==cannon.Data.uses,"Clear waves cannot drain tower storage.");
            check(map.PlaceStructure(C(-6,0),builds.GetByEnum(Key_HexBuildablePP.AbsorbWall),0),"Place ordinary build wall.");
            int cells=map.CellCount;Call(map.World,"TryEmitTurretWave",C(-3,0),0,4d,1f,map.GetTurretWave(Key_HexTurretWavePP.Pulse),map.SimulationSettings,6);
            ui.RemoveAllTowers();check(map.World.RuntimeStructureCount==0&&map.World.Turrets.States.Count==0&&map.CellCount==cells,"Remove all clears towers/build walls without deleting the map.");
            check(map.World.Attraction.Fields.Count==0&&map.ActiveWaveCount>0&&money.Wallet.Balance==balance,"Demolition ends attraction, preserves emitted waves and has no refund.");
            ui.ResetAllWaves();ui.ClearEnemies();check(enemies.SandboxEnemyCount==0&&money.Wallet.Balance==balance,"Clear enemies is a despawn, not a kill reward.");
            check(map.CanRaiseTerrainAt(C(0,0)),"Former core tile no longer has goal protection.");
            check(enemies.SpawnSandboxEnemy(Key_HexEnemyPP.Swift,C(0,0),false,true),"An enemy may exist at 000 without arrival logic.");
            enemies.AdvanceSimulation(0.2f);check(enemies.SandboxEnemyCount==1&&enemies.TotalReachedCount==0,"No core arrival, base damage or disappearance in manual mode.");
            ui.ClearEnemies();ui.SelectCell(C(4,0));
            return $"Manual sandbox verification passed: {checks} checks; selection, no-goal mode, instance options, movement, damage/rewards, attraction, maintenance isolation and cleanup.";
        }
    }
}
