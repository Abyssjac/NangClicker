using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NangClicker.HexWave.Editor
{
    public sealed partial class HexGridPainterWindow
    {
        [SerializeField] private HexTurretLayoutPreset preset;

        private void DrawPresets()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Layout preset",EditorStyles.boldLabel);
            preset=(HexTurretLayoutPreset)EditorGUILayout.ObjectField(preset,typeof(HexTurretLayoutPreset),false);
            using(new EditorGUI.DisabledScope(Application.isPlaying))
            {
                using(new EditorGUI.DisabledScope(preset==null))
                {
                    if(GUILayout.Button("Load preset"))LoadPreset();
                    if(GUILayout.Button("Verify preset on map"))Debug.Log(HexLayoutVerifier.Verify(manager,preset));
                    if(GUILayout.Button("Overwrite preset")&&EditorUtility.DisplayDialog("Overwrite layout?",preset.name,"Replace towers","Cancel"))
                        SavePreset(preset);
                }
                if(GUILayout.Button("Save as preset"))
                {
                    var path=EditorUtility.SaveFilePanelInProject("Save layout","TurretLayout_New","asset","Select a new file.");
                    if(string.IsNullOrEmpty(path))return;
                    if(AssetDatabase.LoadMainAssetAtPath(path)!=null){ShowNotification(new GUIContent("Use Overwrite for an existing preset"));return;}
                    preset=CreateInstance<HexTurretLayoutPreset>();
                    preset.displayName=System.IO.Path.GetFileNameWithoutExtension(path);
                    preset.activationCell=selected;
                    preset.activationRotation=turretDirection;
                    var player=FindFirstObjectByType<HexPlayerMotor>();
                    if(player!=null)preset.suggestedPlayerCell=player.SpawnCell;
                    AssetDatabase.CreateAsset(preset,path);
                    SavePreset(preset);
                }
                EditorGUILayout.HelpBox("New presets use the selected cell and placement direction for the test pulse. Edit them on the asset.",MessageType.None);
            }
        }
        private void LoadPreset()
        {
            var used=new HashSet<HexCoordinate>();
            var player=FindFirstObjectByType<HexPlayerMotor>();
            var enemy=manager.GetComponent<HexEnemyManager>();
            foreach(var t in preset.entries)
            {
                if(!used.Add(t.cell)||ResolveTurret(t.buildable)==null||!cells.TryGetValue(t.cell,out var tile)||
                   !tile.IsBuildableFloor||tile.IsWall||(player!=null&&player.SpawnCell==t.cell)||
                   (t.cell==HexCoordinate.Origin&&(enemy==null||!enemy.IsManualSandbox)))
                {ShowNotification(new GUIContent("Invalid placement at "+t.cell));return;}
            }
            var target=Layout!=null?Layout:Undo.AddComponent<HexInitialTurretLayout>(manager.gameObject);
            Undo.RecordObject(target,"Load turret preset");
            foreach(var t in new List<HexInitialTurret>(target.Entries))target.RemoveEntry(t.cell);
            foreach(var t in preset.entries)target.SetEntry(t);
            EditorUtility.SetDirty(target);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            SceneView.RepaintAll();Repaint();
        }
        private void SavePreset(HexTurretLayoutPreset target)
        {
            Undo.RecordObject(target,"Save turret preset");
            target.entries.Clear();
            if(Layout!=null)target.entries.AddRange(Layout.Entries);
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssetIfDirty(target);
        }
    }
}
