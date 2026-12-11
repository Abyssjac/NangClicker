using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace NangClicker.HexWave
{
    /// <summary>V toggles placed ranges. Build previews remain visible independently. Queries the physics shape resolver.</summary>
    [DefaultExecutionOrder(120),DisallowMultipleComponent,RequireComponent(typeof(HexWaveManager))]
    public sealed class HexTurretRangeRenderer : MonoBehaviour
    {
        [SerializeField] private bool showRanges;
        [SerializeField] private Material overlayMaterial;
        private HexWaveManager map;
        private Mesh hexMesh;
        private Material material;
        private bool ownsMaterial,dirty=true,hasBuildPreview;
        private HexTurretProperty buildData;
        private HexCoordinate buildCell;
        private int buildDirection,wallVersion=-1,turretVersion=-1;
        private bool buildValid;
        private HexCoordinate? hovered;
        private double refreshAt;
        private MaterialPropertyBlock properties;
        private struct Coverage {public bool selected,invalid,path,end;public int direction;}
        private sealed class Marker
        {
            public GameObject root;
            public MeshRenderer fill;
            public LineRenderer outline,arrow;
            public HexCoordinate cell;
        }
        private readonly Dictionary<HexCoordinate,Coverage> coverage=new Dictionary<HexCoordinate,Coverage>();
        private readonly List<Marker> markers=new List<Marker>();
        public bool ShowRanges=>showRanges;
        public int VisibleCellCount=>coverage.Count;

        private void Awake()
        {
            map=GetComponent<HexWaveManager>();properties=new MaterialPropertyBlock();
            if(overlayMaterial!=null)material=overlayMaterial;
            else
            {
                var shader=Shader.Find("NangClicker/Hex Spell Overlay");
                if(shader!=null){material=new Material(shader){name="Turret Range Overlay"};ownsMaterial=true;}
            }
            hexMesh=new Mesh{name="Turret range hex"};
            var vertices=new Vector3[7];var colors=new Color[7];var triangles=new int[18];
            colors[0]=Color.white;
            for(int i=0;i<6;i++)
            {
                float angle=i*Mathf.PI/3;
                vertices[i+1]=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))/Mathf.Sqrt(3);
                colors[i+1]=Color.white;triangles[i*3]=0;triangles[i*3+1]=i+1;triangles[i*3+2]=(i+1)%6+1;
            }
            hexMesh.vertices=vertices;hexMesh.colors=colors;hexMesh.triangles=triangles;hexMesh.RecalculateBounds();
        }

        private void Update()
        {
            if(!SpellManager.EditingText()&&Input.GetKeyDown(KeyCode.V))SetVisible(!showRanges);
        }
        private void OnEnable()=>dirty=true;
        public void SetVisible(bool value){showRanges=value;dirty=true;}
        public void ShowBuildPreview(HexTurretProperty data,HexCoordinate cell,int direction,bool valid)
        {
            if(!hasBuildPreview||buildData!=data||buildCell!=cell||buildDirection!=direction||buildValid!=valid)dirty=true;
            hasBuildPreview=data!=null;buildData=data;buildCell=cell;buildDirection=direction;buildValid=valid;
        }
        public void HideBuildPreview(){if(hasBuildPreview)dirty=true;hasBuildPreview=false;}

        private void LateUpdate()
        {
            if(map.World==null||material==null)return;
            if(!showRanges&&!hasBuildPreview){HideMarkers();coverage.Clear();return;}
            var camera=Camera.main;
            if(showRanges&&!hasBuildPreview&&camera!=null&&!HexSandboxController.IsPointerOverUI(Input.mousePosition)&&
                !HexSpellTestUI.IsPointerOverPanel(Input.mousePosition)&&
                !(EventSystem.current!=null&&EventSystem.current.IsPointerOverGameObject()))
            {
                HexCoordinate? next=null;
                if(map.TryRaycastCell(camera.ScreenPointToRay(Input.mousePosition),out var tile,out _)&&
                    map.World.Turrets.TryGet(tile.Coordinate,out _))next=tile.Coordinate;
                if(next!=hovered){hovered=next;dirty=true;}
            }
            if(dirty||map.World.WallVersion!=wallVersion||map.World.Turrets.Version!=turretVersion||Time.unscaledTimeAsDouble>=refreshAt)
                RefreshRanges();
            foreach(var marker in markers)
            {
                if(!marker.root.activeSelf)continue;
                if(!map.TryGetSurfacePoint(marker.cell,out var point)){marker.root.SetActive(false);continue;}
                marker.root.transform.SetPositionAndRotation(point+map.CellsRoot.up*0.085f,map.CellsRoot.rotation);
                marker.root.transform.localScale=Vector3.one*map.Spacing*0.97f;
            }
        }

        private void RefreshRanges()
        {
            dirty=false;wallVersion=map.World.WallVersion;turretVersion=map.World.Turrets.Version;
            refreshAt=Time.unscaledTimeAsDouble+0.2;coverage.Clear();
            if(showRanges)foreach(var state in map.World.Turrets.States.Values)
                Gather(state.Data,state.Cell,state.Direction,!hasBuildPreview&&hovered==state.Cell,true);
            if(hasBuildPreview)Gather(buildData,buildCell,buildDirection,true,buildValid);
            int index=0;
            foreach(var pair in coverage)
            {
                if(!map.TryGetCell(pair.Key,out _))continue;
                if(index==markers.Count)markers.Add(CreateMarker());
                var marker=markers[index++];var item=pair.Value;marker.cell=pair.Key;marker.root.SetActive(true);
                var color=item.invalid?new Color(1,0.24f,0.2f):new Color(0.18f,0.76f,1);
                color.a=item.selected?0.27f:hovered.HasValue||hasBuildPreview?0.035f:0.09f;
                properties.SetColor("_BaseColor",color);marker.fill.SetPropertyBlock(properties);
                color.a=item.selected?0.9f:0.3f;marker.outline.startColor=marker.outline.endColor=color;
                marker.outline.widthMultiplier=item.end?0.035f:item.selected?0.022f:0.012f;
                marker.arrow.enabled=item.path&&!item.invalid;
                if(marker.arrow.enabled)
                {
                    var axis=HexCoordinate.GetNeighborDirection(1).Rotate(item.direction).ToLocalPosition(1).normalized;
                    var side=Vector3.Cross(Vector3.up,axis);var tip=axis*0.25f+Vector3.up*0.015f;
                    marker.arrow.SetPosition(0,-axis*0.2f+Vector3.up*0.015f);marker.arrow.SetPosition(1,tip);
                    marker.arrow.SetPosition(2,tip-axis*0.12f+side*0.08f);marker.arrow.SetPosition(3,tip);
                    marker.arrow.SetPosition(4,tip-axis*0.12f-side*0.08f);
                    marker.arrow.startColor=marker.arrow.endColor=color;
                }
            }
            for(int i=index;i<markers.Count;i++)markers[i].root.SetActive(false);
        }

        private void Gather(HexTurretProperty data,HexCoordinate cell,int direction,bool selected,bool valid)
        {
            if(data==null)return;
            if(data.cannonEffect==HexCannonEffect.Attraction)
            {
                foreach(var item in HexAttractionWorld.ResolveRegion(map.World,cell,data.attractionRadius))
                    Add(item.Key,new Coverage{selected=selected,invalid=!valid});
                return;
            }
            var shape=map.GetTurretWave(data.wave);if(shape==null)return;
            for(int output=0;output<data.outputs.Length;output++)
            {
                var axis=HexCoordinate.GetNeighborDirection(data.outputs[output]).Rotate(direction);
                int rotation=HexTurretWorld.DirectionOf(axis);var origin=cell+axis;
                var cells=shape.ResolveCells(map.World,origin,rotation,data.propagationLength,cell);
                bool path=shape.shape==HexTurretWaveShape.SinglePath;
                for(int i=0;i<cells.Count;i++)Add(cells[i],new Coverage{selected=selected,invalid=!valid,
                    path=path,direction=rotation,end=path&&i==cells.Count-1});
                if(path&&(cells.Count<data.propagationLength||shape.IsDirected && map.World.IsBlocked(cells[cells.Count-1]+axis)))
                {
                    var obstacle=cells.Count==0?origin:cells[cells.Count-1]+axis;
                    bool connects=false;
                    if(map.World.Turrets.TryGet(obstacle,out var target))
                        for(int i=0;i<target.Data.inputs.Length;i++)
                            if(target.InputCell(i)==obstacle+axis.Rotate(3)&&!target.IsCooling(map.World.Time))connects=true;
                    Add(obstacle,new Coverage{selected=selected,invalid=!valid||!connects,end=true});
                }
                else if(cells.Count==0)Add(origin,new Coverage{selected=selected,invalid=true,end=true});
            }
        }
        private void Add(HexCoordinate cell,Coverage value)
        {
            if(!map.TryGetCell(cell,out _))return;
            if(coverage.TryGetValue(cell,out var prior))
            {
                if(prior.selected&&!value.selected)return;
                if(prior.selected==value.selected){value.invalid&=prior.invalid;value.end|=prior.end;}
            }
            coverage[cell]=value;
        }
        private Marker CreateMarker()
        {
            var root=new GameObject("Turret range cell",typeof(MeshFilter),typeof(MeshRenderer));root.transform.SetParent(transform,false);
            root.GetComponent<MeshFilter>().sharedMesh=hexMesh;
            var fill=root.GetComponent<MeshRenderer>();fill.sharedMaterial=material;
            fill.shadowCastingMode=ShadowCastingMode.Off;fill.receiveShadows=false;
            LineRenderer Line(string name,int count)
            {
                var go=new GameObject(name,typeof(LineRenderer));go.transform.SetParent(root.transform,false);
                var line=go.GetComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=false;
                line.positionCount=count;line.widthMultiplier=0.022f;line.shadowCastingMode=ShadowCastingMode.Off;
                return line;
            }
            var outline=Line("Range edge",7);var arrow=Line("Propagation direction",5);
            for(int i=0;i<7;i++){float angle=i*Mathf.PI/3;outline.SetPosition(i,new Vector3(Mathf.Cos(angle),0.01f,Mathf.Sin(angle))/Mathf.Sqrt(3));}
            return new Marker{root=root,fill=fill,outline=outline,arrow=arrow};
        }
        private void HideMarkers(){foreach(var marker in markers)marker.root.SetActive(false);}
        private void OnDisable(){HideMarkers();coverage.Clear();hasBuildPreview=false;}
        private void OnDestroy(){if(hexMesh!=null)Destroy(hexMesh);if(ownsMaterial&&material!=null)Destroy(material);}
    }
}
