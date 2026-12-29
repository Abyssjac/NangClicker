using UnityEngine;
using UnityEngine.EventSystems;

namespace NangClicker.HexWave
{
    [DefaultExecutionOrder(-40),DisallowMultipleComponent,RequireComponent(typeof(HexWaveManager),typeof(HexEnemyManager))]
    public sealed class HexSandboxController : MonoBehaviour
    {
        [SerializeField] private GameObject guidePanel;
        [SerializeField,Range(14,28)] private int panelFontSize=19;
        [SerializeField] private bool canMove;
        [SerializeField] private bool invincible=true;
        private static readonly Key_HexEnemyPP[] EnemyTypes={Key_HexEnemyPP.Swift,Key_HexEnemyPP.Moss,Key_HexEnemyPP.Granite};
        private static readonly string[] EnemyNames={"Goblin","Slime","Book"};
        private static HexSandboxController active;
        private HexWaveManager map;
        private HexEnemyManager enemies;
        private HexBuildManager build;
        private SpellManager spells;
        private Rect window;
        // GUILayout can return a temporary height during Layout. Input runs before
        // the next Repaint, so keep its hit area separate from the layout request.
        private Rect inputRect;
        private bool visible=true;
        private HexCoordinate? selected;
        private int enemyType;
        private string message;
        private LineRenderer selection;
        private Material selectionMaterial;
        private Texture2D panelTexture;
        private GUIStyle windowStyle,labelStyle,buttonStyle,toggleStyle,smallStyle,titleStyle;
        private float styleScale=-1;
        public bool Visible=>visible;
        public HexCoordinate? SelectedCell=>selected;
        public Rect PanelRect=>inputRect;

        private float UiScale=>Mathf.Clamp(Screen.width/1920f,0.85f,1.5f);
        private void Awake()
        {
            active=this;map=GetComponent<HexWaveManager>();enemies=GetComponent<HexEnemyManager>();
            build=GetComponent<HexBuildManager>();spells=GetComponent<SpellManager>();
            enemies.SimulationPaused=false;
            window=new Rect(Screen.width-448*UiScale,18*UiScale,430*UiScale,560*UiScale);
            inputRect=window;
            if(guidePanel!=null)guidePanel.SetActive(false);
        }
        public static bool IsPointerOverUI(Vector2 point)=>HexShowcaseController.IsPointerOverUI(point)||active!=null&&active.isActiveAndEnabled&&active.visible&&
            active.inputRect.Contains(new Vector2(point.x,Screen.height-point.y));
        public static bool IsTargetOccupied(HexCoordinate cell)=>active!=null&&active.enemies!=null&&active.enemies.IsSandboxCellOccupied(cell);
        public void SetVisible(bool value){visible=value;if(!value&&selection!=null)selection.enabled=false;}

        private void Update()
        {
            if(Input.GetKeyDown(KeyCode.F1))SetVisible(!visible);
            if(guidePanel!=null&&Input.GetKeyDown(KeyCode.I))guidePanel.SetActive(!guidePanel.activeSelf);
            if(!SpellManager.EditingText()&&Input.GetMouseButtonDown(2))SelectAtScreenPoint(Input.mousePosition);
            if(map.World!=null&&map.World.HasFault)message=map.World.SimulationFault;
        }
        public bool SelectAtScreenPoint(Vector2 point)
        {
            var camera=Camera.main;
            if(camera==null||!camera.isActiveAndEnabled||!camera.pixelRect.Contains(point)||
                IsPointerOverUI(point)||HexSpellTestUI.IsPointerOverPanel(point)||
                EventSystem.current!=null&&EventSystem.current.IsPointerOverGameObject())return false;
            if(camera.TryGetComponent<CameraBase>(out var controller)&&controller.IsInputLocked)return false;
            return map.TryRaycastCell(camera.ScreenPointToRay(point),out var tile,out _)&&SelectCell(tile.Coordinate);
        }
        public bool SelectCell(HexCoordinate cell)
        {
            if(!enemies.CanSpawnSandboxEnemy(cell)){message="Choose an open floor hex.";return false;}
            selected=cell;message="Spawn hex locked: "+cell;return true;
        }
        public bool SpawnSelected(Key_HexEnemyPP type,bool move,bool immune)
        {
            if(!selected.HasValue){message="Middle-click a floor hex first.";return false;}
            bool result=enemies.SpawnSandboxEnemy(type,selected.Value,move,immune);
            message=result?"Enemy spawned at "+selected.Value:"Selected hex is blocked or unavailable.";
            return result;
        }

