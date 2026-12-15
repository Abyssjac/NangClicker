using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using JackyUtility;
using K = NangClicker.HexWave.Key_HexBuildablePP;

namespace NangClicker.HexWave
{
    // Tour, campaign and free builds share one map, clock and simulation.
    [DefaultExecutionOrder(80)]
    public sealed partial class EclipseRun : MonoBehaviour
    {
        public static readonly HexCoordinate[] Gates = { C(-9,9), C(0,9), C(9,0) };
        public static bool Road(HexCoordinate c)
        {
            foreach(var gate in Gates)
                if(c.DistanceTo(gate)+c.DistanceTo(default)==9)return true;
            return false;
        }
        static HexCoordinate C(int x,int y)=>HexCoordinate.FromAxial(x,y);
        public static void Frame(HexWaveManager map,Camera cam)
        {
            var center=map.CellsRoot.TransformPoint(new Vector3(0,HexColumnMeshBuilder.TopDatum,2.54f));
            cam.transform.rotation=Quaternion.Euler(57,0,0);
            cam.transform.position=center-cam.transform.forward*38;
            cam.orthographicSize=Mathf.Max(11.2f,14.7f/cam.aspect);
        }

        static readonly K[] Keys={K.LineCannon,K.FanCannon,K.RingCannon,K.Amplifier,K.Splitter,K.Redirector};
        static readonly int[] Cost={30,35,40,20,10,10};
        public int Price(int slot)=>vale && slot==3 ? 100 : Cost[slot];
        static readonly string[] Modes={"Campaign","Trident","Twin Halo","Starfall","Overload"};
        static readonly string[] Titles={"Lance","Fan","Nova","Amp","Prism","Bend"};
        static readonly string[] Tips={
            "A narrow wave. Aim down a road.",
            "A widening wave across several lanes.",
            "A shock ring around the next tile.",
            "Pulses forward. Feed a cannon from behind.",
            "Feed from behind to split into three beams.",
            "Turns an incoming beam 60 degrees left."
        };

