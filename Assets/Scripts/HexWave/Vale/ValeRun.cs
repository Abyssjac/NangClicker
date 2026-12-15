using UnityEngine;
using UnityEngine.EventSystems;

namespace NangClicker.HexWave
{
    public sealed partial class EclipseRun
    {
        ValeStage vale;
        bool overview, debugVale, returning, viewReady;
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
            returning=viewReady;
            if(!viewReady)
            {
                viewReady=true;
                centre=focus=origin;
                atlasScale=requestedZoom=1;
                PlaceView(origin,FullSize);
            }
            else
            {
                // Pick up the actual frame, including interrupted Tab or zoom transitions.
                centre=cam.transform.position+cam.transform.forward*55;
                centre.y=origin.y;
                atlasScale=requestedZoom=FullSize/cam.orthographicSize;
            }
        }
        void PlaceView(Vector3 p,float size)
        {
            cam.orthographicSize=size;
            cam.transform.position=p-cam.transform.forward*55;
        }

        static float ViewBlend(float rate) => 1-Mathf.Exp(-rate*Mathf.Min(Time.unscaledDeltaTime,.05f));

        void Survey()
        {
            if(Input.GetKeyDown(KeyCode.Home)){EnterPlan();return;}
            var mouse=(Vector2)Input.mousePosition;
            bool dragStart=Input.GetMouseButtonDown(2)&&!OverInterface();
            float wheel=Application.isFocused&&!OverInterface()?Input.mouseScrollDelta.y:0;
            if(returning && !dragStart && wheel==0)
            {
                float blend=ViewBlend(8);
                centre=Vector3.Lerp(centre,origin,blend);
                float size=Mathf.Lerp(cam.orthographicSize,FullSize,blend);
                if((centre-origin).sqrMagnitude<.0001f && Mathf.Abs(FullSize-size)<.01f)
                {
                    returning=false;
                    centre=origin;
                    size=FullSize;
                }
                requestedZoom=atlasScale=FullSize/size;
                PlaceView(centre,size);
                return;
            }
            returning=false;
            if(dragStart)
            {
                dragging=true;
                requestedZoom=atlasScale;
                dragOrigin=Ground(mouse);
            }
            if(!Input.GetMouseButton(2))dragging=false;
            if(dragging)centre+=dragOrigin-Ground(mouse);
            else
            {
                if(wheel!=0)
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
            float t=ViewBlend(9);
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
            void Branch(int x,int y,int cannon,int direction,int gap=0,int leftTurn=0)
            {
                void Part(int u,int v,int slot,int relative)
                {
                    var p=C(x,y)+C(u,v).Rotate(direction);
                    Add(p.A,p.B,slot,(relative+direction)%6);
                }
                Part(0,-1-gap,3,0);Part(0,0,4,0);
                Part(0,1,3,0);Part(0,2,cannon,0);
                Part(-1,1,3,5);Part(1,0,3,1);
                Part(-2,2,1,leftTurn);Part(2,0,1,0);
            }
            if(mode==4)
            {
                // Keep the long feeds open. Each drives one Prism and three boosters.
                Branch(6,4,1,3,2);
                Branch(-5,14,0,2,2);
                Branch(10,-4,2,2,2);
                Branch(-7,10,0,2,2);
                Branch(-19,15,0,2,0);
                Branch(-6,20,1,2,2);
                Branch(0,-3,1,0,0);
                // Face the open approach at B instead of the masonry beside A.
                Branch(-15,21,0,2,leftTurn:5);
                Branch(9,1,1,1,3);
                Branch(-2,7,0,1,2);
                Branch(-7,-4,0,5,0);
                Branch(-8,16,1,4,2);
                Branch(15,-3,1,4,2);
                return;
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
            // Pivot the whole branch to keep its inlets connected and avoid the pool at (8,10).
            Branch(7,12,0,4);
            Branch(15,-3,1,4);
        }
    }
}