        public void RepairAllTowers()
        {
            map.World?.Turrets.DebugRepairAll();
            message="Repaired all towers. Charge and layout kept.";
        }
        public void RemoveAllTowers()
        {
            spells?.CancelCurrent();build?.ClearPlacedStructures();
            int count=map.RemoveAllStructures();
            message=$"Removed {count} structures. No refund.";
        }
        public void ResetAllWaves()
        {
            spells?.CancelCurrent();build?.CancelCurrent();
            map.ClearWaves(true);
            message="Cleared waves and pending outputs. Tower charge kept.";
        }
        public void ClearEnemies()
        {
            enemies.ClearSandboxEnemies();
            // Older scene-authored probes are not kills and do not reward currency.
            foreach(var target in FindObjectsByType<HexSandboxTarget>(FindObjectsSortMode.None))
                if(target.gameObject.scene==gameObject.scene){target.gameObject.SetActive(false);Destroy(target.gameObject);}
            message="Cleared enemies without rewards.";
        }
        public void ResetStatistics(){enemies.ResetSandboxDamage();message="Damage statistics reset. Health kept.";}

        private void LateUpdate()
        {
            if(!visible||!selected.HasValue||!map.TryGetSurfacePoint(selected.Value,out var point))
            {if(selection!=null)selection.enabled=false;return;}
            if(selection==null)
            {
                var shader=Shader.Find("NangClicker/Hex Spell Overlay");if(shader==null)return;
                selectionMaterial=new Material(shader){name="Sandbox selected hex"};
                var obj=new GameObject("Sandbox selected hex",typeof(LineRenderer));obj.transform.SetParent(transform,false);
                selection=obj.GetComponent<LineRenderer>();selection.sharedMaterial=selectionMaterial;
                selection.useWorldSpace=true;selection.positionCount=7;selection.widthMultiplier=0.035f*map.Spacing;
            }
            selection.enabled=true;
            var color=enemies.CanSpawnSandboxEnemy(selected.Value)?new Color(1,0.85f,0.25f):new Color(1,0.25f,0.2f);
            selection.startColor=selection.endColor=color;
            for(int i=0;i<7;i++){
                float a=i*Mathf.PI/3;
                var offset=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*map.Spacing/Mathf.Sqrt(3);
                selection.SetPosition(i,point+map.CellsRoot.rotation*offset+map.CellsRoot.up*0.085f);
            }
        }

