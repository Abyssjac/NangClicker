using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class EclipseRun
    {
        static readonly Color Pine=new(.052f,.123f,.12f,.97f), Velvet=new(.112f,.215f,.184f),
            Brass=new(.76f,.57f,.29f), Cream=new(1,.93f,.73f), Gilt=new(1,.84f,.46f),
            Shade=new(.055f,.033f,.015f,.5f), Paper=new(.963f,.895f,.727f), Soot=new(.18f,.134f,.105f),
            Rust=new(.52f,.20f,.106f);
        static readonly string[] Arts={"Pulse","Starfall","Gravity Well"};
        static readonly Color[] Tints={new(.51f,.95f,.94f),new(1,.77f,.37f),new(.81f,.66f,1)};
        static readonly string[] Chapters={"Towers","Spells","Bestiary","Resonance","Controls"};
        static void Vignette(Rect r,Color tint,float radius=6)
        {
            Box(new Rect(r.x+2,r.y+4,r.width,r.height),Shade,radius);
            Box(r,Brass,radius);
            Box(new Rect(r.x+1.5f,r.y+1.5f,r.width-3,r.height-3),tint,radius-1);
        }
        static void Disc(Vector2 p,float r,Color color)=>Box(new Rect(p.x-r,p.y-r,2*r,2*r),color,r);
        static void Diamond(Vector2 p,float size,Color color)
        {
            var before=GUI.matrix;
            GUI.matrix=before*Matrix4x4.TRS(new Vector3(p.x,p.y),Quaternion.Euler(0,0,45),Vector3.one);
            Box(new Rect(-size/2,-size/2,size,size),color);
            GUI.matrix=before;
        }
        static void Seal(Vector2 p,float radius,Color color,int sides=6,float start=0,float width=1.5f)
        {
            for(int i=0;i<sides;i++)
            {
                Vector2 V(float angle)=>p+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                Line(V(start+2*Mathf.PI*i/sides),V(start+2*Mathf.PI*(i+1)/sides),color,width);
            }
        }
        static void Sigil(Vector2 c,int index,Color tone)
        {
            if(index==0)
            {
                Seal(c,17,tone,6);
                Seal(c,11,tone,6,Mathf.PI/6);
                Diamond(c,7,tone);
            }
            else if(index==1)
            {
                for(int i=0;i<6;i++)
                {
                    Line(c+Vector(i,6),c+Vector(i,i%3==0?21:15),tone,2.4f);
                    Line(c+Vector(i,6),c+Vector((i+1)%6,14),tone,1);
                }
                Diamond(c,8,tone);
            }
            else
            {
                var prev=c;
                for(int i=1;i<=40;i++)
                {
                    float a=i*.355f;
                    var q=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*i*.47f;
                    Line(prev,q,tone,2);
                    prev=q;
                }
                Disc(c,4,tone);
            }
        }
        static bool Tap(Rect rect)=>GUI.Button(rect,GUIContent.none,GUIStyle.none);
        void Rune(Vector2 p,float r,int i,Color color)
        {
            if(sigils==null||sigils.Length<=i||!sigils[i])return;
            GUI.color=color;
            GUI.DrawTexture(new Rect(p.x-r,p.y-r,r*2,r*2),sigils[i].texture);
            GUI.color=Color.white;
        }
        bool Engraved(Rect r,string text,bool action=false)
        {
            bool over=GUI.enabled&&r.Contains(Pointer);
            Vignette(r,action?(over?Cream:Gilt):(over?Velvet:Pine),r.height*.32f);
            Center(r,text,action?20:18,action?Soot:Cream,true);
            if(action)
            {
                Diamond(new Vector2(r.x+18,r.center.y),7,Rust);
                Diamond(new Vector2(r.xMax-18,r.center.y),7,Rust);
            }
            return Tap(r);
        }

        void GroveGui()
        {
            if(Modal)
            {
                Box(new Rect(0,0,W,H),new Color(.018f,.045f,.037f,.68f));
                if(book)Grimoire();
                else GroveMenu();
                return;
            }
            if(Event.current.type==EventType.Repaint)
            {
                GroveBoard();
                var foot=cam.WorldToScreenPoint(grovePlayer.transform.position);
                float height=cam.WorldToScreenPoint(grovePlayer.transform.position+cam.transform.up*map.Spacing*1.68f).y;
                var p=new Vector2(foot.x,Screen.height-height)/Unit;
                p.y-=6+2*Mathf.Cos(Time.time*3);
                if(p.y>80&&p.y<H-50&&p.x>15&&p.x<W-15)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        var tip=p+new Vector2(9*side,-6);
                        Line(p,tip,Pine,7);
                        Line(p,tip,mage.Charging?Tints[mage.Selected]:Gilt,3.5f);
                    }
                }
                mage.PaintPortrait();
            }
            // A compact brass crest for the Core and an unbroken, readable health bar.
            Vignette(new Rect(30,24,208,46),Pine,22);
            Disc(new Vector2(50,47),31,Brass);
            Disc(new Vector2(50,47),29,Pine);
            Rune(new Vector2(50,47),26,0,GoldInk);
            Diamond(new Vector2(50,47),17,Mint);
            Diamond(new Vector2(50,43),8,Ivory);
            Center(new Rect(82,26,144,24),"CORE     "+lastHp+" / 24",16,Cream,true);
            for(int i=0;i<24;i++)Box(new Rect(89+5.4f*i,53,4.7f,6),i<lastHp?(lastHp<9?Coral:Mint):Velvet);
            Vignette(new Rect(W/2-100,14,200,57),Pine,24);
            Center(new Rect(W/2-100,19,200,28),endless?"ENDLESS   "+Wave:"WAVE   "+Wave+" / 8",19,Cream,true);
            for(int i=0;i<8;i++)Diamond(new Vector2(W/2+(i-3.5f)*16,55),i==(Wave-1)%8?8:5,i<=(Wave-1)%8?Gilt:Velvet);
            Vignette(new Rect(W-215,24,113,44),Pine,21);
            Disc(new Vector2(W-191,46),12,Brass);
            Disc(new Vector2(W-191,46),10,Gilt);
            Diamond(new Vector2(W-191,46),7,Brass);
            Center(new Rect(W-175,24,66,44),Gold.ToString(),21,Gilt,true);
            var gear=GearButton;
            Vignette(gear,gear.Contains(Pointer)?Velvet:Pine,24);
            for(int i=-1;i<=1;i++)Box(new Rect(gear.center.x-11,gear.center.y+7*i,22,2),Cream);
            if(Tap(gear)){Overlay(false,true);return;}

            Rect bookIcon=BookButton;
            Vignette(bookIcon,bookIcon.Contains(Pointer)?Velvet:Pine,22);
            var b=bookIcon.center;
            for(int i=-1;i<=1;i+=2)
            {
                var p=b+new Vector2(11*i,-2);
                Box(new Rect(p.x-10,p.y-14,20,30),Cream,3);
                for(int j=0;j<3;j++)Box(new Rect(p.x-6,p.y-7+j*6,12,1.4f),Brass);
                Line(p+new Vector2(i*10,19),b+new Vector2(0,21),Gilt,2);
            }
            if(bookIcon.Contains(Pointer))Tooltip(b.x,H-140,"Grimoire   G");
            if(Tap(bookIcon)){Overlay(true);return;}

            if(Phase==Stage.Plan)
            {
                Incoming();
                Vignette(Tray,Pine,42);
                for(int i=0;i<6;i++)
                {
                    var p=new Vector2(W/2+(i-2.5f)*92,H-63);
                    var r=new Rect(p.x-42,p.y-40,84,94);
                    bool hovered=r.Contains(Pointer);
                    Color tone=Hue[i];
                    Disc(p,32,selected==i?Gilt:hovered?Cream:Brass);
                    Disc(p,selected==i?29:30.5f,selected==i?Color.Lerp(Pine,tone,.22f):Pine);
                    if(selected==i)Rune(p,28,0,GoldInk);
                    Glyph(p,i,tone,selected==i?facing:0);
                    Center(new Rect(p.x-40,p.y+31,80,24),Prices[i],17,Gold>=Cost[i]?Gilt:Coral,true);
                    if(hovered)Tooltip(p.x,H-154,Titles[i]+"    "+(i+1));
                    if(Tap(r)){selected=i;sound.Cue(9);}
                }
                if(Engraved(StartButton,"Start Wave",true)){Launch();return;}
                if(test>0)Tooltip(W/2,H-160,$"Test   {Mathf.CeilToInt(test)}");
                else if(Time.unscaledTime<noticeEnd)Tooltip(W/2,H-162,notice);
            }
            else
            {
                SpellBelt();
                if(Engraved(SpeedButton,fast?"2x":"1x")){fast=!fast;Time.timeScale=fast?2:1;}
                if(Engraved(PauseButton,"II"))Overlay(false);
            }
        }

        void Tooltip(float x,float y,string message)
        {
            float width=Mathf.Clamp(message.Length*9+36,115,560);
            var r=new Rect(Mathf.Clamp(x-width/2,10,W-width-10),y,width,36);
            Vignette(r,Pine,13);
            Center(r,message,16,Cream,true);
        }
        void DrawCreature(Rect r,HexEnemyProperty data,bool boss)
        {
            var s=data.sprite;
            Rect uv=s.rect;
            var t=s.texture;
            GUI.color=boss?Coral:Color.white;
            float k=Mathf.Min(r.width/uv.width,r.height/uv.height);
            GUI.DrawTextureWithTexCoords(new Rect(r.center.x-k*uv.width*.5f,r.center.y-k*uv.height*.5f,k*uv.width,k*uv.height),t,
                new Rect(uv.x/t.width,uv.y/t.height,uv.width/t.width,uv.height/t.height));
            GUI.color=Color.white;
        }
        void Incoming()
        {
            if(forecast.Count==0)return;
            Vignette(new Rect(W-165,90,142,forecast.Count*54+12),Pine,16);
            for(int i=0;i<forecast.Count;i++)
            {
                var creature=forecast[i];
                float y=96+54*i;
                Center(new Rect(W-159,y,28,54),creature.gate.ToString(),16,Gilt,true);
                DrawCreature(new Rect(W-128,y+4,45,45),creature.data,creature.boss);
                Center(new Rect(W-84,y,55,54),"x"+creature.count,17,creature.boss?Coral:Cream,true);
                if(new Rect(W-165,y,142,54).Contains(Pointer))
                    Tooltip(W-300,y+9,(creature.boss?"Codex":creature.data.displayName)+"   "+creature.health+" HP");
            }
        }
        void SpellBelt()
        {
            Vignette(Tray,Pine,48);
            for(int i=0;i<3;i++)
            {
                var p=new Vector2(W/2+(i-1)*116,H-61);
                var r=new Rect(p.x-52,p.y-41,104,92);
                var tone=mage.Remaining(i)>0?Tints[i]:Edge;
                Disc(p,35,i==mage.Selected?Gilt:Brass);
                Disc(p,i==mage.Selected?32:34,Velvet);
                Rune(p,31,0,tone);
                Sigil(p,i,tone);
                int n=mage.Capacity(i);
                for(int j=0;j<n;j++)Diamond(p+new Vector2((j-(n-1)*.5f)*15,43),8,j<mage.Remaining(i)?tone:Edge);
                if(r.Contains(Pointer))Tooltip(p.x,H-161,Arts[i]+"   "+(i+1));
                if(Tap(r))SelectSpell(i);
            }
            if(mage.Charging)
            {
                float progress=Mathf.Clamp01(mage.Progress);
                Box(new Rect(W/2-135,H-121,270,5),Pine);
                Box(new Rect(W/2-135,H-121,270*progress,5),Tints[mage.Selected]);
            }
            if(!mage.Charging&&!string.IsNullOrEmpty(mage.Feedback))Tooltip(W/2,H-164,mage.Feedback);
            if(enemies.EclipseBossFraction>0)
            {
                Vignette(new Rect(W/2-134,80,268,50),Pine,12);
                Center(new Rect(W/2-128,84,256,23),"BLACK CODEX",16,Cream,true);
                Box(new Rect(W/2-110,113,220*enemies.EclipseBossFraction,6),Coral);
            }
        }
        void GroveBoard()
        {
            if(Phase!=Stage.Plan)return;
            for(int i=0;i<3;i++)
            {
                Vector2 p=Project((vale?ValePaths.Gates:Gates)[i]);
                if(p.x<18||p.x>W-18||p.y<115||p.y>H-72)continue;
                var q=p+new Vector2(i==1?39:(i-1)*34,-33);
                bool active=(enemies.EclipseGates(Wave)&(1<<i))!=0;
                Disc(q,16,active?Gilt:Brass);
                Disc(q,14,Pine);
                Center(new Rect(q.x-14,q.y-14,28,28),((char)('A'+i)).ToString(),16,active?Gilt:Cream,true);
            }
            foreach(var pair in pieces)
            {
                var item=pair.Value;
                var p=Project(pair.Key);
                if(p.x<0||p.x>W||p.y<0||p.y>H)continue;
                var dest=Project(pair.Key.GetNeighbor((item.dir+(item.slot==5?5:0))%6));
                Vector2 axis=(dest-p).normalized;
                Arrow(p+axis*11,p+axis*23,Gilt);
                if(item.slot>=3)Ports(pair.Key,item.slot,item.dir,false);
            }
            if(!inside)return;
            var point=Project(hover);
            bool occupied=pieces.TryGetValue(hover,out var piece);
            if(!occupied&&((vale?ValePaths.Road(hover):GrovePaths.Road(hover))||hover==mage.Cell)){Hex(point,Coral);return;}
            int slot=occupied?piece.slot:selected;
            Hex(point,occupied||Gold>=Price(slot)?Mint:Coral);
            Ports(hover,slot,occupied?piece.dir:facing,true);
        }
    }
}