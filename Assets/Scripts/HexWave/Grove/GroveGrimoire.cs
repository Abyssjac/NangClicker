using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class EclipseRun
    {
        static readonly string[] Bestiary={"Slime","Goblin","Tome","Black Codex"};
        static readonly string[] TowerNotes={
            "Follow a straight stretch of road. Try aiming up the shared lane from just below the crystal.",
            "The front widens with distance. Face the two bends above the Core to sweep different lanes at once.",
            "Bursts around the next tile. Place your outlet beside a junction, then gather a group with Gravity Well.",
            "Pulses on its own and boosts incoming energy. Point it into a cannon from behind or into a Prism.",
            "Splits one pulse across three directions. Add an Amp after a split to restore a stronger branch.",
            "Turns incoming energy left by one hex side. Route around occupied cells or into a cannon from the side."
        };
        static readonly string[] SpellNotes={
            "Raise a wave on the target. Aim near an input port to excite a tower or interrupt a tight pack.",
            "Strike a wider area with a ring of energy. Start chanting before a group reaches a junction.",
            "Draw enemies along their own roads toward the nearest point to your seal. Hold them for a volley. The Codex resists the pull."
        };
        static readonly string[] EnemyNotes={
            "Steady, closely spaced groups. Place a Fan where their route joins another stream.",
            "Fast enough to slip between volleys. Intercept them at the first bend or gather them with Gravity Well.",
            "A slow, sturdy spellbook. Start dealing damage early. Each survivor costs two Core points.",
            "The last wave brings this tome through gate B. One arrival destroys the Core. Defend the northern approach as well as the junction."
        };
        static readonly Key_HexEnemyPP[] CreatureKeys={Key_HexEnemyPP.Moss,Key_HexEnemyPP.Swift,Key_HexEnemyPP.Granite,Key_HexEnemyPP.Granite};

        void GroveMenu()
        {
            float x=W/2-225,y=H/2-247;
            bool won=Phase==Stage.Won;
            Vignette(new Rect(x,y,450,494),Pine,23);
            Rune(new Vector2(x+225,y+59),37,0,Gilt);
            Rune(new Vector2(x+225,y+59),27,2,Cream);
            Center(new Rect(x,y+99,450,43),menu?"The Grove":won?"The grove stands":Finished?"Core shattered":"Paused",31,Cream,true);
            if(menu)
            {
                if(Engraved(new Rect(x+39,y+159,178,50),sound.Muted?"Sound off":"Sound on"))sound.Muted=!sound.Muted;
                if(Engraved(new Rect(x+233,y+159,178,50),"Grimoire")){Overlay(true);return;}
                Center(new Rect(x,y+228,450,32),"START A NEW RUN",15,Gilt,true);
                for(int i=0;i<4;i++)
                {
                    var rect=new Rect(x+39+(i%2)*194,y+268+i/2*63,178,51);
                    if(Engraved(rect,Modes[i])){Restart(i);return;}
                }
                Center(new Rect(x,y+388,450,27),"Trident, Twin Halo and Starfall begin at wave 9.",15,Cream);
                if(Engraved(new Rect(x+116,y+422,218,49),"Back",true))CloseOverlay();
                return;
            }
            Center(new Rect(x,y+154,450,34),$"Wave {Wave}    /    {enemies.Killed} slain    /    Core {lastHp}",18,Cream);
            Center(new Rect(x,y+187,450,32),$"{(int)Elapsed/60:00}:{(int)Elapsed%60:00}   in battle",17,Gilt);
            if(!Finished)
            {
                if(Engraved(new Rect(x+60,y+248,330,54),"Resume",true)){CloseOverlay();return;}
            }
            else if(won)
            {
                if(Engraved(new Rect(x+60,y+248,330,54),"Continue into Endless",true)){ContinueRun();return;}
            }
            else Center(new Rect(x,y+252,450,44),"Try a Fan at the second junction.",19,Cream);
            if(Engraved(new Rect(x+60,y+318,330,54),"Restart "+Modes[Mode])){Restart(Mode);return;}
            if(Engraved(new Rect(x+60,y+388,330,54),"Settings & modes"))Overlay(false,true);
        }

        GUIStyle prose;
        void Paragraph(Rect r,string text,int size=20)
        {
            prose??=new GUIStyle(GUI.skin.label){wordWrap=true,alignment=TextAnchor.UpperLeft,padding=new RectOffset()};
            prose.fontSize=size;
            prose.normal.textColor=Soot;
            GUI.Label(r,text,prose);
        }
        void Grimoire()
        {
            float x=W/2-505,y=H/2-300;
            Vignette(new Rect(x-16,y-16,1042,632),Pine,20);
            for(int side=0;side<2;side++)
            {
                float a=x+side*506;
                Box(new Rect(a,y+6,504,600),Brass,7);
                Box(new Rect(a,y,504,600),Paper,7);
                Box(new Rect(a+18,y+16,468,568),Brass,3);
                Box(new Rect(a+19,y+17,466,566),Paper,3);
                for(int i=0;i<2;i++)for(int j=0;j<2;j++)Diamond(new Vector2(a+19+466*i,y+17+566*j),8,Brass);
                for(int i=0;i<21;i++)
                    Box(new Rect(a+(side==0?503-i:i),y+4,1.2f,590),new Color(.28f,.13f,.03f,.17f*(1-i/21f)));
            }
            for(int i=0;i<Chapters.Length;i++)
            {
                var tab=new Rect(x+i*177,y-58,171,46);
                if(Engraved(tab,Chapters[i],chapter==i)){chapter=i;page=0;}
            }
            if(Engraved(new Rect(x+913,y-58,98,46),"Close")){CloseOverlay();return;}
            float left=x+48,right=x+560;
            Text(new Rect(left,y+40,410,49),Chapters[chapter],34,Soot,TextAnchor.MiddleLeft,true);
            Box(new Rect(left,y+102,404,2),Brass);
            if(chapter<3)
            {
                var contents=chapter==0?Titles:chapter==1?Arts:Bestiary;
                for(int i=0;i<contents.Length;i++)
                {
                    var entry=new Rect(left,y+123+i*69,408,61);
                    if(page==i||entry.Contains(Pointer))Box(entry,page==i?Pine:new Color(.81f,.69f,.42f,.35f),8);
                    Color ink=i==page?Cream:Soot;
                    var p=entry.position+new Vector2(38,31);
                    if(chapter==0)Glyph(p,i,ink);
                    else if(chapter==1)Sigil(p,i,ink);
                    else DrawCreature(new Rect(p.x-24,p.y-24,48,48),Creature(i),i==3);
                    Text(new Rect(entry.x+79,entry.y,230,61),contents[i],22,ink,TextAnchor.MiddleLeft,true);
                    if(chapter==0)Center(new Rect(entry.x+310,entry.y,95,61),Prices[i]+" g",18,ink);
                    if(Tap(entry))page=i;
                }
                Center(new Rect(right,y+40,393,48),contents[page],31,Rust,true);
                var centre=new Vector2(right+197,y+207);
                Rune(centre,106,0,Brass);
                if(chapter==0)
                {
                    TowerDiagram(centre,page);
                    var data=map.GetTurret(catalog[page].turret);
                    string stats=page<3?$"Charge  {data.requiredEnergy:0}       Output  {data.outputEnergy:0}":"Transfer reach    6 tiles";
                    Center(new Rect(right,y+314,393,35),stats,19,Rust,true);
                    Paragraph(new Rect(right,y+369,397,150),TowerNotes[page]);
                    Paragraph(new Rect(right,y+510,397,55),"Mint marks inputs. Gold marks outgoing waves.",16);
                }
                else if(chapter==1)
                {
                    Disc(centre,58,Pine);
                    Rune(centre,51,1,Tints[page]);
                    Sigil(centre,page,Tints[page]);
                    Center(new Rect(right,y+310,397,45),$"{mage.Capacity(page)} per wave    /    {mage.Seconds(page):0.00}s    /    {mage.CastRange(page)} tiles",18,Rust,true);
                    Paragraph(new Rect(right,y+364,397,133),SpellNotes[page],19);
                    Paragraph(new Rect(right,y+497,397,78),"Hold left click to chant. Release when ready. Moving or right-clicking cancels without spending a charge.",16);
                }
                else
                {
                    var data=Creature(page);
                    DrawCreature(new Rect(centre.x-81,centre.y-81,162,162),data,page==3);
                    Center(new Rect(right,y+310,397,42),page==3?"Lethal on arrival":"Core damage    "+data.baseDamage,19,Rust,true);
                    Paragraph(new Rect(right,y+370,397,165),EnemyNotes[page]);
                }
                return;
            }
            if(chapter==3)
            {
                Paragraph(new Rect(left,y+128,404,174),"Cannons gain 27 energy each beat. An Amp sends up to 100. Feed its output into a Prism to divide energy across three paths. Each third plus a beat can power a Lance.",19);
                Paragraph(new Rect(left,y+316,404,120),"From wave four, choose a rite between waves. Tempo shortens the beat to 1.9 seconds. Echo repeats a triggered Prism or Bend.",19);
                for(int i=0;i<2;i++)
                    if(Engraved(new Rect(left+205*i,y+465,189,53),i==0?"Tempo":"Echo",rite==i)&&Phase==Stage.Plan)
                    {rite=i;Rebuild();}
                Center(new Rect(right,y+40,393,49),"Field notes",31,Rust,true);
                Paragraph(new Rect(right,y+122,397,165),"Press T while planning to test for seven seconds. These figures show average damage per road tile. Repeat after rebuilding to compare.",19);
                if(hasResult)
                {
                    for(int i=0;i<3;i++)
                    {
                        int n=GrovePaths.Lanes[i].Length-1;
                        int current=Mathf.RoundToInt((float)trialDamage[i]/n);
                        int change=current-Mathf.RoundToInt((float)priorDamage[i]/n);
                        string diff=hasPrior?change.ToString("+0;-0;0"):"";
                        Text(new Rect(right,y+286+i*58,380,50),$"Gate {(char)('A'+i)}         {current}          {diff}",24,Soot);
                    }
                    Text(new Rect(right,y+488,390,40),Shots+" shots     /     "+Relays+" transfers",20,Rust);
                }
                else Center(new Rect(right,y+295,397,59),"No completed test this wave",19,Rust);
            }
            else
            {
                Text(new Rect(right,y+40,396,49),"Spellcraft",34,Soot,TextAnchor.MiddleLeft,true);
                Box(new Rect(right,y+102,396,2),Brass);
                Paragraph(new Rect(left,y+130,405,427),
                    "PLANNING\n\n1 to 6    Choose a tower\nLeft click    Build or rotate a tower\nRight click    Sell for a full refund\nQ / E / R    Turn preview\nZ    Undo the last change\nT    Test the network\nSpace    Start the wave\n\nCAMERA\n\nScroll    Zoom toward the pointer\nMiddle drag    Pan\nF    Follow the mage\nHome    Return to the full field",19);
                Paragraph(new Rect(right,y+130,396,427),
                    "WASD    Move the mage\n1 to 3    Choose a spell in battle\n\nHold left click on a reachable tile to begin a chant. Release once the circle is full. Early release, movement or right click cancels the chant.\n\nEach spell has its own charges. They refill at the beginning of each wave. Enemies ignore the mage, but towers block movement.\n\nSpace    Pause or resume in battle\nG    Open or close this book\nEsc    Settings or back",19);
            }
        }
        static HexEnemyProperty Creature(int index)=>JackyUtility.PropertyDatabaseManager.Instance.GetDatabase<HexEnemyDatabase>().GetByEnum(CreatureKeys[index]);

        void TowerDiagram(Vector2 c,int slot)
        {
            // Local north for all diagrams. Amber shows the footprint for a cannon.
            var data=map.GetTurret(catalog[slot].turret);
            Vector2 p=c+new Vector2(0,slot<3?50:5);
            Disc(c,98,Pine);
            if(slot<3)
            {
                var region=map.GetTurretWave(data.wave).region;
                float r=1;
                foreach(var cell in region)r=Mathf.Max(r,cell.ToLocalPosition(1).magnitude+1);
                float step=125/r;
                if(slot==2){p=c+new Vector2(0,step);step=Mathf.Min(25,step);}
                foreach(var cell in region)
                {
                    var o=cell.Rotate(5).ToLocalPosition(step);
                    var q=p+new Vector2(o.x,-o.z-step);
                    if((q-c).magnitude<93)Seal(q,step*.48f,Brass);
                }
            }
            foreach(int input in data.inputs)
            {
                int d=(input+5)%6;
                Arrow(p+Vector(d,42),p+Vector(d,21),Mint);
            }
            foreach(int output in data.outputs)
            {
                int d=(output+5)%6;
                Arrow(p+Vector(d,19),p+Vector(d,slot<3?55:71),Gilt);
            }
            Disc(p,19,Velvet);
            Glyph(p,slot,Cream);
        }
    }
}