        private void Styles()
        {
            float scale=UiScale;
            if(windowStyle!=null&&Mathf.Approximately(styleScale,scale))return;
            styleScale=scale;
            if(panelTexture==null){panelTexture=new Texture2D(1,1);panelTexture.SetPixel(0,0,new Color(0.055f,0.075f,0.095f,0.97f));panelTexture.Apply();}
            windowStyle=new GUIStyle(GUI.skin.window){fontSize=Mathf.RoundToInt((panelFontSize+3)*scale),padding=new RectOffset(Mathf.RoundToInt(16*scale),Mathf.RoundToInt(16*scale),Mathf.RoundToInt(16*scale),Mathf.RoundToInt(16*scale))};
            windowStyle.normal.background=windowStyle.onNormal.background=panelTexture;
            windowStyle.normal.textColor=windowStyle.onNormal.textColor=Color.white;
            labelStyle=new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(panelFontSize*scale),wordWrap=true};
            labelStyle.normal.textColor=Color.white;
            titleStyle=new GUIStyle(labelStyle){fontSize=Mathf.RoundToInt((panelFontSize+3)*scale),alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
            buttonStyle=new GUIStyle(GUI.skin.button){fontSize=Mathf.RoundToInt(panelFontSize*scale),fixedHeight=42*scale,wordWrap=true};
            buttonStyle.onNormal.textColor=buttonStyle.onHover.textColor=new Color(1,0.84f,0.3f);
            toggleStyle=new GUIStyle(buttonStyle){fontSize=Mathf.RoundToInt((panelFontSize-1)*scale),fixedHeight=36*scale};
            toggleStyle.normal.textColor=Color.white;toggleStyle.onNormal.textColor=new Color(1,0.84f,0.3f);
            smallStyle=new GUIStyle(labelStyle){fontSize=Mathf.RoundToInt((panelFontSize-3)*scale)};
            smallStyle.normal.textColor=new Color(0.78f,0.84f,0.88f);
        }
        private void OnGUI()
        {
            if(!visible)return;
            Styles();window.width=430*UiScale;
            window.x=Mathf.Clamp(window.x,0,Mathf.Max(0,Screen.width-window.width));
            window.y=Mathf.Clamp(window.y,0,Mathf.Max(0,Screen.height-60));
            var requested=window;requested.height=1;
            window=GUILayout.Window(GetEntityId().GetHashCode(),requested,DrawWindow,"",windowStyle);
            if(Event.current.type==EventType.Repaint)inputRect=window;
            else{inputRect.position=window.position;inputRect.width=window.width;}
        }
        private void DrawWindow(int id)
        {
            GUILayout.Label("SANDBOX · F1",titleStyle);GUILayout.Space(8*UiScale);
            if(GUILayout.Button("Repair All Towers",buttonStyle))RepairAllTowers();
            if(GUILayout.Button("Reset Towers · Remove All",buttonStyle))RemoveAllTowers();
            if(GUILayout.Button("Reset All Waves",buttonStyle))ResetAllWaves();
            GUILayout.Space(12*UiScale);
            GUILayout.Label(selected.HasValue?"Spawn hex: "+selected.Value:"Spawn hex: not selected",labelStyle);
            enemyType=GUILayout.SelectionGrid(enemyType,EnemyNames,3,buttonStyle);
            GUILayout.BeginHorizontal();
            canMove=GUILayout.Toggle(canMove,"Can Move: "+(canMove?"ON":"OFF"),toggleStyle);
            invincible=GUILayout.Toggle(invincible,"Invincible: "+(invincible?"ON":"OFF"),toggleStyle);
            GUILayout.EndHorizontal();
            using(new GuiEnabled(selected.HasValue&&enemies.CanSpawnSandboxEnemy(selected.Value)))
                if(GUILayout.Button("Spawn Enemy",buttonStyle))SpawnSelected(EnemyTypes[enemyType],canMove,invincible);
            GUILayout.Space(8*UiScale);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Clear Enemies",buttonStyle))ClearEnemies();
            if(GUILayout.Button("Reset Damage",buttonStyle))ResetStatistics();
            GUILayout.EndHorizontal();
            GUILayout.Label($"Enemies: {enemies.SandboxEnemyCount}",smallStyle);
            GUILayout.Label("MMB · lock spawn hex    F1 · panel",smallStyle);
            if(!string.IsNullOrEmpty(message))GUILayout.Label(message,smallStyle);
            GUI.DragWindow(new Rect(0,0,window.width,42*UiScale));
        }
        private readonly struct GuiEnabled:System.IDisposable
        {
            private readonly bool previous;
            public GuiEnabled(bool enabled){previous=GUI.enabled;GUI.enabled=previous&&enabled;}
            public void Dispose(){GUI.enabled=previous;}
        }
        private void OnDisable(){if(selection!=null)selection.enabled=false;}
        private void OnDestroy()
        {
            if(selectionMaterial!=null)Destroy(selectionMaterial);
            if(panelTexture!=null)Destroy(panelTexture);
            if(active==this)active=null;
        }
    }
}
