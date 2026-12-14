using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    [DefaultExecutionOrder(-35),DisallowMultipleComponent]
    public sealed class HexShowcaseController : MonoBehaviour
    {
        public HexTurretLayoutPreset[] layouts;
        [Min(0.01f)] public float pulseEnergy=10;
        public bool autoRepair=true, precharged, showMarker=true, hideLabels;
        public Sprite markerSprite;
        public int Current {get;private set;}
        public bool Ready {get;private set;}
        public bool Visible=true;
        private static HexShowcaseController owner;
        private HexWaveManager map;
        private HexEnemyManager enemies;
        private HexBuildManager build;
        private SpellManager spell;
        private HexTurretVisualManager visual;
        private HexInitialTurretLayout layout;
        private SpriteRenderer marker;
        private string message="Aim at the gold rune";
        private string[] waveNames;
        private GUIStyle text,title,button,caption;
        private Texture2D panel;
        private const int Width=310,Height=727;
        private float Scale=>Mathf.Min(Screen.width/1500f,Screen.height/760f,1.55f);
        public static bool IsPointerOverUI(Vector2 mouse)
        {
            if(owner==null||!owner.Visible)return false;
            float s=owner.Scale;
            return new Rect(Screen.width-(Width+16)*s,16*s,Width*s,Height*s).Contains(new Vector2(mouse.x,Screen.height-mouse.y));
        }
        // Count committed emissions, including manual casts and player-built branches.
        private readonly Dictionary<HexTurretState,int> observed = new Dictionary<HexTurretState,int>();
        private int lastVersion = -1, lastKills;
        private double lastActivity = double.NegativeInfinity;
        private const double ChainTimeout = 2.0;
        public int Transfers { get; private set; }
        public int Shots { get; private set; }
        public int ChainKills { get; private set; }

        private void ResetChain()
        {
            Transfers = Shots = ChainKills = 0;
            lastKills = enemies.Killed;
            lastActivity = double.NegativeInfinity;
            observed.Clear();
            lastVersion = -1;
        }

        private void SampleChain()
        {
            var network = map.World.Turrets;
            if (lastVersion != network.Version)
            {
                lastVersion = network.Version;
                foreach (var old in new List<HexTurretState>(observed.Keys))
                    if (!network.TryGet(old.Cell, out var live) || old != live) observed.Remove(old);
            }
            double now = map.World.Time;
            int transfers = 0, shots = 0;
            foreach (var t in network.States.Values)
            {
                observed.TryGetValue(t, out int count);
                int delta = t.OutputCount - count;
                if (delta <= 0) continue;
                observed[t] = t.OutputCount;
                if (t.Data.kind == HexTurretKind.Cannon) shots += delta;
                else transfers += delta;
            }
            if (transfers + shots > 0)
            {
                if (now - lastActivity > ChainTimeout) Transfers = Shots = ChainKills = 0;
                Transfers += transfers;
                Shots += shots;
                lastActivity = now;
            }
            if (now - lastActivity <= ChainTimeout)
                ChainKills += Mathf.Max(0, enemies.Killed - lastKills);
            lastKills = enemies.Killed;
        }

        private void DrawChain()
        {
            float x = Screen.width / (2 * Scale) - 225;
            var rect = new Rect(x, 14, 450, 40);
            Fill(rect, new Color(0.035f, 0.08f, 0.13f, 0.94f));
            bool active = map.World.Time - lastActivity <= ChainTimeout;
            Fill(new Rect(x, 52, 450, 2), active ? new Color(1, 0.8f, 0.28f) : new Color(0.2f, 0.6f, 0.58f));
            GUI.Label(rect, $"CHAIN  ×{Transfers + Shots}      Relays  {Transfers}      Shots  {Shots}      Kills  {ChainKills}", button);
        }
        private void Awake()
        {
            owner=this;
            map=GetComponent<HexWaveManager>();
            enemies=GetComponent<HexEnemyManager>();
            build=GetComponent<HexBuildManager>();
            spell=GetComponent<SpellManager>();
            visual=GetComponent<HexTurretVisualManager>();
            layout=GetComponent<HexInitialTurretLayout>();
        }
        private IEnumerator Start()
        {
            yield return null;
            while(!map.IsInitialized||build.Economy.Wallet==null||!enemies.ShowcaseReady)yield return null;
            waveNames=new string[enemies.AvailableWaves.Count];
            for(int i=0;i<waveNames.Length;i++)waveNames[i]=enemies.DescribeWave(i);
            var wallet=build.Economy.Wallet;
            wallet.Infinite=true;
            for(int i=0;i<build.SlotCount;i++)wallet.TryUnlock(build.GetBuildable(i).EnumKey,0);
            marker=new GameObject("Cast here",typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            marker.transform.SetParent(transform,false);
            marker.sprite=markerSprite;
            marker.transform.localScale=Vector3.one*(map.Spacing*1.72f*markerSprite.pixelsPerUnit/markerSprite.rect.width);
            Ready=true;
            SelectLayout(0);
        }
        private void OnDestroy()
        {
            if(owner==this)owner=null;
            if(panel!=null)Destroy(panel);
        }
        public bool SelectLayout(int index)
        {
            if(!Ready||index<0||index>=layouts.Length||layouts[index]==null)return false;
            Current=index;
            enemies.ResetShowcase();
            // Always put a new demo's starter in range, even after exploring the empty map.
            bool loaded=ResetTurrets();
            if(loaded && layouts[index].entries.Count>0)
            {
                var player=FindFirstObjectByType<HexPlayerMotor>();
                if(player!=null)player.Respawn();
                spell.SelectSlot(0);
            }
            return loaded;
        }
        public bool ResetTurrets()
        {
            if(!Ready)return false;
            var preset=layouts[Current];
            var reserved=new HashSet<HexCoordinate>();
            foreach(var t in preset.entries)
                if(!reserved.Add(t.cell)||!map.TryGetCell(t.cell,out var cell)||!cell.IsBuildableFloor)
                {message="Invalid preset at "+t.cell;return false;}
            spell.CancelCurrent();spell.ResetCooldowns();
            build.ClearPlacedStructures();map.ClearWaves();map.RemoveAllStructures();
            enemies.MakeRoomForLayout(reserved);
            var player=FindFirstObjectByType<HexPlayerMotor>();
            if(player!=null&&(!map.TryGetCellAtWorld(player.transform.position,out var standing)||reserved.Contains(standing.Coordinate)))
                player.Respawn();
            foreach(var old in new List<HexInitialTurret>(layout.Entries))layout.RemoveEntry(old.cell);
            foreach(var entry in preset.entries)layout.SetEntry(entry);
            layout.RestoreAfterReset();
            ResetChain();
            if(map.World.Turrets.States.Count!=preset.entries.Count){message="Placement blocked";return false;}
            if(precharged)
                foreach(var t in map.World.Turrets.States.Values)
                    if(t.Data.kind==HexTurretKind.Cannon)t.StoredEnergy=t.Data.requiredEnergy*0.5;
            message=preset.entries.Count==0?"Tab to build   /   1-5 select a tower":"Hold Pulse on the gold rune, then release";
            return true;
        }
        public bool Trigger()
        {
            if(!Ready)return false;
            var preset=layouts[Current];
            if(preset.entries.Count==0)return false;
            bool ok=map.World.TryEmitTurretWave(preset.activationCell,preset.activationRotation,pulseEnergy,1,
                map.GetTurretWave(Key_HexTurretWavePP.TransferPath),map.SimulationSettings,6);
            message=ok?"Pulse launched":"Activation blocked";
            return ok;
        }
        private void Update()
        {
            if(Input.GetKeyDown(KeyCode.F1))Visible=!Visible;
            if(!Ready)return;
            SampleChain();
            visual.HideLabels=hideLabels;
            if(autoRepair)foreach(var t in map.World.Turrets.States.Values)
                if(t.IsBroken)map.World.Turrets.Repair(t);
            marker.enabled=layouts[Current].entries.Count>0&&showMarker&&!spell.IsCharging;
            if(marker.enabled&&map.TryGetSurfacePoint(layouts[Current].activationCell,out var point))
            {
                var q=Quaternion.Euler(90,Time.time*24,0);
                var offset=new Vector3(0,0.016f*markerSprite.rect.height*marker.transform.localScale.y/markerSprite.pixelsPerUnit,0);
                marker.transform.SetPositionAndRotation(point+Vector3.up*0.045f-q*offset,q);
                marker.color=new Color(2.4f,1.7f,0.12f,0.88f+0.12f*Mathf.Sin(Time.time*4));
            }
        }
        private void Styles()
        {
            if(panel!=null)return;
            panel=new Texture2D(1,1);
            panel.SetPixel(0,0,Color.white);panel.Apply();
            text=new GUIStyle(GUI.skin.label){fontSize=16,alignment=TextAnchor.MiddleLeft};
            text.normal.textColor=Color.white;
            title=new GUIStyle(text){fontSize=21,fontStyle=FontStyle.Bold};
            button=new GUIStyle(text){alignment=TextAnchor.MiddleCenter};
            caption=new GUIStyle(text){fontSize=13,fontStyle=FontStyle.Bold};
            caption.normal.textColor=new Color(0.47f,0.9f,0.86f);
        }
        private void Fill(Rect rect,Color c)
        {
            var color=GUI.color;GUI.color=c;GUI.DrawTexture(rect,panel);GUI.color=color;
        }
        private bool Action(int y,string label,bool selected=false,int x=15,int width=280)
        {
            var rect=new Rect(x,y,width,34);
            bool hot=rect.Contains(Event.current.mousePosition);
            Fill(rect,selected?new Color(0.12f,0.43f,0.41f):hot?new Color(0.22f,0.32f,0.43f):new Color(0.14f,0.21f,0.29f));
            return GUI.Button(rect,label,button);
        }
        private bool Option(Rect rect,bool value,string label)
        {
            var rail=new Rect(rect.x,rect.y+5,25,14);
            Fill(rail,value?new Color(0.12f,0.62f,0.55f):new Color(0.23f,0.27f,0.33f));
            Fill(new Rect(rail.x+(value?13:2),rail.y+2,10,10),Color.white);
            GUI.Label(new Rect(rect.x+32,rect.y,rect.width-32,rect.height),label,text);
            return GUI.Button(rect,GUIContent.none,GUIStyle.none)?!value:value;
        }
        private void OnGUI()
        {
            if(!Ready)return;
            Styles();
            var previous=GUI.matrix;
            float s=Scale;
            GUI.matrix=Matrix4x4.Scale(Vector3.one*s);
            DrawChain();
            GUI.matrix=previous;
            if(!Visible)return;
            GUI.matrix=Matrix4x4.TRS(new Vector3(Screen.width-(Width+16)*s,16*s,0),Quaternion.identity,Vector3.one*s);
            Fill(new Rect(0,0,Width,Height),new Color(0.038f,0.07f,0.12f,0.96f));
            Fill(new Rect(0,0,Width,3),new Color(0.93f,0.76f,0.35f));
            GUI.Label(new Rect(15,12,290,32),"ENDGAME                 F1",title);
            GUI.Label(new Rect(15,48,280,20),"TURRET LAYOUT",caption);
            for(int i=0;i<layouts.Length;i++)
                if(Action(73+i*37,layouts[i].displayName,i==Current)) SelectLayout(i);
            int y = 79 + layouts.Length * 37;
            bool canTrigger = layouts[Current].entries.Count > 0;
            autoRepair=Option(new Rect(16,y,142,24),autoRepair,"Auto repair");
            showMarker=Option(new Rect(160,y,143,24),showMarker,"Cast marker");
            precharged=Option(new Rect(16,y+26,285,24),precharged,"50% charge on load / reset");
            hideLabels=Option(new Rect(16,y+52,280,24),hideLabels,"Hide tower labels");
            if(canTrigger) {
                if(Action(y+84,"Trigger chain reaction"))Trigger();
            } else GUI.Label(new Rect(15,y+84,280,34),"Free build   /   No starter pulse",button);
            if(Action(y+122,"Reset turrets"))ResetTurrets();
            GUI.Label(new Rect(15,y+164,280,22),"WAVE   /   GATE   /   COUNT",caption);
            for(int i=0;i<Mathf.Min(5,waveNames.Length);i++)
                if(Action(y+191+i*37,waveNames[i])&&enemies.QueueWave(i))message="Queued  "+waveNames[i];
            if(Action(y+380,"Reset enemies")){enemies.ResetShowcase();lastKills=0;message="Wave queue cleared";}
            GUI.Label(new Rect(15,y+420,290,24),$"Alive {enemies.TotalEnemyCount}    Queued {enemies.Queued}",text);
            GUI.Label(new Rect(15,y+443,290,24),$"Killed {enemies.Killed}    Escaped {enemies.Escaped}",text);
            GUI.Label(new Rect(15,y+470,290,21),message,caption);
            GUI.matrix=previous;
        }
    }
}
