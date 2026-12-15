using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NangClicker.HexWave.Editor
{
    public static class GroveScene
    {
        public const string Path = "Assets/Scenes/S_ArcaneGrove.unity";

        [MenuItem("Tools/Arcane Grove/Create scene from Eclipse")]
        public static void Build()
        {
            if (Application.isPlaying || SceneManager.GetActiveScene().isDirty ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(Path))
                throw new InvalidOperationException("Save open work first. Existing Grove scenes are never replaced.");
            if (!AssetDatabase.CopyAsset("Assets/Scenes/S_Eclipse.unity", Path))
                throw new System.IO.IOException(Path);

            var scene = EditorSceneManager.OpenScene(Path);
            var map = Object.FindFirstObjectByType<HexWaveManager>();
            map.gameObject.name = "The Grove";
            foreach (var tile in map.CellsRoot.GetComponentsInChildren<HexCellView>(true))
            {
                bool road = GrovePaths.Road(tile.Coordinate);
                if (tile.IsWall && road) throw new InvalidOperationException("Wall on path " + tile.name);
                if (tile.IsWall || tile.IsBuildableFloor == !road) continue;
                tile.SetBuildableFloor(!road);
                tile.SetSurface(road ? Key_HexTerrainSurfacePP.Dirt : Key_HexTerrainSurfacePP.Grass,null);
                HexTerrainAuthoring.Apply(tile);
            }

            var player = Object.FindFirstObjectByType<HexPlayerMotor>(FindObjectsInactive.Include);
            var spawn = HexCoordinate.FromAxial(-3,1);
            var config = new SerializedObject(player);
            var cell = config.FindProperty("spawnCell");
            cell.FindPropertyRelative("a").intValue = spawn.A;
            cell.FindPropertyRelative("b").intValue = spawn.B;
            cell.FindPropertyRelative("c").intValue = spawn.C;
            config.ApplyModifiedPropertiesWithoutUndo();
            player.transform.position = map.CellsRoot.TransformPoint(spawn.ToLocalPosition(map.Spacing,HexColumnMeshBuilder.TopDatum));
            // Only the existing character art is needed. Input and collision belong to GroveMage.
            foreach (var behaviour in player.GetComponents<MonoBehaviour>())
            {
                behaviour.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(behaviour);
            }
            player.GetComponent<CharacterController>().enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.GetComponent<CharacterController>());
            player.gameObject.SetActive(true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.gameObject);
            var mage = map.gameObject.AddComponent<GroveMage>();
            mage.AssignArt();
            EditorUtility.SetDirty(mage);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException(Path);
        }
    }
}