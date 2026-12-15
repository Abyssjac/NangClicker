using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace NangClicker.HexWave.Editor
{
    public static class ValeScene
    {
        public const string Path="Assets/Scenes/S_RuneVale.unity";
        [MenuItem("Tools/Rune Vale/Create new valley from Grove")]
        public static void Build()
        {
            if(Application.isPlaying || SceneManager.GetActiveScene().isDirty || AssetDatabase.LoadAssetAtPath<SceneAsset>(Path))
                throw new InvalidOperationException("Start from a saved scene. Existing Rune Vale work is never replaced.");
            if(!AssetDatabase.CopyAsset("Assets/Scenes/S_ArcaneGrove.unity",Path))throw new System.IO.IOException(Path);
            var scene=EditorSceneManager.OpenScene(Path);
            var map=Object.FindFirstObjectByType<HexWaveManager>();
            map.gameObject.name="Rune Vale";
            map.gameObject.AddComponent<ValeStage>();
            map.GetComponent<GroveMage>().AssignValeArt();
            var run=map.GetComponent<EclipseRun>();
            run.sigils=new[]{"outer","middle","inner"}.Select(x=>AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/_Visuals/Ruins/"+x+"circle.png")).ToArray();
            EditorUtility.SetDirty(run);
            foreach(var old in map.CellsRoot.GetComponentsInChildren<HexCellView>(true))
                Object.DestroyImmediate(old.gameObject);
            for(int x=-22;x<=22;x++)for(int y=-23;y<=34;y++)
            {
                var c=HexCoordinate.FromAxial(x,y);
                bool border=!ValePaths.Court(c);
                if(border&&!Enumerable.Range(0,6).Any(i=>ValePaths.Court(c.GetNeighbor(i))))continue;
                var landmark=ValePaths.Landmark(c);
                bool wall=border||landmark!=0,road=ValePaths.Road(c);
                if(road&&wall)throw new InvalidOperationException("Obstructed lane "+c);
                var go=(GameObject)PrefabUtility.InstantiatePrefab(map.CellPrefab.gameObject,map.CellsRoot);
                var tile=go.GetComponent<HexCellView>();
                go.name=(border?"Boundary ":landmark==2?"Spring ":wall?"Ruin ":road?"Lane ":"Field ")+c;
                tile.SetCoordinate(c);
                go.transform.localPosition=c.ToLocalPosition(map.Spacing);
                tile.SetRadius(map.Spacing*.55f);
                tile.SetWall(wall);
                tile.SetWallShape(border?.18f:landmark==1?.43f:0,1.5f);
                tile.SetBuildableFloor(!wall&&!road);
                tile.SetSurface(wall?Key_HexTerrainSurfacePP.Rock:road?Key_HexTerrainSurfacePP.Dirt:Key_HexTerrainSurfacePP.Grass,null);
                HexTerrainAuthoring.Apply(tile);
            }
            foreach(var portal in Object.FindObjectsByType<HexEnemyPortal>(FindObjectsSortMode.None))
            {
                var cell=ValePaths.Gates[(int)portal.Id];
                portal.Configure(portal.Id,cell,portal.GetComponent<SpriteRenderer>(),new Color(1,.82f,.55f));
                portal.transform.position=map.CellsRoot.TransformPoint(cell.ToLocalPosition(map.Spacing,HexColumnMeshBuilder.TopDatum+.04f));
                PrefabUtility.RecordPrefabInstancePropertyModifications(portal);
                PrefabUtility.RecordPrefabInstancePropertyModifications(portal.transform);
            }
            var cam=Camera.main;
            cam.orthographicSize=Mathf.Max(16.9f,22.9f/cam.aspect)*map.Spacing;
            cam.transform.position=map.CellsRoot.TransformPoint(new Vector3(0,HexColumnMeshBuilder.TopDatum,5*map.Spacing))-cam.transform.forward*55;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.053f,.13f,.125f);
            ValeUIBuilder.Build();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new System.IO.IOException(Path);
        }
    }
}