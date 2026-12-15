using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NangClicker.HexWave
{
    [DisallowMultipleComponent,RequireComponent(typeof(HexWaveManager))]
    public sealed class HexTurretVisualManager : MonoBehaviour
    {
        private sealed class View
        {
            public GameObject root;
            public Renderer[] bodies;
            public bool[] cores;
            public LineRenderer[] ports;
            public TMP_Text label;
            public HexTurretState state;
            public int direction;
        }
        private readonly Dictionary<HexCoordinate,View> views=new Dictionary<HexCoordinate,View>();
        private readonly List<HexCoordinate> removed=new List<HexCoordinate>();
        private HexWaveManager map;
        private HexBuildManager builder;
        public bool HideLabels {get;set;}
        [Range(0,3)] public float outlineWidth=1.5f;
        public Color outlineColor=new Color(0.055f,0.09f,0.15f);
        private Material bodyMaterial, lineMaterial;
        private MaterialPropertyBlock properties;

        private void Awake()
        {
            map=GetComponent<HexWaveManager>();
            builder=GetComponent<HexBuildManager>();
            properties=new MaterialPropertyBlock();
            bodyMaterial=new Material(Resources.Load<Shader>("HexTurretToon"));
            lineMaterial=new Material(Shader.Find("NangClicker/Hex Spell Overlay"));
        }

        private void LateUpdate()
        {
            if(map.World==null)return;
            bodyMaterial.SetFloat("_OutlineWidth",outlineWidth);
            bodyMaterial.SetColor("_OutlineColor",outlineColor);
            removed.Clear();
            foreach(var pair in views)
                if(!map.World.Turrets.TryGet(pair.Key,out var state)||state!=pair.Value.state)removed.Add(pair.Key);
            foreach(var cell in removed){Destroy(views[cell].root);views.Remove(cell);}
            foreach(var pair in map.World.Turrets.States)
            {
                var state=pair.Value;
                if(views.TryGetValue(pair.Key,out var prior) && prior.direction!=state.Direction)
                {Destroy(prior.root);views.Remove(pair.Key);}
                if(!views.TryGetValue(pair.Key,out var view)){view=Create(state);views.Add(pair.Key,view);}
                if(!map.TryGetSurfacePoint(pair.Key,out var point))continue;
                view.root.transform.SetPositionAndRotation(point+Vector3.up*0.045f,map.CellsRoot.rotation);
                view.root.transform.localScale=Vector3.one*map.Spacing;
                bool cooling=state.IsBroken;
                var color=cooling?new Color(0.42f,0.11f,0.19f):state.Data.color;
                float flash=Mathf.Clamp01(1-(float)(map.World.Time-state.LastOutputTime)/0.22f);
                float received=Mathf.Clamp01(1-(float)(map.World.Time-state.LastInputTime)/0.23f);
                float charge=state.Data.kind==HexTurretKind.Cannon?(float)(state.StoredEnergy/state.Data.requiredEnergy):0;
                float repair=builder!=null?builder.RepairProgress(state):0;
                float pulse=state.EffectActive?0.9f+0.4f*Mathf.Sin(Time.time*5):0;
                for(int j=0;j<view.bodies.Length;j++)
                {
                    bool core=view.cores[j];
                    var tint=j==0?new Color(0.18f,0.22f,0.3f):core?Color.Lerp(color,Color.white,0.34f):color;
                    if(cooling)tint=Color.Lerp(Color.Lerp(tint,Color.gray,0.7f)*0.55f,tint,repair);
                    properties.SetColor("_BaseColor",tint);
                    properties.SetFloat("_Glow",cooling?repair:core?charge+received+flash*2+pulse:flash*0.3f);
                    view.bodies[j].SetPropertyBlock(properties);
                }
                view.label.enabled=!HideLabels;
                if (!HideLabels)
                {
                    string symbol=Symbol(state.Data);
                    view.label.text=state.Data.kind==HexTurretKind.Cannon?
                        $"{symbol}  {state.StoredEnergy:0.0} / {state.Data.requiredEnergy:0.0}"+
                        "":
                        cooling?$"{symbol}  {state.CooldownUntil-map.World.Time:0.0}s":
                        state.Collected>0?$"{symbol}  [{state.Collected}]":symbol;
                    view.label.text = cooling ? symbol + " BROKEN\n<size=75%>Select same type to repair</size>" :
                        view.label.text + $"\n<size=75%>DUR {state.UsesLeft}/{state.Data.uses}" + (state.EffectActive ? " · ATTRACTING" : "") + "</size>";
                    view.label.color=cooling?new Color(1,0.40f,0.48f):Color.white;
                }
                for(int i=0;i<view.ports.Length;i++)
                {
                    bool input=i<state.Data.inputs.Length;
                    Color portColor=cooling?new Color(1,0.25f,0.35f):input?new Color(1,0.60f,0.17f):new Color(0.18f,1,0.88f);
                    view.ports[i].startColor=view.ports[i].endColor=Color.Lerp(portColor,Color.white,input?received:flash);
                    view.ports[i].widthMultiplier=0.045f+0.035f*(input?received:flash);
                }
            }
        }

        private View Create(HexTurretState state)
        {
            var view=new View{root=new GameObject(state.Data.displayName),state=state,direction=state.Direction};
            view.root.transform.SetParent(transform,false);
            var bodies=new List<Renderer>();
            bodies.Add(Part(view.root.transform,"Plinth",PrimitiveType.Cylinder,new Vector3(0,0.06f,0),new Vector3(0.65f,0.06f,0.65f)));
            var kind=state.Data.kind;
            if(kind==HexTurretKind.RotaryRouter)
            {
                bodies.Add(Part(view.root.transform,"Rotor drum",PrimitiveType.Cylinder,Vector3.up*0.28f,new Vector3(0.48f,0.16f,0.48f)));
                for(int i=0;i<6;i++)
                {
                    var radial=HexCoordinate.GetNeighborDirection(i).ToLocalPosition(1).normalized;
                    bodies.Add(Part(view.root.transform,"Rotor tooth",PrimitiveType.Cube,radial*0.24f+Vector3.up*0.45f,new Vector3(0.11f,0.08f,0.11f)));
                }
                var axis=HexCoordinate.GetNeighborDirection(state.Data.outputs[0]).Rotate(state.Direction).ToLocalPosition(1).normalized;
                var nozzle=Part(view.root.transform,"Rotating outlet",PrimitiveType.Cube,axis*0.28f+Vector3.up*0.5f,new Vector3(0.17f,0.17f,0.5f));
                nozzle.transform.localRotation=Quaternion.LookRotation(axis,Vector3.up);bodies.Add(nozzle);
            }
            else if(kind==HexTurretKind.Amplifier)
            {
                bodies.Add(Part(view.root.transform,"Amplifier core",PrimitiveType.Sphere,new Vector3(0,0.34f,0),Vector3.one*0.38f));
                bodies.Add(Part(view.root.transform,"Lower plate",PrimitiveType.Cylinder,Vector3.up*0.16f,new Vector3(0.48f,0.035f,0.48f)));
                bodies.Add(Part(view.root.transform,"Crown",PrimitiveType.Cylinder,new Vector3(0,0.59f,0),new Vector3(0.48f,0.035f,0.48f)));
            }
            else if(kind==HexTurretKind.Reservoir)
                for(int i=0;i<3;i++)bodies.Add(Part(view.root.transform,"Storage ring",PrimitiveType.Cylinder,new Vector3(0,0.18f+i*0.17f,0),new Vector3(0.42f,0.055f,0.42f)));
            else if(kind==HexTurretKind.Splitter||kind==HexTurretKind.Merger)
            {
                bodies.Add(Part(view.root.transform,"Junction",PrimitiveType.Cube,new Vector3(0,0.26f,0),new Vector3(0.28f,0.26f,0.28f)));
                var ports=kind==HexTurretKind.Splitter?state.Data.outputs:state.Data.inputs;
                foreach(int d in ports){
                    var axis=HexCoordinate.GetNeighborDirection(d).Rotate(state.Direction).ToLocalPosition(1).normalized;
                    var arm=Part(view.root.transform,"Branch",PrimitiveType.Cube,axis*0.19f+Vector3.up*0.33f,new Vector3(0.12f,0.12f,0.31f));
                    arm.transform.localRotation=Quaternion.LookRotation(axis);bodies.Add(arm);
                    bodies.Add(Part(view.root.transform,"Branch node",PrimitiveType.Sphere,axis*0.28f+Vector3.up*0.35f,Vector3.one*0.18f));
                }
            }
            else if(kind==HexTurretKind.Cannon && state.Data.cannonEffect==HexCannonEffect.Attraction)
            {
                for(int i=0;i<3;i++) bodies.Add(Part(view.root.transform,"Funnel ring",PrimitiveType.Cylinder,new Vector3(0,0.17f+i*0.15f,0),new Vector3(0.29f+i*0.13f,0.035f,0.29f+i*0.13f)));
                bodies.Add(Part(view.root.transform,"Gravity core",PrimitiveType.Sphere,Vector3.up*0.62f,Vector3.one*0.20f));
            }
            else if(kind==HexTurretKind.Cannon)
            {
                bodies.Add(Part(view.root.transform,"Cannon housing",PrimitiveType.Cube,new Vector3(0,0.28f,0),new Vector3(0.40f,0.28f,0.4f)));
                var axis=HexCoordinate.GetNeighborDirection(state.Data.outputs[0]).Rotate(state.Direction).ToLocalPosition(1).normalized;
                var barrel=Part(view.root.transform,"Wave barrel",PrimitiveType.Cube,axis*0.22f+Vector3.up*0.41f,new Vector3(0.19f,0.19f,0.58f));
                barrel.transform.localRotation=Quaternion.LookRotation(axis,Vector3.up);
                bodies.Add(barrel);
                var muzzle=Part(view.root.transform,"Muzzle",PrimitiveType.Cube,axis*0.47f+Vector3.up*0.41f,new Vector3(0.27f,0.25f,0.16f));
                muzzle.transform.localRotation=barrel.transform.localRotation;bodies.Add(muzzle);
                bodies.Add(Part(view.root.transform,"Charge core",PrimitiveType.Sphere,Vector3.up*0.53f,Vector3.one*0.22f));
            }
            else
            {
                var core=Part(view.root.transform,"Turning prism",PrimitiveType.Cube,new Vector3(0,0.32f,0),new Vector3(0.33f,0.4f,0.33f));
                core.transform.localRotation=Quaternion.Euler(0,45,0);bodies.Add(core);
            }
            view.bodies=bodies.ToArray();
            view.cores=bodies.ConvertAll(r=>r.name.Contains("core")||r.name=="Branch node"||r.name=="Rotating outlet").ToArray();
            int count=state.Data.inputs.Length+(state.Data.cannonEffect==HexCannonEffect.Attraction?0:state.Data.outputs.Length);
            view.ports=new LineRenderer[count];
            for(int i=0;i<count;i++)
            {
                bool input=i<state.Data.inputs.Length;
                int d=input?state.Data.inputs[i]:state.Data.outputs[i-state.Data.inputs.Length];
                var axis=HexCoordinate.GetNeighborDirection(d).Rotate(state.Direction).ToLocalPosition(1).normalized;
                var side=Vector3.Cross(Vector3.up,axis);
                var obj=new GameObject(input?"Input":"Output",typeof(LineRenderer));
                obj.transform.SetParent(view.root.transform,false);
                var line=view.ports[i]=obj.GetComponent<LineRenderer>();
                line.sharedMaterial=lineMaterial;line.useWorldSpace=false;line.widthMultiplier=0.045f;line.positionCount=5;
                var start=axis*(input?0.60f:0.13f)+Vector3.up*0.13f;
                var tip=axis*(input?0.15f:0.61f)+Vector3.up*0.13f;
                var back=(start-tip).normalized;
                line.SetPosition(0,start);line.SetPosition(1,tip);line.SetPosition(2,tip+back*0.15f+side*0.08f);
                line.SetPosition(3,tip);line.SetPosition(4,tip+back*0.15f-side*0.08f);
            }
            var label=new GameObject("Turret status",typeof(TextMeshPro),typeof(HexFacingCamera));
            label.transform.SetParent(view.root.transform,false);label.transform.localPosition=Vector3.up*0.85f;
            view.label=label.GetComponent<TextMeshPro>();view.label.font=TMP_Settings.defaultFontAsset;
            view.label.fontSize=2.5f;view.label.alignment=TextAlignmentOptions.Center;
            view.label.rectTransform.sizeDelta=new Vector2(2.8f,0.65f);
            return view;
        }

        public static string Symbol(HexTurretProperty data)
        {
            if(data==null)return "?";
            if(data.kind==HexTurretKind.RotaryRouter)return "R";
            if(data.EnumKey==Key_HexTurretPP.WideSplitter)return "Y";
            if(data.EnumKey==Key_HexTurretPP.OmniSplitter)return "S5";
            if(data.cannonEffect==HexCannonEffect.Attraction)return "G";
            if(data.kind==HexTurretKind.Cannon)return data.wave==Key_HexTurretWavePP.Fan?"F":data.wave==Key_HexTurretWavePP.Ring?"O":"W";
            return data.kind==HexTurretKind.Amplifier?"A":data.kind==HexTurretKind.Redirector?"T":
                data.kind==HexTurretKind.Splitter?"S":data.kind==HexTurretKind.Merger?"M":"B";
        }
        private Renderer Part(Transform parent,string name,PrimitiveType type,Vector3 position,Vector3 size)
        {
            var part=GameObject.CreatePrimitive(type);part.name=name;part.transform.SetParent(parent,false);
            part.transform.localPosition=position;part.transform.localScale=size;
            Destroy(part.GetComponent<Collider>());var renderer=part.GetComponent<Renderer>();renderer.sharedMaterial=bodyMaterial;
            return renderer;
        }
        private void OnDestroy(){if(bodyMaterial!=null)Destroy(bodyMaterial);if(lineMaterial!=null)Destroy(lineMaterial);}
    }
}