        public enum Stage { Plan, Battle, Won, Lost }
        public Stage Phase {get;private set;}
        public int Wave {get;private set;}
        public bool Ready {get;private set;}
        public int Mode {get;private set;}
        public int Shots {get;private set;}
        public int Relays {get;private set;}
        public float Elapsed {get;private set;}
        public long Gold=>wallet.Available;
        HexWaveManager map;
        HexEnemyManager enemies;
        HexWallet wallet;
        Camera cam;
        EclipseArt art;
        EclipseSound sound;
        HexBuildableProperty[] catalog=new HexBuildableProperty[Keys.Length];
        readonly Dictionary<HexCoordinate,(int slot,int dir)> pieces=new();
        readonly Stack<Dictionary<HexCoordinate,(int slot,int dir)>> undo=new();
        readonly Dictionary<HexTurretState,int> counters=new();
        bool endless,paused,fast,menu;
        int selected, facing, lastHp, budget;
        float tick, cooldown, test, noticeEnd;
        readonly long[] trialDamage=new long[3], priorDamage=new long[3];
        bool hasResult, hasPrior;
        float sampleDelay;
        readonly List<HexEnemyManager.EclipseGroup> forecast=new();
        int rite;
        float Period=>Wave>=4&&rite==0?1.9f:2.35f;
        float SpellDelay=>rite==2?4:8;
        float echoDelay;
        readonly List<HexTurretState> echoes=new();
        string notice="";
        HexCoordinate hover;
        bool inside;
        TextMesh coreLabel;
        IEnumerator Start()
        {
            map=GetComponent<HexWaveManager>();
            enemies=GetComponent<HexEnemyManager>();
            cam=Camera.main;
            GetComponent<HexTurretVisualManager>().HideLabels=true;
            yield return null;
            while(!map.IsInitialized||!enemies.ShowcaseReady||PropertyDatabaseManager.Instance==null)yield return null;
            var db=PropertyDatabaseManager.Instance.GetDatabase<HexBuildableDatabase>();
            for(int i=0;i<Keys.Length;i++)catalog[i]=db.GetByEnum(Keys[i]);
            coreLabel=transform.Find("Core label")?.GetComponent<TextMesh>();
            if(coreLabel) coreLabel.gameObject.SetActive(false);
            map.World.HasGainBoundaries=false;
            map.World.CombineTurretFields=true;
            GetComponent<HexWaveRenderer>().VisualAmplitudeLimit=.52f;
            Frame(map,cam);
            sound=gameObject.AddComponent<EclipseSound>();
            art=gameObject.AddComponent<EclipseArt>();
            art.sigils=sigils;
            mage=GetComponent<GroveMage>();
            vale=GetComponent<ValeStage>();
            if(mage)
            {
                art.Grove=true;
                if(vale)
                {
                    enemies.EnableVale();
                    map.World.Turrets.DirectedPowerOnly=true;
                    enemies.ValeHealthScale=vale.Vitality;
                    enemies.ValeSpeedScale=vale.March;
                }
                else enemies.EnableGrove();
                grovePlayer=FindFirstObjectByType<HexPlayerMotor>(FindObjectsInactive.Include);
                mage.Setup(map,cam,grovePlayer);
            }
            art.Setup(map,cam,vale?ValePaths.Gates:Gates,default);
            if(vale)InitValeUI();
            Ready=true;
            Restart(0);
        }
        void OnDisable(){if(Ready)Time.timeScale=1;}
        public void Restart(int mode)
        {
            Mode=mode;
            endless=mode!=0;
            Wave=endless?9:1;
            Elapsed=0;
            Shots=Relays=0;
            rite=endless?1:0;
            showHelp=menu=fast=paused=false;
            Time.timeScale=1;
            Phase=Stage.Plan;
            map.ClearWaves();
            map.RemoveAllStructures();
            pieces.Clear();
            enemies.EnableOverload(vale && mode==4);
            enemies.SetupEclipse();
            if(mage)
            {
                debugVale=book=false;
                mage.ResetMage();
                if(!vale)ResetView();
            }
            lastHp=enemies.TargetPointsRemaining;
            budget=endless ? (vale ? (mode==4 ? 10000 : 3600) : 1200) : 60;
            wallet=new HexWallet(budget,Keys);
            selected=0;facing=0;
            if(endless){if(vale)ValePreset(mode);else Preset(mode);}
            Plan();
            noticeEnd=0;
        }
        void Plan()
        {
            art.ClearStarfall();
            if(mage)mage.ClearEffects();
            if(vale)EnterPlan();
            enemies.EclipseForecast(Wave,forecast);
            hasResult=hasPrior=false;
            Phase=Stage.Plan;
            undo.Clear();
            tick=test=cooldown=0;
            Rebuild();
            art.HighlightGates(enemies.EclipseGates(Wave));
            Time.timeScale=1;
        }
        void Rebuild()
        {
            map.ClearWaves();
            map.RemoveAllStructures();
            counters.Clear();
            map.World.Turrets.FocusSplits=vale && rite==1 && Wave>=4;
            echoes.Clear();
            wallet=new HexWallet(budget,Keys);
            foreach(var pair in pieces)
            {
                var item=pair.Value;
                if(!Place(pair.Key,item.slot,item.dir))Debug.LogError("Could not restore "+pair.Key);
            }
            test=0;
        }
        bool Place(HexCoordinate c,int slot,int dir)
        {
            using var hold=wallet.Reserve(Price(slot));
            if(hold==null||!map.PlaceStructure(c,catalog[slot],(dir+5)%6))return false;
            return hold.Commit();
        }
        void Hint(string value){notice=value;noticeEnd=Time.unscaledTime+2.5f;}
        public bool Build(HexCoordinate c,int slot,int dir)
        {
            if(Phase!=Stage.Plan||pieces.ContainsKey(c)||slot<0||slot>=Keys.Length)return false;
            if(mage && c==mage.Cell){Hint(vale?"Occupied by the mage.":"Move the mage off this tile first.");return false;}
            if(Gold<Price(slot)){Hint("Need more gold. Right-click to sell.");return false;}
            if(test>0)Rebuild();
            if(!Place(c,slot,dir)){Hint("Keep the roads and gates clear.");return false;}
            undo.Push(new(pieces));
            pieces.Add(c,(slot,dir));
            sound.Cue(0);
            return true;
        }
        public void Change(HexCoordinate c,bool sell)
        {
            if(Phase!=Stage.Plan||!pieces.TryGetValue(c,out var item))return;
            undo.Push(new(pieces));
            if(sell) pieces.Remove(c);
            else pieces[c]=(item.slot,(item.dir+1)%6);
            Rebuild();
            sound.Cue(sell?1:9);
        }
        void UndoBuild()
        {
            if(undo.Count==0)return;
            if(mage && undo.Peek().ContainsKey(mage.Cell)){Hint("Move off the tile before undoing.");return;}
            pieces.Clear();
            foreach(var pair in undo.Pop())pieces.Add(pair.Key,pair.Value);
            Rebuild();sound.Cue(1);
        }
        void Preset(int mode)
        {
            void Add(int a,int b,int slot,int dir)
            {
                if(!Build(C(a,b),slot,dir))Debug.LogError($"Preset {mode} invalid at {a},{b}");
            }
            // Each fork has a driven centre and two ears that refocus split energy.
            void Fork(int x,int y,int cannon)
            {
                Add(x,y-1,3,0);Add(x,y,4,0);
                Add(x,y+1,3,0);Add(x,y+2,cannon,0);
                Add(x-1,y+1,3,5);Add(x+1,y,3,1);
                Add(x-2,y+2,1,0);Add(x+2,y,1,0);
            }
            if(mode!=2)Fork(0,-3,0);
            if(mode==1)
            {
                // A wide outer crown shoots across all three paths.
                Add(-8,5,3,1);Add(-6,5,5,1);
                Add(8,-3,3,5);Add(6,-1,5,5);
                Add(-3,7,0,1);Add(3,4,0,5);
                Add(-5,7,3,1);Add(5,2,3,5);
                Add(-6,7,0,1);Add(4,-1,0,5);
            }
            if(mode!=1)
            {
                Fork(-5,2,2);Fork(5,-3,2);
            }
            if(mode==2)
            {
                Add(-1,-1,3,1);Add(0,-1,2,0);Add(1,-2,3,5);
            }
            if(mode==3)
            {
                Add(-7,9,3,2);Add(-6,8,4,2);
                Add(-5,8,3,1);Add(-4,8,0,1);
                Add(7,2,3,4);Add(6,2,4,4);
                Add(5,3,3,5);Add(4,4,0,5);
                for(int i=0;i<3;i++)
                {
                    var gate=Gates[i];
                    var dir=(i+2)%6;
                    
                    // Crossfire from an off-road cell beside each gate.
                    var side=gate.GetNeighbor((dir+1)%6);
                    var back=side.GetNeighbor((dir+3)%6);
                    Add(side.A,side.B,1,dir);
                    Add(back.A,back.B,3,dir);
                }
            }
        }
        public void Launch()
        {
            if(Phase!=Stage.Plan||menu)return;
            Rebuild();
            undo.Clear();
            Shots=Relays=0;
            Phase=Stage.Battle;
            if(mage)mage.NewWave();
            if(vale){dragging=overview=returning=false;focus=centre;}
            tick=cooldown=0;
            enemies.StartEclipseWave(Wave);
            Time.timeScale=fast?2:1;
            sound.Cue(2);
        }
        void Pulse()
        {
            foreach(var t in map.World.Turrets.States.Values)
            {
                // In the Vale, a directly wired Amp amplifies its upstream contact only.
                // An open inlet makes it a source. A broken circuit cannot supply a cannon.
                if(t.Data.kind==HexTurretKind.Amplifier)
                {
                    var inlet=t.InputCell(0);
                    if(vale && map.World.Turrets.TryGet(inlet,out _))continue;
                    map.World.Turrets.ReceiveDirected(t.Cell,inlet,10,map.SimulationSettings);
                }
                else if(!vale && t.Data.kind==HexTurretKind.Cannon)
                    map.World.Turrets.ReceiveDirected(t.Cell,t.InputCell(0),27,map.SimulationSettings);
            }
        }
        void Trial()
        {
            if(Phase!=Stage.Plan)return;
            if(hasResult)System.Array.Copy(trialDamage,priorDamage,3);
            hasPrior|=hasResult;
            hasResult=false;
            System.Array.Clear(trialDamage,0,3);
            Rebuild();Shots=Relays=0;
            test=7;tick=0;sampleDelay=.1f;
        }
        public bool Cast(HexCoordinate cell)
        {
            if(mage||Phase!=Stage.Battle||cooldown>0||paused||!map.IsMovable(cell))return false;
            if(!map.World.TryEmitTurretWave(cell,0,180,1,map.GetTurretWave(Key_HexTurretWavePP.Ring),map.SimulationSettings,6))return false;
            cooldown=SpellDelay;
            art.Starfall(cell);
            sound.Cue(8);
            return true;
        }
        void FixedUpdate(){if(Ready)Tick(Time.fixedDeltaTime);}
        void Tick(float dt)
        {
            if(Phase!=Stage.Battle&&test<=0)return;
            if(test>0)
            {
                test-=dt;
                sampleDelay-=dt;
                if(sampleDelay<=0)
                {
                    sampleDelay+=.1f;
                    // Sample every road cell on each route, excluding the Core.
                    for(int lane=0;lane<3;lane++)
                    {
                        if(mage)
                        {
                            var path=(vale?ValePaths.Lanes:GrovePaths.Lanes)[lane];
                            for(int j=0;j<path.Length-1;j++)
                                trialDamage[lane]+=HexWaveDamage.Evaluate(map.World.DamageHeight(path[j]),enemies.DamageSettings);
                            continue;
                        }
                        var c=Gates[lane];
                        for(int i=0;i<9;i++,c=c.GetNeighbor(lane+2))
                            trialDamage[lane]+=HexWaveDamage.Evaluate(map.World.DamageHeight(c),enemies.DamageSettings);
                    }
                }
                if(test<=0){hasResult=true;Rebuild();return;}
            }
            else Elapsed+=dt;
            cooldown=Mathf.Max(0,cooldown-dt);
            tick-=dt;
            if(tick<=0){tick+=Period;Pulse();echoDelay=.72f;}
            if(!vale && echoDelay>0&&(echoDelay-=dt)<=0)
            {
                foreach(var node in echoes)
                    map.World.Turrets.ReceiveDirected(node.Cell,node.InputCell(0),100,map.SimulationSettings);
                echoes.Clear();
            }
            foreach(var t in map.World.Turrets.States.Values)
            {
                if(t.IsBroken)map.World.Turrets.Repair(t);
                counters.TryGetValue(t,out int old);
                if(t.OutputCount<=old)continue;
                if(t.Data.kind==HexTurretKind.Cannon){Shots+=t.OutputCount-old;sound.Cue(3);}
                else
                {
                    Relays+=t.OutputCount-old;
                    // Once per beat, replay a real, recently triggered branch.
                    if(!vale && rite==1 && (!mage||Wave>=4) && echoDelay>0 && t.Data.kind is HexTurretKind.Splitter or HexTurretKind.Redirector
                        && !echoes.Contains(t))echoes.Add(t);
                }
                counters[t]=t.OutputCount;
            }
            if(Phase!=Stage.Battle)return;
            if(lastHp!=enemies.TargetPointsRemaining){lastHp=enemies.TargetPointsRemaining;sound.Cue(4);}
            if(lastHp<=0||enemies.EclipseCleared)
            {
                Time.timeScale=1;
                if(lastHp<=0||(!endless&&Wave==8))
                {
                    Phase=lastHp<=0?Stage.Lost:Stage.Won;
                    if(mage)mage.ClearEffects();
                    map.ClearWaves();
                    sound.Cue(lastHp<=0?7:6);
                    return;
                }
                Wave++;
                int income=vale && Wave>=4 ? 75 : 40;
                budget+=income;
                sound.Cue(5);
                Plan();
                Hint($"Wave clear    +{income} gold");
            }
        }
        void ContinueRun(){endless=true;Wave++;budget+=vale?75:40;Plan();}
        void Pause(bool value){paused=value;Time.timeScale=paused?0:Phase==Stage.Battle&&fast?2:1;}
    }
}