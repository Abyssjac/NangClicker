using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NangClicker.HexWave.Editor
{
    /// <summary>Explicit, non-overwriting authoring utility. Never runs when a scene loads.</summary>
    public static class HexDesignerSandboxSetup
    {
        public const string EmptyScene="Assets/Scenes/S_SandBox_Empty.unity";
        public const string TerrainScene="Assets/Scenes/S_SandBox_Terrain.unity";
        private const string Source="Assets/Scenes/S_SandBox.unity";
        [MenuItem("Tools/Hex Wave/Create Designer Sandboxes")]
        public static void Menu()=>Debug.Log(BuildAll());
        public static string BuildAll()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode first.");
            foreach(var scene in new[]{EmptyScene,TerrainScene})
                if(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene)!=null)throw new InvalidOperationException("Existing scene will not be overwritten: "+scene);
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save your current scene before creating sandbox copies.");
            Build(EmptyScene,10,false);Build(TerrainScene,14,true);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(EmptyScene,OpenSceneMode.Single);
            return "Created S_SandBox_Empty (radius 10 / 331 cells) and S_SandBox_Terrain (radius 14 / 631 cells).";
        }
        private static void Build(string path,int radius,bool varied)
        {
            if(!AssetDatabase.CopyAsset(Source,path))throw new InvalidOperationException("Could not copy source sandbox.");
            var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
            var map=Object.FindFirstObjectByType<HexWaveManager>();
            if(map==null||map.CellPrefab==null)throw new InvalidOperationException("Sandbox terrain prefab missing.");
            var root=map.CellsRoot;
            foreach(var cell in root.GetComponentsInChildren<HexCellView>(true))Object.DestroyImmediate(cell.gameObject);
            var labels=new List<GameObject>();
            foreach(Transform t in map.transform)if(t.GetComponent<TMPro.TMP_Text>()!=null)labels.Add(t.gameObject);
            foreach(var label in labels)Object.DestroyImmediate(label);
            var layout=map.GetComponent<HexInitialTurretLayout>();
            if(layout!=null){var saved=new List<HexInitialTurret>(layout.Entries);foreach(var entry in saved)layout.RemoveEntry(entry.cell);}
            var player=Object.FindFirstObjectByType<HexPlayerMotor>();var spawn=player.SpawnCell;
            for(int a=-radius;a<=radius;a++)for(int b=-radius;b<=radius;b++)
            {
                var coordinate=HexCoordinate.FromAxial(a,b);int distance=coordinate.DistanceTo(HexCoordinate.Origin);
                if(distance>radius)continue;
                var obj=(GameObject)PrefabUtility.InstantiatePrefab(map.CellPrefab.gameObject,root);
                obj.name=$"Hex {coordinate.A}_{coordinate.B}_{coordinate.C}";
                obj.transform.localPosition=coordinate.ToLocalPosition(map.Spacing);obj.transform.localRotation=Quaternion.identity;
                var cell=obj.GetComponent<HexCellView>();cell.SetCoordinate(coordinate);
                bool boundary=distance==radius;
                float height=boundary?0.45f:0;
                bool wall=boundary;
                var surface=Key_HexTerrainSurfacePP.Grass;
                if(varied&&!boundary&&distance>3&&coordinate!=spawn)
                {
                    int west=coordinate.DistanceTo(HexCoordinate.FromAxial(-5,3));
                    int east=coordinate.DistanceTo(HexCoordinate.FromAxial(6,-2));
                    int south=coordinate.DistanceTo(HexCoordinate.FromAxial(-1,-7));
                    wall=west<=2||east<=2||south<=1;
                    if(wall)
                    {
                        int ridge=Mathf.Min(west,east);height=south<=1?0.5f+(1-south)*0.35f:0.55f+(2-ridge)*0.6f;
                        surface=height>1.3f?Key_HexTerrainSurfacePP.Snow:Key_HexTerrainSurfacePP.Rock;
                    }
                    else if(coordinate.DistanceTo(HexCoordinate.FromAxial(6,5))<=1)surface=Key_HexTerrainSurfacePP.Water;
                    else if(Mathf.Min(Mathf.Abs(coordinate.A),Mathf.Abs(coordinate.B),Mathf.Abs(coordinate.C))<=1)surface=Key_HexTerrainSurfacePP.Dirt;
                }
                if(wall)
                {
                    cell.SetWallResponse(HexBoundarySettings.Fixed);cell.SetWallShape(height,3);
                    if(boundary)surface=Key_HexTerrainSurfacePP.Rock;
                }
                else{cell.SetWall(false);cell.SetBuildableFloor(coordinate!=spawn);}
                var profile=HexTerrainAuthoring.Resolve(surface);cell.SetSurface(surface,profile.material);
                HexTerrainAuthoring.Apply(cell);
            }
            map.RebuildGrid();HexWaveEditorVisuals.RefreshBoundaryPreview(map);
            if(map.TryGetCell(spawn,out var spawnCell))
            {
                player.transform.position=spawnCell.SurfacePoint+Vector3.up*0.1f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
            }
            var camera=Object.FindFirstObjectByType<HexOrbitCamera>();var settings=new SerializedObject(camera);
            settings.FindProperty("distance").floatValue=varied?34:28;
            settings.FindProperty("overviewCenter").vector2Value=Vector2.zero;
            settings.FindProperty("overviewWeight").floatValue=0.15f;
            settings.FindProperty("pitch").floatValue=35;
            settings.FindProperty("enableZoom").boolValue=false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var lens=camera.GetComponent<Camera>();lens.orthographic=false;lens.fieldOfView=50;
            var focus=new Vector3(0,HexColumnMeshBuilder.TopDatum,0);
            camera.transform.SetPositionAndRotation(focus-Quaternion.Euler(35,-22,0)*Vector3.forward*(varied?34:28),Quaternion.Euler(35,-22,0));
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
    }
}
