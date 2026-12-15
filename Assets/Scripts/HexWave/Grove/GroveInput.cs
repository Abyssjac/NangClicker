using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class EclipseRun
    {
        GroveMage mage;
        HexPlayerMotor grovePlayer;
        bool book, dragging, follow;
        float zoom, requestedZoom;
        Vector3 centre, origin, dragOrigin;
        Vector2 zoomAnchor;
        int chapter, page;
        const float MaxZoom=2.8f;
        float MapSize => Mathf.Max(11.2f,14.7f/cam.aspect);
        bool Finished => Phase is Stage.Won or Stage.Lost;
        bool Modal => paused || book || menu || debugVale || Finished;
        Rect BookButton => new Rect(24,H-95,78,72);
        Rect StartButton => new Rect(W-244,H-90,218,63);
        Rect Tray => Phase==Stage.Plan ? new Rect(W/2-285,H-105,570,100) : new Rect(W/2-188,H-106,376,100);
        Rect GearButton => new Rect(W-80,19,55,50);
        Rect SpeedButton => new Rect(W-166,H-80,64,55);
        Rect PauseButton => new Rect(W-86,H-80,62,55);

        bool InPlayArea(Vector2 p)
        {
            if(p.x<0||p.y<0||p.x>=W||p.y>=H||Modal||Tray.Contains(p)||BookButton.Contains(p))return false;
            if(p.y<84&&(p.x<275||Mathf.Abs(p.x-W/2)<138||p.x>W-245))return false;
            if(p.x<W*.166f&&p.y>H*.51f)return false;
            if(Phase==Stage.Plan)return !StartButton.Contains(p)&&!(p.x>W-188&&p.y<110+forecast.Count*58);
            return !PauseButton.Contains(p)&&!SpeedButton.Contains(p);
        }

        void ResetView()
        {
            origin=map.CellsRoot.TransformPoint(new Vector3(0,HexColumnMeshBuilder.TopDatum,2.54f));
            centre=origin;
            dragging=follow=false;
            requestedZoom=zoom=1;
            PositionCamera();
        }
        void PositionCamera()
        {
            float extent=1-1/zoom;
            centre.x=Mathf.Clamp(centre.x,origin.x-13.7f*extent,origin.x+13.7f*extent);
            centre.z=Mathf.Clamp(centre.z,origin.z-12*extent,origin.z+12*extent);
            centre.y=origin.y;
            cam.orthographicSize=MapSize/zoom;
            cam.transform.position=centre-cam.transform.forward*38;
        }
        Vector3 Ground(Vector2 screen)
        {
            Ray ray=cam.ScreenPointToRay(screen);
            var plane=new Plane(Vector3.up,origin);
            plane.Raycast(ray,out float distance);
            return ray.GetPoint(distance);
        }

        void Navigate()
        {
            Vector2 mouse=Input.mousePosition;
            if(Input.GetKeyDown(KeyCode.Home)){ResetView();return;}
            if(Input.GetKeyDown(KeyCode.F))
            {
                follow=true;
                requestedZoom=Mathf.Max(1.8f,zoom);
                zoomAnchor=new Vector2(Screen.width/2f,Screen.height/2f);
            }
            if(Input.GetMouseButtonDown(2)&&InPlayArea(Pointer))
            {
                dragging=true;
                follow=false;
                requestedZoom=zoom;
                dragOrigin=Ground(mouse);
            }
            if(!Input.GetMouseButton(2))dragging=false;
            if(dragging)centre+=dragOrigin-Ground(mouse);
            else
            {
                float wheel=Input.mouseScrollDelta.y;
                if(wheel!=0&&InPlayArea(Pointer))
                {
                    zoomAnchor=mouse;
                    requestedZoom=Mathf.Clamp(requestedZoom*Mathf.Pow(1.18f,wheel),1,MaxZoom);
                    follow=false;
                }
                var under=Ground(zoomAnchor);
                float blend=1-Mathf.Exp(-14*Time.unscaledDeltaTime);
                zoom=Mathf.Lerp(zoom,requestedZoom,blend);
                if(Mathf.Abs(zoom-requestedZoom)<.001f)zoom=requestedZoom;
                cam.orthographicSize=MapSize/zoom;
                centre+=under-Ground(zoomAnchor);
                Vector3 foot=grovePlayer.transform.position;
                foot.y=origin.y;
                if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.D))
                {
                    var pos=cam.WorldToViewportPoint(foot);
                    if(pos.x<.20f||pos.x>.85f||pos.y<.22f||pos.y>.84f)follow=true;
                }
                if(follow)centre=Vector3.Lerp(centre,foot,blend);
            }
            PositionCamera();
        }
        void Overlay(bool library,bool settings=false)
        {
            mage.Cancel();
            dragging=false;
            book=library;
            menu=settings;
            Pause(true);
            mage.PortraitVisible=false;
        }
        void CloseOverlay()
        {
            debugVale=menu=book=false;
            Pause(false);
            mage.PortraitVisible=!Finished;
        }
        void SelectSpell(int i)
        {
            if(mage.Selected!=i){mage.Cancel();mage.Selected=i;sound.Cue(9);}
        }
        void GroveInput()
        {
            mage.PortraitVisible=!Modal;
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                if(book||menu||paused)CloseOverlay();
                else if(!Finished)Overlay(false,true);
                return;
            }
            if(Input.GetKeyDown(KeyCode.G)&&!Finished&&!menu)
            {
                if(book)CloseOverlay();else Overlay(true);
                return;
            }
            if(Modal)
            {
                if(paused&&!book&&!menu&&Input.GetKeyDown(KeyCode.Space))CloseOverlay();
                return;
            }
            Navigate();
            hover=HexCoordinate.FromLocalPosition(map.CellsRoot.InverseTransformPoint(Ground(Input.mousePosition)),map.Spacing);
            inside=!dragging&&InPlayArea(Pointer)&&map.TryGetCell(hover,out var tile)&&!tile.IsWall;
            bool battle=Phase==Stage.Battle;
            for(int i=0;i<(battle?3:6);i++)
            {
                if(!Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))continue;
                if(battle)SelectSpell(i);else selected=i;
            }
            if(Input.GetKeyDown(KeyCode.Space))
            {
                if(battle)Overlay(false);else Launch();
                return;
            }
            mage.Tick(battle,inside,hover);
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
    }
}