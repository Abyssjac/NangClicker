using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NangClicker.HexWave.Editor
{
    public static class HexDesignerSandboxVerification
    {
        private static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        private static object Call(object o,string method,params object[] args)=>o.GetType().GetMethod(method,Hidden).Invoke(o,args);
        private static void Set(object o,string field,object value)
        {
            var f=o.GetType().GetField(field,Hidden);f.SetValue(o,f.FieldType.IsEnum?Enum.ToObject(f.FieldType,Convert.ToInt32(value)):value);
        }
        private static HexCoordinate C(int a,int b)=>HexCoordinate.FromAxial(a,b);
        [MenuItem("Tools/Hex Wave/Verify Designer Sandboxes and Brushes")]
        public static void Menu()=>Debug.Log(Run());
        [MenuItem("Tools/Hex Wave/Verify Designer Sandbox (Play Mode)")]
        public static void PlayMenu()=>Debug.Log(VerifyPlay());
        public static string VerifyPlay()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Play a designer sandbox first.");
            var path=UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if(path!=HexDesignerSandboxSetup.EmptyScene&&path!=HexDesignerSandboxSetup.TerrainScene)throw new InvalidOperationException("Wrong scene.");
            int count=0;Action<bool,string> check=(ok,why)=>{if(!ok)throw new InvalidOperationException(why);count++;};
            var map=Object.FindFirstObjectByType<HexWaveManager>();var enemies=map.GetComponent<HexEnemyManager>();
            check(map.IsInitialized&&map.World!=null,"Terrain initialized");
            check(enemies.IsManualSandbox&&enemies.NavigationReady&&enemies.SandboxEnemyCount==0,"Manual empty enemy manager");
            check(enemies.ActiveWaveNumber==0&&enemies.TotalReachedCount==0,"No automatic enemy/core progress");
            check(Object.FindObjectsByType<HexEnemyPortal>(FindObjectsSortMode.None).Length==0,"No gates");
            check(Object.FindObjectsByType<HexGameUIController>(FindObjectsSortMode.None).Length==0,"No failure HUD");
            var motor=Object.FindFirstObjectByType<HexPlayerMotor>();
            check(PlayerManager.Instance!=null&&PlayerManager.Instance.ActivePlayer!=null&&PlayerManager.Instance.ActivePlayer.gameObject==motor.gameObject,"Player registered");
            check(map.TryGetCell(motor.SpawnCell,out var spawn)&&!spawn.IsWall&&!spawn.IsBuildableFloor,"Player spawn reserved");
            check(Physics.Raycast(spawn.SurfacePoint+Vector3.up*2,Vector3.down,out var hit,4)&&hit.collider!=null,"Terrain collider available");
            var camera=Object.FindFirstObjectByType<HexOrbitCamera>();check(camera!=null&&!camera.EnableZoom&&camera.GetComponent<Camera>().isActiveAndEnabled,"Registered camera active with zoom locked");
            var build=map.GetComponent<HexBuildManager>();check(build.SlotCount==10,"Ten runtime build slots");
            for(int i=0;i<build.SlotCount;i++)check(build.GetBuildable(i)!=null,"Build slot resolves "+i);
            var spells=map.GetComponent<SpellManager>();check(spells.Slots.Length==3,"Three skills");
            check(spells.BeginAt(C(0,0)),"Casting works at center");spells.CancelCurrent();
            check(map.GetComponent<HexInitialTurretLayout>().Entries.Count==0&&map.World.Turrets.States.Count==0,"No preplaced turrets");
            var ui=map.GetComponent<HexSandboxController>();check(ui.SelectCell(C(2,0))&&ui.SpawnSelected(Key_HexEnemyPP.Swift,false,true),"Manual enemy spawning works");
            check(enemies.GetSandboxEnemies()[0].Invincible&&!enemies.GetSandboxEnemies()[0].CanMove,"Spawn options preserved");
            ui.ClearEnemies();ui.SetVisible(false);
            check(enemies.SandboxEnemyCount==0,"Clear enemies works");
            return path+": "+count+" Play checks passed.";
        }
        public static string Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Run outside Play Mode.");
            int count=0;Action<bool,string> check=(ok,why)=>{if(!ok)throw new InvalidOperationException(why);count++;};
            foreach(var path in new[]{HexDesignerSandboxSetup.EmptyScene,HexDesignerSandboxSetup.TerrainScene})
            {
                var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
                var map=Object.FindFirstObjectByType<HexWaveManager>();check(map!=null&&map.RebuildGrid(),"Map initializes");
                int radius=path==HexDesignerSandboxSetup.EmptyScene?10:14,walls=0,floors=0,buildable=0;
                check(map.CellCount==1+3*radius*(radius+1),"Full regular hexagonal extent");
                var floorCells=new HashSet<HexCoordinate>();var heights=new HashSet<float>();var surfaces=new HashSet<Key_HexTerrainSurfacePP>();
                for(int i=0;i<map.CellCount;i++)
                {
                    var cell=map.GetCellView(i);int d=cell.Coordinate.DistanceTo(HexCoordinate.Origin);
                    check(d<=radius&&cell.SurfaceCollider!=null,"Coordinate/collider valid");
                    if(d==radius)check(cell.IsWall&&cell.WallResponse.mode==HexSpellEdgeMode.Fixed,"Outer ring is fixed wall");
                    if(cell.IsWall){walls++;heights.Add(cell.WallTopHeight);}else{floors++;floorCells.Add(cell.Coordinate);}
                    if(cell.IsBuildableFloor)buildable++;surfaces.Add(cell.Surface);
                }
                check(buildable==floors-1,"Only player spawn floor reserved");
                if(radius==10)check(walls==60&&floors==271,"Empty map is flat inside its rim");
                else check(walls>84&&heights.Count>=3&&surfaces.Count>=5,"Terrain has islands, stepped heights and material variety");
                var reached=new HashSet<HexCoordinate>{HexCoordinate.Origin};var queue=new Queue<HexCoordinate>();queue.Enqueue(HexCoordinate.Origin);
                while(queue.Count>0){var cell=queue.Dequeue();for(int d=0;d<6;d++){var n=cell.GetNeighbor(d);if(floorCells.Contains(n)&&reached.Add(n))queue.Enqueue(n);}}
                check(reached.Count==floorCells.Count,"Every floor is connected to center");
                check(Object.FindObjectsByType<HexEnemyPortal>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length==0&&
                    Object.FindObjectsByType<HexGameUIController>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length==0,"No gates/core/failure controllers");
                var enemies=map.GetComponent<HexEnemyManager>();var es=new SerializedObject(enemies);
                check(enemies.IsManualSandbox&&!es.FindProperty("usePortalWaves").boolValue&&es.FindProperty("waveOrder").arraySize==0,"No automatic wave progression");
                check(map.GetComponent<HexBuildManager>().SlotCount==9&&map.GetComponent<HexInitialTurretLayout>().Entries.Count==0,"All nine build slots and empty initial layout");
                var camera=Object.FindFirstObjectByType<HexOrbitCamera>();check(!camera.EnableZoom&&!camera.GetComponent<Camera>().orthographic,"Perspective camera with zoom locked");
                var chant=new SerializedObject(map.GetComponent<ChantVisualController>());
                for(int i=0;i<3;i++)check(chant.FindProperty("portraitRunes").GetArrayElementAtIndex(i).objectReferenceValue!=null,"Rune reference carried over");
                check(Object.FindFirstObjectByType<HexPlayerMotor>()!=null&&map.GetComponent<HexSandboxController>()!=null,"Player and debug UI carried over");
            }
            EditorSceneManager.OpenScene(HexDesignerSandboxSetup.EmptyScene,OpenSceneMode.Single);
            var testMap=Object.FindFirstObjectByType<HexWaveManager>();HexGridPainterWindow.Open(testMap);
            var window=EditorWindow.GetWindow<HexGridPainterWindow>();var layout=testMap.GetComponent<HexInitialTurretLayout>();
            try
            {
                Set(window,"layer",2);Set(window,"brushRadius",0);Set(window,"turretBrush",Key_HexBuildablePP.OmniSplitter);Set(window,"turretDirection",1);
                Call(window,"StartPaint",C(3,0),0);Call(window,"EndStroke");
                check(layout.Entries.Count==1&&layout.Entries[0].direction==1,"LMB paints chosen turret");
                Set(window,"turretDirection",5);Set(window,"brushRadius",2);Call(window,"RotateTurretOrBrush",C(3,0));Undo.FlushUndoRecordObjects();
                check(layout.Entries.Count==1&&layout.Entries[0].direction==2,"Hovered E rotates existing orientation, ignores radius and brush angle");
                Undo.PerformUndo();check(layout.Entries[0].direction==1,"Rotate undo");Undo.PerformRedo();check(layout.Entries[0].direction==2,"Rotate redo");
                Call(window,"RotateTurretOrBrush",C(8,0));check((int)window.GetType().GetField("turretDirection",Hidden).GetValue(window)==0,"E on empty ground rotates placement preview");
                Set(window,"brushRadius",0);Call(window,"StartPaint",C(3,0),1);Call(window,"EndStroke");Undo.FlushUndoRecordObjects();
                check(layout.Entries.Count==0&&testMap.TryGetCell(C(3,0),out _),"Turret RMB keeps floor");Undo.PerformUndo();check(layout.Entries.Count==1,"Turret erase undo");
                Set(window,"layer",0);Call(window,"StartPaint",C(3,0),1);Call(window,"EndStroke");Undo.FlushUndoRecordObjects();
                check(layout.Entries.Count==0&&!testMap.TryGetCell(C(3,0),out _),"Structure RMB removes floor and turret");
                Undo.PerformUndo();check(layout.Entries.Count==1&&testMap.TryGetCell(C(3,0),out _),"Combined structure erase undo");
                Set(window,"layer",1);Call(window,"StartPaint",C(3,0),1);Call(window,"EndStroke");
                check(layout.Entries.Count==1&&testMap.TryGetCell(C(3,0),out _),"Material RMB does not erase");
                Set(window,"layer",0);Set(window,"structureBrush",2);Set(window,"wallHeight",1f);Set(window,"wallDepth",3f);
                Call(window,"StartPaint",C(4,0),0);Call(window,"EndStroke");Set(window,"structureBrush",4);Set(window,"heightDelta",0.25f);
                Call(window,"StartPaint",C(4,0),0);Call(window,"PaintArea",C(4,0));Call(window,"EndStroke");testMap.TryGetCell(C(4,0),out var wall);
                check(Mathf.Abs(wall.WallTopHeight-1.25f)<0.0001f&&wall.ColumnDepth==3,"Height adds once per stroke without changing depth");
                Set(window,"heightDelta",-0.5f);Call(window,"StartPaint",C(4,0),0);Call(window,"EndStroke");
                check(Mathf.Abs(wall.WallTopHeight-0.75f)<0.0001f,"Negative height delta lowers wall");
                Set(window,"brushRadius",1);int cellsBefore=testMap.CellCount;Call(window,"StartPaint",C(-5,0),1);Call(window,"EndStroke");
                check(testMap.CellCount==cellsBefore-7,"RMB erases seven cells at brush radius one");
                var view=SceneView.lastActiveSceneView??EditorWindow.GetWindow<SceneView>();
                var down=new Event{type=EventType.MouseDown,button=1,mousePosition=new Vector2(100,100)};
                Call(window,"HandleSceneRightErase",view,down,C(6,0));
                var drag=new Event{type=EventType.MouseDrag,button=1,mousePosition=new Vector2(120,100)};Call(window,"HandleSceneRightErase",view,drag,C(6,0));
                var up=new Event{type=EventType.MouseUp,button=1,mousePosition=new Vector2(120,100)};
                check(!(bool)Call(window,"HandleSceneRightErase",view,up,C(6,0))&&testMap.TryGetCell(C(6,0),out _),"Scene RMB drag preserves navigation and terrain");
                Set(window,"brushRadius",0);Call(window,"HandleSceneRightErase",view,down,C(6,0));
                up=new Event{type=EventType.MouseUp,button=1,mousePosition=new Vector2(100,100)};
                check((bool)Call(window,"HandleSceneRightErase",view,up,C(6,0))&&!testMap.TryGetCell(C(6,0),out _),"Scene RMB click erases");
            }
            finally
            {
                window.Close();EditorSceneManager.OpenScene(HexDesignerSandboxSetup.EmptyScene,OpenSceneMode.Single);
            }
            return "Designer sandbox/editor verification passed: "+count+" checks.";
        }
    }
}
