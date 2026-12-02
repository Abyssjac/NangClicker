using System;
using System.Collections.Generic;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    [Serializable] public struct HexSandboxPlacement
    {
        public Key_HexBuildablePP buildable;
        public HexCoordinate cell;
        public int direction;
    }
    [Serializable] public struct HexSandboxSource
    {
        public string name;
        public HexCoordinate cell;
        public int direction;
    }

    [DefaultExecutionOrder(-40),DisallowMultipleComponent,RequireComponent(typeof(HexWaveManager))]
    public sealed class HexSandboxController : MonoBehaviour
    {
        [SerializeField] private HexSandboxPlacement[] preset=Array.Empty<HexSandboxPlacement>();
        [SerializeField] private HexSandboxSource[] sources=Array.Empty<HexSandboxSource>();
        private static HexSandboxController active;
        private HexWaveManager map;
        private HexBuildManager build;
        private HexEnemyManager enemies;
        private HexBuildableDatabase buildings;
        private HexSandboxTarget[] targets=Array.Empty<HexSandboxTarget>();
        private struct TargetPreset { public string name;public HexCoordinate[] route;public bool moving; }
        private readonly List<TargetPreset> targetPresets=new List<TargetPreset>();
        private Rect window;
        private bool visible=true,ownsPause;
        private int page,source;
        private float inputEnergy=4;
        private Vector2 scroll;
        private string message;
        private HexCoordinate inspected;
        public HexSandboxPlacement[] Preset=>preset;

        public void Configure(HexSandboxPlacement[] placements,HexSandboxSource[] inputs)
        {preset=placements;sources=inputs;}

        private void Awake()
        {
            active=this;map=GetComponent<HexWaveManager>();build=GetComponent<HexBuildManager>();enemies=GetComponent<HexEnemyManager>();
            window=new Rect(Screen.width-330,18,312,Mathf.Max(300,Screen.height-36));
            if(enemies!=null)enemies.SimulationPaused=true;
        }

        private void Start()
        {
            buildings=PropertyDatabaseManager.Instance.GetDatabase<HexBuildableDatabase>();
            targets=FindObjectsByType<HexSandboxTarget>(FindObjectsSortMode.None);
            foreach(var target in targets)targetPresets.Add(new TargetPreset{name=target.name,route=target.Route,moving=target.Moving});
            ApplyPreset();
        }

        public static bool IsPointerOverUI(Vector2 position)=>active!=null&&active.visible&&
            active.window.Contains(new Vector2(position.x,Screen.height-position.y));

        public static bool IsTargetOccupied(HexCoordinate cell)
        {
            if(active==null)return false;
            foreach(var target in active.targets)if(target!=null&&target.Cell==cell)return true;
            return false;
        }

        private void Update()
        {
            if(Input.GetKeyDown(KeyCode.F1))visible=!visible;
            if(map.World!=null&&map.World.HasFault){Pause(true);message=map.World.SimulationFault;}
            if(IsPointerOverUI(Input.mousePosition)||Camera.main==null)return;
            if(map.TryRaycastCell(Camera.main.ScreenPointToRay(Input.mousePosition),out var tile,out _))
                inspected=tile.Coordinate;
        }

        public void ApplyPreset()
        {
            if(buildings==null)return;
            int built=0;
            foreach(var placement in preset)
            {
                var data=buildings.GetByEnum(placement.buildable);
                if(map.PlaceStructure(placement.cell,data,placement.direction))built++;
            }
            message=$"Preset: {built}/{preset.Length} placed";
        }

        public void ResetStatistics(){foreach(var target in targets)if(target!=null)target.ResetTarget(false);}
        public void ResetCooldowns()
        {
            GetComponent<SpellManager>().ResetCooldowns();
            map.World.Turrets.ResetCooldowns();
        }

        public void ResetExperiment()
        {
            GetComponent<SpellManager>().CancelCurrent();
            build.ClearPlacedStructures();
            map.ResetSimulation();
            if(enemies!=null)enemies.ResetEnemySimulation();
            ClearTargets();
            foreach(var target in targetPresets)CreateTarget(target.name,target.route,target.moving);
            ApplyPreset();
        }

        public bool AddTarget(HexCoordinate cell)
        {
            if(!map.TryGetCellIndex(cell,out int index)||map.GetCellView(index).IsWall||map.World.IsBlocked(cell))
            {message="Targets need an open floor tile.";return false;}
            CreateTarget("Training slime "+cell,new[]{cell},false);
            return true;
        }

        private void CreateTarget(string name,HexCoordinate[] route,bool moving)
        {
            var go=new GameObject(name,typeof(HexSandboxTarget));
            var target=go.GetComponent<HexSandboxTarget>();target.Configure(map,route,moving);
            go.transform.position=map.GetSimulationSurface(route[0]);
            var list=new List<HexSandboxTarget>(targets){target};targets=list.ToArray();
        }

        public void ClearTargets()
        {
            foreach(var target in targets)if(target!=null){target.gameObject.SetActive(false);Destroy(target.gameObject);}
            targets=Array.Empty<HexSandboxTarget>();
        }

        private void RemoveTarget(HexSandboxTarget target)
        {
            target.gameObject.SetActive(false);Destroy(target.gameObject);
            var list=new List<HexSandboxTarget>(targets);list.Remove(target);targets=list.ToArray();
        }

        public void Pause(bool value)
        {
            if(value){ownsPause=true;Time.timeScale=0;}
            else if(ownsPause){ownsPause=false;Time.timeScale=1;}
        }

        public void StepOnce()
        {
            Pause(true);
            float dt=Time.fixedDeltaTime;
            map.AdvanceSimulation(dt);
            if(enemies!=null&&!enemies.SimulationPaused)enemies.AdvanceSimulation(dt);
            for(int i=0;i<map.CellCount;i++)
                map.GetCellView(i).ApplyHeight(map.GetCurrentHeight(i)+map.GetTerrainHeight(map.GetCellView(i).Coordinate));
            Physics.SyncTransforms();
            foreach(var target in targets)if(target!=null)target.Tick(dt);
        }

        public void EmitTestPulse(int index,float energy)
        {
            if(index<0||index>=sources.Length)return;
            var item=sources[index];
            map.World.EmitTurretWave(item.cell,item.direction,energy,1,map.GetTurretWave(Key_HexTurretWavePP.Pulse),map.SimulationSettings);
            message=$"Injected {energy:0.0} energy at {item.name}";
        }

        private void OnGUI()
        {
            if(!visible)return;
            window.x=Mathf.Clamp(window.x,0,Mathf.Max(0,Screen.width-window.width));
            window.height=Mathf.Max(300,Screen.height-36);
            window=GUILayout.Window(GetInstanceID(),window,DrawWindow,"SANDBOX  ·  F1");
        }

        private void DrawWindow(int id)
        {
            page=GUILayout.Toolbar(page,new[]{"Tools","Turret","Targets"});
            scroll=GUILayout.BeginScrollView(scroll);
            if(page==0)DrawTools();
            else if(page==1)DrawTurret();
            else DrawTargets();
            GUILayout.Space(10);
            GUILayout.Label(message??"");
            GUILayout.Label($"Waves {map.ActiveWaveCount}  ·  Towers {map.World?.Turrets.States.Count??0}\nPhysical time {map.World?.Time:0.00}s");
            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0,0,window.width,18));
        }

        private void DrawTools()
        {
            GUILayout.Label("INJECT A PHYSICAL WAVE");
            var names=new string[sources.Length];
            for(int i=0;i<names.Length;i++)names[i]=sources[i].name;
            if(names.Length>0)source=GUILayout.SelectionGrid(source,names,2);
            inputEnergy=GUILayout.HorizontalSlider(inputEnergy,0.25f,32);
            if(GUILayout.Button($"Inject · {inputEnergy:0.00} energy",GUILayout.Height(30)))EmitTestPulse(source,inputEnergy);
            GUILayout.Space(8);
            if(GUILayout.Button("Reset damage statistics"))ResetStatistics();
            if(GUILayout.Button("Reset spell + turret cooldowns"))ResetCooldowns();
            if(GUILayout.Button("Clear turret storage"))map.World.Turrets.ClearStorage();
            if(GUILayout.Button("Clear physical waves")){GetComponent<SpellManager>().CancelCurrent();map.ClearWaves();}
            if(GUILayout.Button("Restore the demonstration layout"))ResetExperiment();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(Time.timeScale==0?"Resume":"Pause"))Pause(Time.timeScale!=0);
            if(GUILayout.Button("Step 0.02s"))StepOnce();
            GUILayout.EndHorizontal();
            if(enemies!=null){
                bool run=GUILayout.Toggle(!enemies.SimulationPaused,"Run normal enemy waves");
                enemies.SimulationPaused=!run;
            }
            GUILayout.Label("TAB · spell / construction\n1–9 · select    E · rotate\nHold LMB · chant; release to commit\nHold RMB · demolish a tower\nHover a tower, then open the Turret tab.");
        }

        private void DrawTurret()
        {
            if(map.World==null||!map.World.Turrets.TryGet(inspected,out var state))
            {GUILayout.Label("Hover a turret to inspect its live state.");return;}
            GUILayout.Label(state.Data.displayName+"  "+state.Cell);
            GUILayout.Label($"Uses {state.UsesLeft}/{state.Data.uses}\nCooldown {Math.Max(0,state.CooldownUntil-map.World.Time):0.00}s\nCollected {state.Collected}\nStored energy {state.StoredEnergy:0.###}");
            GUILayout.Label($"Received {state.ReceivedCount}\nOutputs {state.OutputCount}\nBlocked contacts {state.ReflectedCount}\nLast input {state.LastInputEnergy:0.###}\nLast output {state.LastOutputEnergy:0.###}");
            for(int i=0;i<state.Data.inputs.Length;i++)GUILayout.Label("IN  "+state.InputCell(i));
            for(int i=0;i<state.Data.outputs.Length;i++)GUILayout.Label("OUT "+state.OutputCell(i));
        }

        private void DrawTargets()
        {
            GUILayout.Label("Hover a floor tile, then add a target here.");
            if(GUILayout.Button("Add target at "+inspected))AddTarget(inspected);
            if(GUILayout.Button("Remove all training targets"))ClearTargets();
            GUILayout.Space(8);
            foreach(var target in targets)
            {
                if(target==null)continue;
                GUILayout.Label(target.name+"  "+target.Cell);
                var stats=target.Statistics;
                GUILayout.Label($"∞ HP   ·   {stats.totalDamage} damage\nMax hit {stats.highestHit}   ·   {stats.hurtCount} hits\nAverage {target.AverageDps:0.00} DPS");
                target.Moving=GUILayout.Toggle(target.Moving,"Moving target");
                if(GUILayout.Button("Reset this target's damage"))target.ResetTarget(false);
                if(GUILayout.Button("Remove this target")){RemoveTarget(target);break;}
                GUILayout.Space(8);
            }
        }

        private void OnDestroy()
        {
            if(ownsPause)Time.timeScale=1;
            if(active==this)active=null;
        }
    }
}

