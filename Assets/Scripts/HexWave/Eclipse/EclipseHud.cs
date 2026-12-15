using UnityEngine;
using System.Collections.Generic;

namespace NangClicker.HexWave
{
    public sealed partial class EclipseRun
    {
        public Sprite[] sigils;
        static readonly Color Ink=new(.028f,.058f,.122f,.97f),Slate=new(.075f,.135f,.21f,.95f),
            Edge=new(.22f,.34f,.44f), Faint=new(.60f,.74f,.81f), Ivory=new(.96f,.97f,.94f),
            Mint=new(.35f,.95f,.83f), GoldInk=new(1,.805f,.44f), Coral=new(1,.48f,.45f);
        static readonly Color[] Hue={Coral,new(1,.69f,.39f),new(.83f,.62f,1),GoldInk,Mint,new(.49f,.8f,1)};
        static readonly string[] Prices={"30","35","40","20","10","10"};
        float Unit=>Mathf.Min(Screen.height/900f,Screen.width/1360f);
        float W=>Screen.width/Unit;
        float H=>Screen.height/Unit;
        Vector2 Pointer=>new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y)/Unit;
        bool OverBoard=>!(Phase==Stage.Plan && Pointer.x>W-195 && Pointer.y<460)&&Pointer.y>90&&Pointer.y<H-108&&!menu&&!paused&&
            (Phase==Stage.Plan||Phase==Stage.Battle);
        bool showHelp;
        Vector2 Project(HexCoordinate c)
        {
            var pos=cam.WorldToScreenPoint(map.CellsRoot.TransformPoint(c.ToLocalPosition(map.Spacing,HexColumnMeshBuilder.TopDatum)));
            return new Vector2(pos.x,Screen.height-pos.y)/Unit;
        }
        void Update()
        {
            if(!Ready)return;
            if(vale){ValeInput();TickValeUI();return;}
            if(mage){GroveInput();return;}
            Frame(map,cam);
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                if(menu){showHelp=menu=false;Pause(false);}
                else if(Phase==Stage.Battle)Pause(!paused);
                else if(Phase==Stage.Plan)OpenMenu();
                return;
            }
            if(paused&&!menu&&Input.GetKeyDown(KeyCode.Space)){Pause(false);return;}
            if(menu||paused)return;
            inside=false;
            if(OverBoard)
            {
                var ray=cam.ScreenPointToRay(Input.mousePosition);
                var plane=new Plane(Vector3.up,map.CellsRoot.TransformPoint(Vector3.up*HexColumnMeshBuilder.TopDatum));
                if(plane.Raycast(ray,out float distance))
                {
                    hover=HexCoordinate.FromLocalPosition(map.CellsRoot.InverseTransformPoint(ray.GetPoint(distance)),map.Spacing);
                    inside=map.TryGetCell(hover,out var cell)&&!cell.IsWall;
                }
            }
            if(Phase==Stage.Plan)
            {
                for(int i=0;i<6;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))selected=i;
                if(Input.GetKeyDown(KeyCode.R)||Input.mouseScrollDelta.y!=0)
                    facing=(facing+(Input.mouseScrollDelta.y<0?5:1))%6;
                if(Input.GetKeyDown(KeyCode.Z))UndoBuild();
                if(Input.GetKeyDown(KeyCode.T))Trial();
                if(Input.GetKeyDown(KeyCode.Space)){Launch();return;}
                if(!inside)return;
                if(Input.GetMouseButtonDown(1))Change(hover,true);
                if(!Input.GetMouseButtonDown(0))return;
                if(pieces.ContainsKey(hover))Change(hover,false);
                else Build(hover,selected,facing);
            }
            else if(Phase==Stage.Battle)
            {
                if(Input.GetKeyDown(KeyCode.Space))Pause(true);
                else if(inside&&Input.GetMouseButtonDown(0))Cast(hover);
            }
        }
        void OpenMenu(){menu=true;Pause(true);}
        static void Box(Rect rect,Color tint,float radius=0)
        {
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,radius);
        }
        GUIStyle label;
        void Text(Rect rect,string value,float size,Color color,TextAnchor align=TextAnchor.MiddleLeft,bool bold=false)
        {
            label??=new GUIStyle(GUI.skin.label){padding=new RectOffset(),clipping=TextClipping.Clip,wordWrap=false};
            label.fontSize=Mathf.RoundToInt(size);
            label.alignment=align;
            label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            label.normal.textColor=color;
            GUI.Label(rect,value,label);
        }
        void Center(Rect r,string value,float size,Color color,bool bold=false)=>Text(r,value,size,color,TextAnchor.MiddleCenter,bold);
        bool Button(Rect rect,string value,Color tone,bool solid=false,int size=16)
        {
            bool over=rect.Contains(Pointer);
            Box(rect,solid?tone:over?tone:Edge,6);
            var inner=new Rect(rect.x+1,rect.y+1,rect.width-2,rect.height-2);
            Box(inner,solid?(over?Color.Lerp(tone,Color.white,.24f):tone):(over?Slate:Ink),5);
            Center(rect,value,size,solid?Ink:tone,true);
            return GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }
        static void Line(Vector2 a,Vector2 b,Color color,float width=2)
        {
            var prior=GUI.matrix;
            var d=b-a;
            GUI.matrix=prior*Matrix4x4.TRS(new Vector3(a.x,a.y,0),
                Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg),Vector3.one);
            Box(new Rect(0,-width/2,d.magnitude,width),color);
            GUI.matrix=prior;
        }
        static Vector2 Vector(int d,float radius)
        {
            float t=d*Mathf.PI/3;
            return new Vector2(Mathf.Sin(t),-Mathf.Cos(t))*radius;
        }
        static void Arrow(Vector2 a,Vector2 b,Color color,float w=2.3f)
        {
            var d=(b-a).normalized;
            var side=new Vector2(-d.y,d.x)*w*2;
            Line(a,b,color,w);
            Line(b,b-d*w*2.7f+side,color,w);
            Line(b,b-d*w*2.7f-side,color,w);
        }
        static void Glyph(Vector2 center,int index,Color color,int dir=0)
        {
            void Ray(int d)=>Arrow(center,center+Vector(dir+d,17),color);
            if(index==2||index==3)
                for(int i=0;i<6;i++)Line(center+Vector(i,14),center+Vector(i+1,14),color);
            if(index==0||index==3||index==5)
            {
                var tail=center+Vector(dir+3,15);
                Line(tail,center,color);
                Ray(index==5?-1:0);
            }
            if(index==1||index==4)
            {
                Ray(0);Ray(-1);Ray(1);
                if(index==4)Line(center,center+Vector(dir+3,15),color);
                else Line(center+Vector(dir-1,17),center+Vector(dir,17),color);
            }
            if(index==2)Box(new Rect(center.x-5,center.y-5,10,10),color,5);
        }
        void OnGUI()
        {
            if(!Ready)return;
            var prior=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(Unit,Unit,1));
            GUI.depth=-10;
            if(mage)
            {
                if(vale)
                {
                    if(!Modal && Event.current.type==EventType.Repaint)
                    {
                        GroveBoard();
                        if(Phase==Stage.Plan || overview)
                        {
                            var p=Project(mage.Cell);
                            p.y-=cam.pixelHeight/Unit*(map.Spacing*1.68f)/(2*cam.orthographicSize)+6;
                            if(p.x>12&&p.x<W-12&&p.y>82&&p.y<H-110)
                            {
                                for(int i=-1;i<=1;i+=2)
                                {
                                    var top=p+new Vector2(8*i,-6);
                                    Line(top,p,Pine,7);
                                    Line(top,p,Gilt,3);
                                }
                            }
                        }
                    }
                }
                else GroveGui();
                GUI.matrix=prior;
                return;
            }
            if(Event.current.type==EventType.Repaint)Board();
            bool enabledBefore=GUI.enabled;
            GUI.enabled=!menu&&!paused&&Phase is Stage.Plan or Stage.Battle;
            Header();
            if(Phase==Stage.Plan)Dock();
            else if(Phase==Stage.Battle)Combat();
            GUI.enabled=enabledBefore;
            if(menu||paused||Phase is Stage.Won or Stage.Lost)Dialog();
            GUI.matrix=prior;
        }

        void Header()
        {
            Box(new Rect(0,0,W,82),Ink);
            Box(new Rect(0,81,W,1),Edge);
            if(sigils!=null&&sigils.Length>0&&sigils[0])
            {
                GUI.color=GoldInk;
                GUI.DrawTexture(new Rect(20,11,58,58),sigils[0].texture);
                if(sigils.Length>=3 && sigils[2])GUI.DrawTexture(new Rect(28,19,42,42),sigils[2].texture);
                GUI.color=Color.white;
            }
            Text(new Rect(90,10,210,34),"E C L I P S E",25,GoldInk,TextAnchor.MiddleLeft,true);
            Text(new Rect(92,42,260,26),endless?"ENDLESS    /    "+Modes[Mode].ToUpper():"THE MERIDIAN",14,Faint);
            float middle=W*.5f;
            Text(new Rect(middle-300,11,135,28),endless?"WAVE   "+Wave:$"WAVE   {Wave:00} / 08",17,Mint,TextAnchor.MiddleLeft,true);
            for(int i=0;i<8;i++)
                Box(new Rect(middle-300+16*i,50,12,5),i<(Wave-1)%8?Mint:i==(Wave-1)%8?GoldInk:Edge,2);
            Text(new Rect(middle-150,8,325,34),enemies.EclipseName(Wave),23,Ivory,TextAnchor.MiddleLeft,true);
            Text(new Rect(middle-150,40,345,28),enemies.EclipsePreview(Wave),16,Faint);
            Text(new Rect(middle+192,12,155,24),"CORE   "+lastHp+" / 24",17,lastHp<9?Coral:Mint,TextAnchor.MiddleLeft,true);
            for(int i=0;i<24;i++)Box(new Rect(middle+192+i*5.7f,47,4.4f,11),i<lastHp?(lastHp<9?Coral:Mint):Edge,1);
            Center(new Rect(W-310,14,92,18),"GOLD",13,GoldInk,true);
            Center(new Rect(W-310,30,92,40),Gold.ToString(),26,GoldInk,true);
            if(Button(new Rect(W-211,21,93,40),sound.Muted?"Muted":"Sound",Faint))sound.Muted=!sound.Muted;
            if(Button(new Rect(W-106,21,84,40),"Modes",Ivory))OpenMenu();
        }
        void Dock()
        {
            float y=H-100;
            Box(new Rect(0,y,W,100),Ink);
            Box(new Rect(0,y,W,1),Edge);
            float width=(W-548)/6;
            for(int i=0;i<6;i++)
            {
                Rect card=new Rect(16+i*width,y+12,width-7,76);
                bool chosen=selected==i;
                var tone=Hue[i];
                Box(card,chosen?tone:card.Contains(Pointer)?Faint:Edge,5);
                Box(new Rect(card.x+1.5f,card.y+1.5f,card.width-3,73),chosen?Color.Lerp(Ink,tone,.18f):Slate,4);
                Glyph(card.position+new Vector2(27,39),i,tone,chosen?facing:0);
                Text(new Rect(card.x+53,y+21,80,28),Titles[i],18,Ivory,TextAnchor.MiddleLeft,true);
                Text(new Rect(card.x+53,y+47,75,26),Prices[i]+" g",16,Gold<Cost[i]?Coral:GoldInk);
                Text(new Rect(card.xMax-17,y+15,16,18),(i+1).ToString(),12,Faint);
                if(GUI.Button(card,GUIContent.none,GUIStyle.none))selected=i;
            }
            if(Button(new Rect(W-521,y+13,92,74),"Undo  Z",undo.Count>0?Ivory:Edge))UndoBuild();
            if(Button(new Rect(W-420,y+13,130,74),test>0?$"Firing   {test:0}s":"Test fire   T",Mint))Trial();
            if(Button(new Rect(W-278,y+13,260,74),"Start wave     [Space]",GoldInk,true,19))Launch();

            float x=22;
            Text(new Rect(x,110,200,27),test>0?"SIMULATION":"PLANNING",15,Mint,TextAnchor.MiddleLeft,true);
            Text(new Rect(x,140,190,37),Titles[selected],26,Hue[selected],TextAnchor.MiddleLeft,true);
            var words=Tips[selected].Split(' ');
            string row="";int lines=0;
            foreach(string word in words)
            {
                if(row.Length+word.Length>20){Text(new Rect(x,182+lines++*23,210,23),row,16,Ivory);row="";}
                row+=word+" ";
            }
            Text(new Rect(x,182+lines*23,210,23),row,16,Ivory);
            if(inside && pieces.TryGetValue(hover,out var hovered) && map.World.Turrets.TryGet(hover,out var tower))
            {
                Text(new Rect(x,330,180,26),"INSPECT",15,Mint,TextAnchor.MiddleLeft,true);
                Text(new Rect(x,358,194,38),Titles[hovered.slot]+"   /   "+Cost[hovered.slot]+" g",19,Ivory,TextAnchor.MiddleLeft,true);
                Text(new Rect(x,398,202,58),tower.ReceivedCount+" inputs\n"+tower.OutputCount+" outputs",16,Faint);
            }
            if(test>0||hasResult)
            {
                Text(new Rect(x,457,204,28),test>0?"TEST FIRE":"LAST TEST",15,GoldInk,TextAnchor.MiddleLeft,true);
                Text(new Rect(x,484,209,26),Shots+" shots / "+Relays+" relays",16,Ivory);
                Text(new Rect(x,512,205,26),"Mean damage per tile",15,Faint);
                for(int i=0;i<3;i++)
                {
                    var score=Mathf.RoundToInt(trialDamage[i]/9f);
                    int diff=score-Mathf.RoundToInt(priorDamage[i]/9f);
                    Text(new Rect(x,540+29*i,98,26),$"{(char)('A'+i)}     {score}",17,Mint,TextAnchor.MiddleLeft,true);
                    if(hasPrior&&hasResult)Text(new Rect(x+100,540+29*i,87,26),diff.ToString("+0;-0;0"),16,diff>=0?Mint:Coral);
                }
            }
            float top=Wave>=4?470:190;
            Text(new Rect(W-180,top,182,24),"INCOMING   /   "+enemies.EclipseTotal(Wave),15,GoldInk,TextAnchor.MiddleLeft,true);
            for(int i=0;i<forecast.Count;i++)
            {
                var pack=forecast[i];
                float y0=top+34+i*62;
                var sprite=pack.data.sprite;
                Rect uv=sprite.rect;
                uv=new Rect(uv.x/sprite.texture.width,uv.y/sprite.texture.height,uv.width/sprite.texture.width,uv.height/sprite.texture.height);
                float h=47* Mathf.Min(1,sprite.rect.height/sprite.rect.width);
                float w=h*sprite.rect.width/sprite.rect.height;
                GUI.color=pack.boss?Coral:Color.white;
                GUI.DrawTextureWithTexCoords(new Rect(W-182+(47-w)*.5f,y0+(47-h)*.5f,w,h),sprite.texture,uv);
                GUI.color=Color.white;
                Text(new Rect(W-130,y0,126,24),pack.gate+"   "+pack.count+"x "+(pack.boss?"Codex":pack.data.EnumKey==Key_HexEnemyPP.Granite?"Tome":pack.data.displayName),15,pack.boss?Coral:Ivory,TextAnchor.MiddleLeft,true);
                Text(new Rect(W-130,y0+23,125,24),pack.health+" HP"+(pack.boss?"   Lethal":""),15,Faint);
            }
            Text(new Rect(x,y-140,210,120),"Click    Place / rotate\nR         Turn preview\nRMB    Sell for 100%\nT          Test the chain",16,Faint);
            if(Button(new Rect(W-180,110,156,38),"How to play",Ivory)) {showHelp=true;OpenMenu();}
            if(Wave>=4)
            {
                Text(new Rect(W-180,188,165,28),"CHOOSE A RITE",15,GoldInk,TextAnchor.MiddleLeft,true);
                for(int i=0;i<3;i++)
                {
                    if(Button(new Rect(W-180,225+i*46,156,38),i==0?"Tempo":i==1?"Echo":"Comet",
                        i==rite?Mint:Faint,i==rite))
                    {rite=i;Rebuild();}
                }
                Text(new Rect(W-180,365,176,75),rite==0?"Faster pulses\nevery 1.9 seconds.":rite==1?
                    "Prism and Bend\nrepeat on the beat.":"Starfall cooldown\ncut to 4 seconds.",16,Ivory);
            }
            if(Time.unscaledTime<noticeEnd)
            {
                Box(new Rect(W/2-215,y-56,430,40),Ink,5);
                Center(new Rect(W/2-215,y-56,430,40),notice,17,GoldInk,true);
            }
        }

        void Combat()
        {
            float y=H-96;
            Box(new Rect(0,y,W,96),Ink);
            Box(new Rect(0,y,W,1),Edge);
            Text(new Rect(28,y+10,320,36),"ON FIELD    "+enemies.TotalEnemyCount,20,Ivory,TextAnchor.MiddleLeft,true);
            Text(new Rect(28,y+45,330,30),enemies.Queued+" incoming      "+enemies.Killed+" slain",17,Faint);
            Text(new Rect(306,y+11,300,36),"TRANSFERS    "+Relays,20,Mint,TextAnchor.MiddleLeft,true);
            Text(new Rect(306,y+45,330,30),Shots+" shots this wave",17,Faint);
            float x=W/2;
            Center(new Rect(x-190,y+12,380,32),cooldown>0?$"Starfall    {cooldown:0.0}s":"Starfall    /    Click a tile",20,GoldInk,true);
            Box(new Rect(x-166,y+56,332,5),Edge);
            Box(new Rect(x-166,y+56,332*(1-cooldown/SpellDelay),5),GoldInk);
            if(enemies.EclipseBossFraction>0)
            {
                Box(new Rect(20,108,210,85),Ink,6);
                Text(new Rect(34,114,185,30),"BLACK CODEX",18,Coral,TextAnchor.MiddleLeft,true);
                Box(new Rect(34,148,180,6),Slate);
                Box(new Rect(34,148,180*enemies.EclipseBossFraction,6),Coral);
                Text(new Rect(34,158,180,26),"Lethal on arrival",15,Ivory);
            }
            if(Button(new Rect(W-288,y+21,85,54),fast?"2x":"1x",Mint))
            {fast=!fast;Time.timeScale=fast?2:1;}
            if(Button(new Rect(W-190,y+21,165,54),"Pause    [Space]",Ivory))Pause(true);
        }
        void Dialog()
        {
            Box(new Rect(0,0,W,H),new Color(.01f,.02f,.07f,.68f));
            float x=W/2-326,y=H/2-242;
            Box(new Rect(x,y,652,484),Edge,9);
            Box(new Rect(x+1,y+1,650,482),Ink,9);
            Box(new Rect(x+240,y,172,3),GoldInk);
            bool won=Phase==Stage.Won;
            string title=menu?(showHelp?"The art of resonance":"Choose a formation"):paused?"Paused":won?"Meridian secured":"Core shattered";
            Center(new Rect(x,y+22,652,60),title,32,GoldInk,true);
            if(menu&&!showHelp)
            {
                Center(new Rect(x,y+80,652,30),"Selecting a mode starts a fresh run.",16,Faint);
                string[] sub={"Eight waves    /    Build from scratch","Endless    /    Central fork","Endless    /    Twin batteries","Endless    /    Full network"};
                for(int i=0;i<4;i++)
                {
                    Rect rect=new Rect(x+42,y+124+i*67,568,56);
                    Box(rect,rect.Contains(Pointer)?Edge:Slate,5);
                    Text(new Rect(rect.x+20,rect.y,180,56),Modes[i],20,i==0?GoldInk:Mint,TextAnchor.MiddleLeft,true);
                    Text(new Rect(rect.x+202,rect.y,350,56),sub[i],17,Ivory);
                    if(GUI.Button(rect,GUIContent.none,GUIStyle.none))Restart(i);
                }
            }
            else if(showHelp)
            {
                string[] info={
                    "Defend the crystal. A, B and C mark incoming lanes.",
                    "Start with a Lance just below the Core, aimed up.",
                    "Put an Amp one tile behind it to fire every pulse.",
                    "Mint inputs take energy. Gold arrows show outputs.",
                    "Use a Prism to split power, then amplify each arm.",
                    "Rotate by clicking a tower. Right-click for a full refund.",
                    "In battle, click the road to call down Starfall every 8s.",
                    "Test scores compare average damage per road tile."};
                for(int i=0;i<info.Length;i++)Text(new Rect(x+48,y+96+i*36,570,32),info[i],18,i<3?Mint:Ivory);
            }
            else
            {
                Center(new Rect(x,y+90,652,38),$"Wave {Wave}      /      {enemies.Killed} slain      /      {lastHp} Core",21,Ivory);
                Center(new Rect(x,y+134,652,32),$"{(int)Elapsed/60:00}:{(int)Elapsed%60:00} in combat     /     {pieces.Count} towers",18,Faint);
                if(paused&&Button(new Rect(x+136,y+195,380,55),"Resume",Mint,true))Pause(false);
                if(won&&Button(new Rect(x+136,y+195,380,55),"Continue into Endless",Mint,true))ContinueRun();
                if(!paused&&!won)Center(new Rect(x,y+190,652,60),Wave%4==0&&Wave>=8?"Cross lane B with extra fire. Cast Starfall on the Codex.":"Try an Amp behind a cannon facing the busiest lane.",18,Coral);
                if(Button(new Rect(x+136,y+266,380,55),"Restart   /   "+Modes[Mode],GoldInk))Restart(Mode);
                if(Button(new Rect(x+136,y+337,380,55),"Change mode",Ivory))OpenMenu();
                return;
            }
            if(Button(new Rect(x+202,y+407,248,50),"Back",Ivory))
            {showHelp=menu=false;Pause(false);}
        }

        void Board()
        {
            for(int i=0;i<3;i++)
            {
                var p=Project(Gates[i]);
                bool hot=(enemies.EclipseGates(Wave)&(1<<i))!=0;
                p+=new Vector2((i-1)*13,i==1?-82:-56);
                Rect r=new Rect(p.x-19,p.y-13,38,26);
                Box(r,hot?GoldInk:Ink,9);
                Center(r,((char)('A'+i)).ToString(),16,hot?Ink:Faint,true);
            }
            if(Phase==Stage.Plan)
            {
                foreach(var pair in pieces)
                {
                    var item=pair.Value;
                    var a=Project(pair.Key);
                    var b=Project(pair.Key.GetNeighbor(item.dir));
                    var d=(b-a).normalized;
                    if(item.slot==5)d=(Project(pair.Key.GetNeighbor((item.dir+5)%6))-a).normalized;
                    Arrow(a+d*10,a+d*23,GoldInk,2.1f);
                    if(item.slot>=3)Ports(pair.Key,item.slot,item.dir,false);
                }
                if(Wave==1&&(pieces.Count==0||(pieces.Count==1&&pieces.ContainsKey(C(0,-1)))))
                {
                    var c=C(0,-1-pieces.Count);
                    if(!pieces.ContainsKey(c))
                    {
                        var p=Project(c);
                        Hex(p,GoldInk);
                        Line(p+new Vector2(22,0),p+new Vector2(65,0),GoldInk,1.5f);
                        Rect r=new Rect(p.x+65,p.y-16,170,32);
                        Box(r,Ink,4);
                        Center(r,pieces.Count==0?"1   /   Place Lance":"4   /   Add Amp",16,GoldInk,true);
                    }
                }
            }
            if(!inside||!OverBoard)return;
            var point=Project(hover);
            if(Phase==Stage.Battle)
            {
                Hex(point,cooldown>0?Faint:GoldInk);
                if(cooldown<=0&&map.IsMovable(hover))
                {
                    var ring=map.GetTurretWave(Key_HexTurretWavePP.Ring);
                    foreach(var cell in ring.ResolveCells(map.World,hover,0))
                    {
                        var p=Project(cell);
                        Box(new Rect(p.x-2,p.y-2,4,4),new Color(1,.83f,.45f,.7f),2);
                    }
                }
                return;
            }
            bool occupied=pieces.TryGetValue(hover,out var piece);
            if(!occupied&&Road(hover)){Hex(point,Coral);return;}
            int index=occupied?piece.slot:selected,dir=occupied?piece.dir:facing;
            Hex(point,occupied||Gold>=Cost[index]?Mint:Coral);
            Ports(hover,index,dir,true);
        }
        void Hex(Vector2 pos,Color tint)
        {
            Vector2 Corner(int i)
            {
                float a=i*Mathf.PI/3;
                return pos+new Vector2(Mathf.Cos(a),Mathf.Sin(a)*.84f)*(cam.pixelHeight/Unit*.635f/(cam.orthographicSize*2));
            }
            for(int i=0;i<6;i++)Line(Corner(i),Corner(i+1),tint,2);
        }
        void Ports(HexCoordinate c,int index,int dir,bool preview)
        {
            var t=map.GetTurret(catalog[index].turret);
            var start=Project(c);
            foreach(int input in t.inputs)
            {
                var p=Project(c.GetNeighbor((input+dir+5)%6));
                if(preview)Arrow(Vector2.Lerp(start,p,.83f),Vector2.Lerp(start,p,.43f),Mint);
            }
            foreach(int output in t.outputs)
            {
                int d=(output+dir+5)%6;
                var next=c.GetNeighbor(d);
                var end=Project(next);
                if(index<3)
                {
                    if(!preview)continue;
                    var shape=map.GetTurretWave(t.wave);
                    foreach(var cell in shape.ResolveCells(map.World,next,(d+5)%6,t.propagationLength))
                    {
                        var q=Project(cell);
                        Box(new Rect(q.x-4,q.y-4,8,8),(vale?ValePaths.Road(cell):mage?GrovePaths.Road(cell):Road(cell))?GoldInk:new Color(.7f,.93f,1,.6f),4);
                    }
                    Arrow(start,end,GoldInk,3);
                    continue;
                }
                bool linked=false;
                for(int i=0;i<t.propagationLength+1;i++)
                {
                    if(!map.TryGetCell(next,out var tile)||tile.IsWall)break;
                    if(map.World.Turrets.TryGet(next,out var receiver))
                    {
                        for(int k=0;k<receiver.Data.inputs.Length;k++)linked|=receiver.InputCell(k)==next.GetNeighbor((d+3)%6);
                        end=Project(next);break;
                    }
                    if(i==t.propagationLength)break;
                    end=Project(next); next=next.GetNeighbor(d);
                }
                if(preview||linked)
                {
                    var axis=(end-start).normalized;
                    Arrow(start+axis*11,end-axis*10,linked?Mint:GoldInk,preview?2.7f:2);
                }
            }
        }
    }
}