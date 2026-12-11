using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NangClicker.HexWave.Editor
{
    public sealed partial class HexGridPainterWindow
    {
        private Dictionary<Key_HexBuildablePP,HexBuildableProperty> turretDefinitions;
        private void OnProjectChange(){turretDefinitions=null;Repaint();}
        private HexBuildableProperty ResolveTurret(Key_HexBuildablePP key)
        {
            if(turretDefinitions==null)
            {
                turretDefinitions=new Dictionary<Key_HexBuildablePP,HexBuildableProperty>();
                foreach(var guid in AssetDatabase.FindAssets("t:HexBuildableProperty"))
                {
                    var data=AssetDatabase.LoadAssetAtPath<HexBuildableProperty>(AssetDatabase.GUIDToAssetPath(guid));
                    if(data!=null&&data.kind==HexBuildableKind.Turret)turretDefinitions[data.EnumKey]=data;
                }
            }
            turretDefinitions.TryGetValue(key,out var result);return result;
        }
        private void RemoveInitialTurret(HexCoordinate cell)
        {
            var layout=Layout;if(layout==null)return;
            Undo.RecordObject(layout,"Remove initial turret");
            if(layout.RemoveEntry(cell)){EditorUtility.SetDirty(layout);changed=true;}
        }
        private void PaintTurret(HexCoordinate coordinate,HexCellView cell)
        {
            if(cell==null||!cell.IsBuildableFloor||cell.IsWall||ResolveTurret(turretBrush)==null)return;
            var enemy=manager.GetComponent<HexEnemyManager>();
            if(coordinate==HexCoordinate.Origin&&(enemy==null||!enemy.IsManualSandbox))return;
            foreach(var player in FindObjectsByType<HexPlayerMotor>(FindObjectsSortMode.None))
                if(player.gameObject.scene==manager.gameObject.scene&&player.SpawnCell==coordinate)return;
            var layout=Layout;
            if(layout==null)layout=Undo.AddComponent<HexInitialTurretLayout>(manager.gameObject);
            Undo.RecordObject(layout,"Paint initial turret");
            layout.SetEntry(new HexInitialTurret{cell=coordinate,buildable=turretBrush,direction=turretDirection});
            EditorUtility.SetDirty(layout);changed=true;
        }
        private void DrawInitialTurrets(Rect rect,float radius)
        {
            var layout=Layout;if(layout==null)return;
            foreach(var entry in layout.Entries)
            {
                var data=ResolveTurret(entry.buildable);if(data==null)continue;
                var p=canvas.ToScreen(Plane(entry.cell,manager.Spacing),rect,BaseScale)-rect.position;
                if(!rect.size.Equals(Vector2.zero)&&(p.x<-radius||p.y<-radius||p.x>rect.width+radius||p.y>rect.height+radius))continue;
                var definition=ResolveDefinition(data.turret);if(definition==null)continue;
                Handles.color=data.color;Handles.DrawSolidDisc(p,Vector3.forward,radius*0.30f);
                DrawCanvasPorts(p,radius,definition.inputs,entry.direction,true);
                DrawCanvasPorts(p,radius,definition.outputs,entry.direction,false);
                if(radius>16)GUI.Label(new Rect(p.x-10,p.y-10,38,22),HexTurretVisualManager.Symbol(definition),EditorStyles.whiteLabel);
                if(entry.cell==selected)DrawTurretRange(rect,entry,definition);
            }
        }
        private static HexTurretProperty ResolveDefinition(Key_HexTurretPP key)
        {
            foreach(var guid in AssetDatabase.FindAssets("t:HexTurretProperty"))
            {var p=AssetDatabase.LoadAssetAtPath<HexTurretProperty>(AssetDatabase.GUIDToAssetPath(guid));if(p!=null&&p.EnumKey==key)return p;}
            return null;
        }
        private static void DrawCanvasPorts(Vector2 center,float radius,int[] ports,int rotation,bool input)
        {
            Handles.color=input?new Color(1,0.6f,0.17f):new Color(0.18f,1,0.88f);
            foreach(int d in ports)
            {
                var axis=Plane(HexCoordinate.GetNeighborDirection(d).Rotate(rotation),1).normalized;
                var side=new Vector2(-axis.y,axis.x);
                var start=center+axis*radius*(input?0.90f:0.24f);var end=center+axis*radius*(input?0.30f:0.90f);
                var back=(start-end).normalized*radius*0.22f;
                Handles.DrawAAPolyLine(2,start,end,end+back+side*radius*0.12f,end,end+back-side*radius*0.12f);
            }
        }
        private void DrawInitialTurretsInScene()
        {
            if(Layout==null)return;
            foreach(var entry in Layout.Entries)
            {
                if(!cells.TryGetValue(entry.cell,out var tile))continue;
                var data=ResolveTurret(entry.buildable);if(data==null)continue;
                var definition=ResolveDefinition(data.turret);if(definition==null)continue;
                var center=tile.SurfacePoint+manager.CellsRoot.up*0.12f;
                Handles.color=data.color;Handles.CylinderHandleCap(0,center,manager.CellsRoot.rotation*Quaternion.Euler(90,0,0),manager.Spacing*0.4f,EventType.Repaint);
                for(int kind=0;kind<2;kind++)foreach(int d in kind==0?definition.inputs:definition.outputs)
                {
                    bool input=kind==0;
                    var axis=manager.CellsRoot.TransformDirection(HexCoordinate.GetNeighborDirection(d).Rotate(entry.direction).ToLocalPosition(1).normalized);
                    Handles.color=input?new Color(1,0.6f,0.17f):new Color(0.18f,1,0.88f);
                    var start=center+axis*manager.Spacing*(input?0.6f:0.12f);
                    var tip=center+axis*manager.Spacing*(input?0.18f:0.6f);
                    Handles.DrawAAPolyLine(3,start,tip);
                    Handles.ConeHandleCap(0,tip,Quaternion.LookRotation(tip-start),manager.Spacing*0.13f,EventType.Repaint);
                }
                Handles.Label(center+Vector3.up*0.5f,definition.displayName+" / "+entry.direction);
            }
        }
        private void DrawTurretRange(Rect rect,HexInitialTurret entry,HexTurretProperty data)
        {
            if(data.cannonEffect==HexCannonEffect.Attraction)return;
            var blocked=new HashSet<HexCoordinate>();foreach(var e in Layout.Entries)blocked.Add(e.cell);
            var world=new HexWaveWorld(c=>cells.TryGetValue(c,out var tile)&&!tile.IsWall&&!blocked.Contains(c),null,null);
            HexTurretWaveProperty shape=null;
            foreach(var guid in AssetDatabase.FindAssets("t:HexTurretWaveProperty"))
            {var value=AssetDatabase.LoadAssetAtPath<HexTurretWaveProperty>(AssetDatabase.GUIDToAssetPath(guid));if(value!=null&&value.EnumKey==data.wave){shape=value;break;}}
            if(shape==null)return;
            for(int i=0;i<data.outputs.Length;i++)
            {
                var origin=entry.cell+HexCoordinate.GetNeighborDirection(data.outputs[i]).Rotate(entry.direction);
                int direction=0;for(int r=0;r<6;r++)if(HexCoordinate.GetNeighborDirection(1).Rotate(r)==HexCoordinate.GetNeighborDirection(data.outputs[i]).Rotate(entry.direction))direction=r;
                foreach(var cell in shape.ResolveCells(world,origin,direction,data.propagationLength))
                {
                    var p=canvas.ToScreen(Plane(cell,manager.Spacing),rect,BaseScale)-rect.position;
                    Handles.color=new Color(0.2f,0.9f,1,0.55f);Handles.DrawAAPolyLine(2,HexPoints(p,BaseScale*canvas.zoom*manager.Spacing*0.48f));
                }
            }
        }
    }
}
