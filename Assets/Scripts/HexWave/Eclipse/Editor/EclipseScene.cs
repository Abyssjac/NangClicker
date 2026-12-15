using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace NangClicker.HexWave.Editor
{
    public static class EclipseScene
    {
        const string Path = "Assets/Scenes/S_Eclipse.unity";

        [MenuItem("Tools/Eclipse/Create first playable scene")]
        public static void Build()
        {
            if (Application.isPlaying || SceneManager.GetActiveScene().isDirty || AssetDatabase.LoadAssetAtPath<SceneAsset>(Path))
                throw new System.InvalidOperationException("Requires a saved scene and unused S_Eclipse path.");
            if (!AssetDatabase.CopyAsset("Assets/Scenes/S_SandBox_Endgame.unity", Path))
                throw new System.IO.IOException(Path);
            var scene = EditorSceneManager.OpenScene(Path);
            var map = Object.FindFirstObjectByType<HexWaveManager>();
            var go = map.gameObject;
            go.name = "Eclipse   /   The Meridian";
            foreach(var component in go.GetComponents<MonoBehaviour>())
                component.enabled = component is HexWaveManager or HexEnemyManager or HexWaveRenderer or HexTurretVisualManager or HexShowcaseCore;
            foreach(var player in Object.FindObjectsByType<HexPlayerMotor>(FindObjectsSortMode.None))
                player.gameObject.SetActive(false);
            GameObject.Find("HexGameUI")?.SetActive(false);
            var cam = Camera.main;
            cam.GetComponent<HexOrbitCamera>().enabled = false;
            cam.orthographic = true;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 150;
            cam.orthographicSize = 10;
            if(!Object.FindFirstObjectByType<AudioListener>()) cam.gameObject.AddComponent<AudioListener>();
            foreach(var old in map.CellsRoot.GetComponentsInChildren<HexCellView>(true))
                Object.DestroyImmediate(old.gameObject);

            // Chamfered corners leave a generous apron below the three spokes.
            bool Floor(HexCoordinate c)
            {
                int x=Mathf.Abs(c.A), z=Mathf.Abs(c.A+2*c.B-5);
                return x<=10 && z<=15 && x*2+z<=29;
            }
            for(int x=-11;x<=11;x++) for(int y=-12;y<=17;y++)
            {
                var c=HexCoordinate.FromAxial(x,y);
                bool wall=!Floor(c);
                if(wall&&!Enumerable.Range(0,6).Any(d=>Floor(c.GetNeighbor(d))))continue;
                var tile=((GameObject)PrefabUtility.InstantiatePrefab(map.CellPrefab.gameObject,map.CellsRoot)).GetComponent<HexCellView>();
                tile.name="Meridian "+c;
                tile.SetCoordinate(c);
                tile.transform.localPosition=c.ToLocalPosition(map.Spacing);
                tile.SetRadius(map.Spacing*0.55f);
                tile.SetWall(wall);
                tile.SetWallShape(wall?0.16f:0,1.5f);
                bool path=EclipseRun.Road(c);
                tile.SetBuildableFloor(!wall&&!path);
                tile.SetSurface(wall?Key_HexTerrainSurfacePP.Rock:path?Key_HexTerrainSurfacePP.Dirt:Key_HexTerrainSurfacePP.Grass,null);
                HexTerrainAuthoring.Apply(tile);
            }
            foreach(var p in Object.FindObjectsByType<HexEnemyPortal>(FindObjectsSortMode.None))
            {
                var c=EclipseRun.Gates[(int)p.Id];
                p.Configure(p.Id,c,p.GetComponent<SpriteRenderer>(),new Color(1,0.82f,0.55f));
                var so=new SerializedObject(p);
                so.FindProperty("spawnRadius").intValue=0;
                so.ApplyModifiedPropertiesWithoutUndo();
                p.transform.position=map.CellsRoot.TransformPoint(c.ToLocalPosition(map.Spacing,HexColumnMeshBuilder.TopDatum+0.04f));
            }
            var run=go.AddComponent<EclipseRun>();
            run.sigils=new[]{"Outer","Runes","Core"}.Select(key=>AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/_Visuals/PlaceHolders/MagicCircles/Circle_"+key+".png")).ToArray();
            EclipseRun.Frame(map,cam);
            EditorSceneManager.SaveScene(scene);
        }
    }
}