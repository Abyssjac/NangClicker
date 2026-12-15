using UnityEngine;
using UnityEngine.EventSystems;

namespace NangClicker.HexWave
{
    public sealed partial class EclipseRun
    {
        ValeStage vale;
        bool overview, debugVale;
        float atlasScale;
        Vector3 focus;
        float FullSize=>Mathf.Max(16.9f,22.9f/cam.aspect)*map.Spacing;

        void OpenDebugVale()
        {
            Overlay(false);
            debugVale=true;
        }

        void EnterPlan()
        {
            dragging=overview=false;
            origin=map.CellsRoot.TransformPoint(new Vector3(0,HexColumnMeshBuilder.TopDatum,5*map.Spacing));
            centre=origin;
            atlasScale=requestedZoom=1;
            focus=origin;
            PlaceView(focus,FullSize);
        }
        void PlaceView(Vector3 p,float size)
        {
            cam.orthographicSize=size;
            cam.transform.position=p-cam.transform.forward*55;
        }

        void Survey()
        {
            if(Input.GetKeyDown(KeyCode.Home)){EnterPlan();return;}
            var mouse=(Vector2)Input.mousePosition;
            if(Input.GetMouseButtonDown(2)&&!OverInterface())
            {
                dragging=true;
                requestedZoom=atlasScale;
                dragOrigin=Ground(mouse);
            }
            if(!Input.GetMouseButton(2))dragging=false;
            if(dragging)centre+=dragOrigin-Ground(mouse);
            else
            {
                float wheel=Input.mouseScrollDelta.y;
                if(wheel!=0&&Application.isFocused&&!OverInterface())
                {
                    zoomAnchor=mouse;
                    requestedZoom=Mathf.Clamp(requestedZoom*Mathf.Pow(1.18f,wheel),1,3.5f);
                }
                if(requestedZoom!=atlasScale)
                {
                    var before=Ground(zoomAnchor);
                    atlasScale=Mathf.Lerp(atlasScale,requestedZoom,1-Mathf.Exp(-16*Time.unscaledDeltaTime));
                    if(Mathf.Abs(atlasScale-requestedZoom)<.001f)atlasScale=requestedZoom;
                    cam.orthographicSize=FullSize/atlasScale;
                    centre+=before-Ground(zoomAnchor);
                }
                float x=(Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0);
                float z=(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0);
                centre+=new Vector3(x,0,z).normalized*(cam.orthographicSize*1.6f*Mathf.Min(.09f,Time.unscaledDeltaTime));
            }
            centre.x=Mathf.Clamp(centre.x,origin.x-18*map.Spacing,origin.x+18*map.Spacing);
            centre.z=Mathf.Clamp(centre.z,origin.z-13*map.Spacing,origin.z+13*map.Spacing);
            centre.y=origin.y;
            PlaceView(centre,FullSize/atlasScale);
        }
        static bool OverInterface()=>EventSystem.current && EventSystem.current.IsPointerOverGameObject();

        void ToggleOverview()
        {
            if(Phase!=Stage.Battle||Modal)return;
            overview=!overview;
            mage.Cancel();
        }
        void Chase()
        {
            float t=1-Mathf.Exp(-13*Time.unscaledDeltaTime);
            Vector3 target=overview ? origin : grovePlayer.transform.position;
            target.y=origin.y;
            focus=Vector3.Lerp(focus,target,t);
            float size=overview?FullSize:Mathf.Max(vale.ChaseSize,9.2f/cam.aspect)*map.Spacing;
            PlaceView(focus,Mathf.Lerp(cam.orthographicSize,size,t));
        }
        void ValeInput()
        {
            inside=false;
            if(Input.GetKeyDown(KeyCode.F8))
            {
                if(debugVale)CloseOverlay();else OpenDebugVale();
                return;
            }
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                if(book||menu||paused||debugVale)CloseOverlay();
                else if(!Finished)Overlay(false,true);
                return;
            }
            if(Input.GetKeyDown(KeyCode.G)&&!Finished&&!menu&&!debugVale)
            {
                if(book)CloseOverlay();else Overlay(true);
                return;
            }
            if(Modal)
            {
                if(paused&&!book&&!menu&&!debugVale&&Input.GetKeyDown(KeyCode.Space))CloseOverlay();
                return;
            }
            bool battle=Phase==Stage.Battle;
            if(!battle)Survey();
            else
            {
                if(Input.GetKeyDown(KeyCode.Tab))ToggleOverview();
                Chase();
            }
            if(Input.GetKeyDown(KeyCode.Space))
            {
                if(battle)Overlay(false);else Launch();
                return;
            }
            var mouse=Input.mousePosition;
            bool pointer=!dragging&&!OverInterface()&&mouse.x>=0&&mouse.x<Screen.width&&mouse.y>=0&&mouse.y<Screen.height;
            hover=HexCoordinate.FromLocalPosition(map.CellsRoot.InverseTransformPoint(Ground(mouse)),map.Spacing);
            inside=pointer&&map.TryGetCell(hover,out var tile)&&!tile.IsWall;
            if(!overview)
                for(int i=0;i<(battle?3:6);i++)
                    if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))
                    {
                        if(battle)SelectSpell(i);else selected=i;
                    }
            mage.TickVale(battle&&!overview,pointer,hover);
            if(battle)return;
            if(Input.GetKeyDown(KeyCode.R)||Input.GetKeyDown(KeyCode.E))facing=(facing+1)%6;
            if(Input.GetKeyDown(KeyCode.Q))facing=(facing+5)%6;
            if(Input.GetKeyDown(KeyCode.Z))UndoBuild();
            if(Input.GetKeyDown(KeyCode.T))Trial();
            if(!inside)return;
            if(Input.GetMouseButtonDown(1))Change(hover,true);
            if(!Input.GetMouseButtonDown(0))return;
            if(pieces.ContainsKey(hover))Change(hover,false);
            else Build(hover,selected,facing);
        }

        // Axial rotation of an eight-piece branched circuit: a driven splitter and three outlets.
        void ValePreset(int mode)
        {
            void Add(int x,int y,int slot,int d)
            {
                if(!Build(C(x,y),slot,d)) Debug.LogError($"Invalid Vale layout {mode} at {x},{y}");
            }
            void Branch(int x,int y,int cannon,int direction)
            {
                void Part(int u,int v,int slot,int relative)
                {
                    var p=C(x,y)+C(u,v).Rotate(direction);
                    Add(p.A,p.B,slot,(relative+direction)%6);
                }
                Part(0,-1,3,0);Part(0,0,4,0);
                Part(0,1,3,0);Part(0,2,cannon,0);
                Part(-1,1,3,5);Part(1,0,3,1);
                Part(-2,2,1,0);Part(2,0,1,0);
            }
            if(mode==1)
            {
                Branch(0,-3,0,0);
                Add(-5,3,0,0);Add(-5,2,3,0);
                Add(0,7,0,3);Add(0,8,3,3);
                Add(6,-3,1,0);Add(6,-4,3,0);
                return;
            }
            Branch(-8,6,2,1);
            Branch(12,-6,2,5);
            if(mode==2)
            {
                Add(0,-1,2,0);Add(-1,-1,3,1);Add(1,-2,3,5);
                Add(0,7,1,3);Add(0,8,3,3);
                return;
            }
            Branch(0,-3,1,0);
            Branch(-7,14,1,1);
            Branch(6,13,0,3);
            Branch(15,-3,1,4);
        }
    }
}