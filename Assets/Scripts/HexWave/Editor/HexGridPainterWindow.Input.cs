using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NangClicker.HexWave.Editor
{
    public sealed partial class HexGridPainterWindow
    {
        private HexCoordinate? canvasHoveredCell,sceneHoveredCell;
        private int hoveredSceneView;
        private bool sceneRightPending;
        private Vector2 sceneRightStart;
        private HexCoordinate sceneRightCell;
        private int sceneRightView;

        private void StartPaint(HexCoordinate coordinate,int button)
        {
            EndStroke();
            erasing=button==1;strokeButton=button;
            BeginStroke();PaintArea(coordinate);
        }
        private void EraseAt(HexCoordinate coordinate)
        {
            if(layer==Layer.Surface)return;
            RemoveInitialTurret(coordinate);
            if(layer==Layer.Turrets)return;
            if(cells.TryGetValue(coordinate,out var cell)&&cell!=null)
            {
                Undo.DestroyObjectImmediate(cell.gameObject);cells.Remove(coordinate);
                geometryChanged=changed=true;
            }
        }
        private void RotateTurretOrBrush(HexCoordinate coordinate)
        {
            if(Application.isPlaying||manager==null||layer!=Layer.Turrets)return;
            var layout=Layout;bool rotated=false;
            if(layout!=null)foreach(var entry in layout.Entries)
            {
                if(entry.cell!=coordinate)continue;
                var next=entry;next.direction=(entry.direction+1)%6;
                Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Rotate hovered turret");
                Undo.RecordObject(layout,"Rotate hovered turret");layout.SetEntry(next);
                Undo.FlushUndoRecordObjects();Undo.CollapseUndoOperations(group);
                EditorUtility.SetDirty(layout);EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
                selected=coordinate;rotated=true;break;
            }
            if(!rotated)turretDirection=(turretDirection+1)%6;
            Repaint();SceneView.RepaintAll();
        }
        private bool HandleRotationKey(Event e,HexCoordinate coordinate)
        {
            if(e.type!=EventType.KeyDown||e.keyCode!=KeyCode.E||layer!=Layer.Turrets||Application.isPlaying||
                EditorGUIUtility.editingTextField||GUIUtility.hotControl!=0||e.alt||e.control||e.command)return false;
            RotateTurretOrBrush(coordinate);e.Use();return true;
        }
        private bool HandleSceneRightErase(SceneView view,Event e,HexCoordinate coordinate)
        {
            if(layer==Layer.Surface){sceneRightPending=false;return false;}
            if(e.rawType==EventType.MouseDown&&e.button==1)
            {
                sceneRightPending=true;sceneRightStart=e.mousePosition;sceneRightCell=coordinate;
                sceneRightView=view.GetInstanceID();
                // Do not capture RMB-down: Unity retains its native fly/navigation gesture.
            }
            if(sceneRightPending&&e.rawType==EventType.KeyDown)sceneRightPending=false;
            if(sceneRightPending&&e.rawType==EventType.MouseDrag&&
                Vector2.Distance(e.mousePosition,sceneRightStart)>4)sceneRightPending=false;
            if(e.rawType==EventType.MouseUp&&e.button==1)
            {
                bool click=sceneRightPending&&sceneRightView==view.GetInstanceID()&&
                    Vector2.Distance(e.mousePosition,sceneRightStart)<=4;
                sceneRightPending=false;
                if(click){StartPaint(sceneRightCell,1);EndStroke();e.Use();return true;}
            }
            return false;
        }
    }
}
