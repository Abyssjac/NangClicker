using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Cmd=NangClicker.HexWave.ValeUI.Command;
using Shape=NangClicker.HexWave.ValeUIMark.Shape;

namespace NangClicker.HexWave.Editor
{
    public static partial class ValeUIBuilder
    {
        const string LossAdvice="Cast Pulse on a cannon's mint input to fire it.";
        const string DebugHint="Choose a layout to start a new run.\nThe four presets begin at wave 9.";
        const string EnergyGuide="Cannons need energy to fire. Cast Pulse on a mint input or feed it from an Amp. Prisms split energy into thirds. Cannons store each share.";
        const string RitesGuide="Choose a rite between waves from wave 4.\n\nTempo cuts the beat to 1.9 seconds. Focus adds 50% to partial charges at cannons. A third becomes a half.";
        const string TrialGuide="Press T to test automatic fire for seven seconds. Towers without a power source stay silent. Compare damage per road tile after each change.";
        const string PlanGuide="<b>PLANNING</b>\n\n1 to 6<pos=124>Choose a tower\nLeft click<pos=124>Build or turn a tower\nRight click<pos=124>Sell for a full refund\nQ / E / R<pos=124>Rotate the preview\nZ<pos=124>Undo the last change\nT<pos=124>Test automatic fire\nSpace<pos=124>Start the wave\n\n<b>CAMERA</b>\n\nMiddle drag<pos=138>Pan the field\nScroll<pos=138>Zoom to cursor\nHome<pos=138>Restore full view";
        const string BattleGuide="<b>BATTLE</b>\n\nWASD<pos=100>Move the mage\n1 to 3<pos=100>Choose a spell\nTab<pos=100>Enter or leave overview\n\nOverview locks movement and casting. Enemies keep moving.\n\nHold left click to chant. Release to cast once charged. Move or right-click to cancel. Pulse is unlimited. Other spells refill each wave.\n\n<b>SHORTCUTS</b>\n\nSpace<pos=100>Pause or resume\nG<pos=100>Open or close the Grimoire\nEsc<pos=100>Settings or back";
        static RectTransform Window(string name,float height,string title)
        {
            var r=Panel(ui.shade.transform,name,-245,-height*.5f,490,height,Mid);
            Art(r,"Sigil",Asset("PlaceHolders/MagicCircles/Circle_Outer"),204,16,82,82,Gold);
            Art(r,"Medallion",Asset("PlaceHolders/MagicCircles/Circle_Core"),197,9,96,96,Paper);
            if(title!=null)Text(r,"Heading",title,20,106,450,50,32,Paper,true);
            Art(r,"Divider",null,52,171,386,1,Edge);
            Mark(r,"Keystone",Shape.Diamond,238,165,14,14,Gold);
            r.gameObject.SetActive(false);
            return r;
        }

        static void BuildWindows()
        {
            var root=Layer(ui.transform,"02  Overlays");
            ui.shade=root.gameObject;
            root.gameObject.AddComponent<Image>().color=new Color(.012f,.061f,.055f,.72f);
            var pause=Window("Pause",474,"Paused");ui.pause=pause.gameObject;
            ui.pauseInfo=Text(pause,"Battle summary","",24,187,442,66,19,Paper);
            Action(pause,"Resume","Resume",52,264,386,54,Cmd.Close,main:true);
            Action(pause,"Settings","Settings",52,330,386,50,Cmd.Settings);
            Action(pause,"Restart","Restart campaign",52,392,386,50,Cmd.Campaign);

            var options=Window("Settings",534,"Rune Vale");ui.settings=options.gameObject;
            ui.soundState=Action(options,"Sound","Sound on",52,193,386,50,Cmd.Sound).GetComponentInChildren<TMP_Text>();
            ui.environmentState=Action(options,"Forest","Scenery on",52,255,386,50,Cmd.Environment).GetComponentInChildren<TMP_Text>();
            Action(options,"Book","Grimoire",52,317,386,50,Cmd.Book);
            Action(options,"Restart","Restart campaign",52,379,386,50,Cmd.Campaign);
            Action(options,"Back","Back to field",52,441,386,54,Cmd.Close,main:true);

            var end=Window("Results",440,null);ui.result=end.gameObject;
            ui.victory=Text(end,"Victory","The Vale stands",15,102,460,52,33,Gold,true).gameObject;
            ui.defeat=Text(end,"Defeat","Core shattered",15,102,460,52,33,Paper,true).gameObject;
            ui.resultInfo=Text(end,"Run summary","",20,180,450,84,20,Snow);
            ui.proceed=Action(end,"Continue","Continue into Endless",52,276,386,54,Cmd.Continue,main:true).gameObject;
            ui.retry=Text(end,"Advice",LossAdvice,20,276,450,54,18,Gold).gameObject;
            Action(end,"Restart","Start a new campaign",52,345,386,54,Cmd.Campaign);
            ui.defeat.SetActive(false);ui.retry.SetActive(false);

            var debug=Window("F8  |  Layout testing",511,"Layout testing");ui.debug=debug.gameObject;
            Text(debug,"Hint",DebugHint,25,188,440,68,19,Paper);
            string[] names={"Campaign","Trident","Twin Halo","Starfall"};
            for(int i=0;i<4;i++)Action(debug,names[i],names[i],39+i%2*211,270+i/2*66,201,55,Cmd.Debug,i);
            Action(debug,"Back","Close    F8",39,422,412,54,Cmd.Close,main:true);
        }

        static readonly string[] chapterNames={"Towers","Spells","Bestiary","Resonance","Controls"};
        static readonly string[] creatures={"Slime","Goblin","Tome","Black Codex"};
        static readonly string[] artNames={"slime","goblin","book","book"};
        static readonly string[][] notes={
            new[]{
                "Aim down a straight road. Cast Pulse on a mint input tile to fire through the column. Cannons never charge on their own.",
                "Cover two bends with a spreading wave. Feed a mint input with Pulse or a relay. Attack waves cannot power other towers.",
                "Feed a mint input with Pulse or a relay. A ring erupts on the next tile. Gather enemies there with Gravity Well.",
                "Keep the inlet clear to send power every beat. Connect a relay directly behind the Amp and it only boosts the signals it receives.",
                "Each outlet receives a third of the incoming energy. Cannons store each share. With Focus, a 100-point split gives each cannon 50.",
                "Turn a pulse one hex side to the left. Place a Bend where a straight connection would cross an occupied tile."
            },
            new[]{
                "Hold for 0.35 seconds, then release to cast. Land directly on a mint input tile to power a tower. The spreading wave only deals damage.",
                "Strike the centre and six points around it. Overlapping waves deal damage but carry no energy. Chant before the pack arrives.",
                "Draw enemies off the road for 4.5 seconds. They stop against towers and terrain, then return to their exact place on the path."
            },
            new[]{
                "A steady procession. Send waves along a straight approach or use a Fan to cover two neighbouring turns.",
                "A quick runner that slips between volleys. Intercept it early or hold it in a Gravity Well.",
                "A slow, armoured spellbook. Start dealing damage early and give a second cannon a clear shot near the Core.",
                "In the campaign it enters through gate B. One arrival destroys the Core. Layer damage along the whole route."
            }
        };

        static void Body(Transform p,string title,string text,float x,float y,float w,float h,float size=20)
        {
            Text(p,title,text,x,y,w,h,size,Dark,false,TextAlignmentOptions.TopLeft).lineSpacing=6;
        }

        static void BuildBook()
        {
            var book=Panel(ui.shade.transform,"Grimoire",-540,-299,1080,658,Mid);
            ui.book=book.gameObject;
            ui.chapters=new ValeUI.Chapter[5];
            ui.diagrams=new ValeUIMark[6];
            for(int j=0;j<2;j++)
            {
                var page=Mark(book,j==0?"Index paper":"Entry paper",Shape.Panel,16+j*525,15,523,628,Paper,2);
                page.bevel=5;
                Mark(page.transform,"Inset",Shape.Panel,14,14,495,600,Paper,1);
                for(int i=0;i<4;i++)Mark(page.transform,"Stud",Shape.Diamond,8+494*(i%2),8+599*(i/2),13,13,Edge);
                Art(page.transform,"Heading rule",null,46,97,430,2,Edge);
                for(int k=0;k<5;k++)
                    Art(page.transform,"Binding shade",null,j==0?517-k*6:k*6,3,6,622,new Color(.24f,.09f,.03f,.14f-.026f*k));
            }
            for(int j=0;j<5;j++)
            {
                var name=chapterNames[j];
                var tab=Action(book,name+" tab",name,1+183*j,-57,176,49,Cmd.Chapter,j);
                var chapter=ui.chapters[j]=new ValeUI.Chapter();
                chapter.accent=Underline(tab,176,49,j==0);
                var panel=Layer(book,name);
                chapter.root=panel.gameObject;
                Text(panel,"Heading",name,63,47,415,50,32,Leaf,true,TextAlignmentOptions.Left);
                if(j<3)BuildIndex(panel,j,chapter);
                else if(j==3)BuildResonance(panel);
                else BuildControls(panel);
                panel.gameObject.SetActive(j==0);
            }
            Action(book,"Close","Close",939,-57,140,49,Cmd.Close);
            ui.book.SetActive(false);
        }

        static void BuildIndex(RectTransform p,int section,ValeUI.Chapter chapter)
        {
            string[] names=section==0?towers:section==1?spells:creatures;
            chapter.entries=new GameObject[names.Length];chapter.selected=new GameObject[names.Length];
            chapter.stats=new TMP_Text[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                int glyph=section==0?i:i+6;
                var button=Action(p,names[i]+" bookmark",null,62,136+75*i,428,65,Cmd.Entry,i);
                chapter.selected[i]=Underline(button,428,65,i==0);
                Color tint=i==3?new Color(1,.61f,.61f):Color.white;
                if(section==2)Art(button.transform,"Portrait",Asset("Enemies/"+artNames[i]),9,5,59,55,tint);
                else Mark(button.transform,"Mark",Shape.Glyph,18,12,40,40,inks[glyph]).glyph=glyph;
                Text(button.transform,"Caption",names[i],83,0,278,65,21,Snow,true,TextAlignmentOptions.Left);
                if(section==0)Text(button.transform,"Price",prices[i]+" g",320,0,89,65,19,Gold,true);
                var entry=Rect(p,names[i]+" page",587,46,430,550);
                chapter.entries[i]=entry.gameObject;
                Text(entry,"Heading",names[i],0,0,430,50,32,Rust,true);
                Art(entry,"Engraving",Asset("PlaceHolders/MagicCircles/Circle_Outer"),75,62,280,280,Edge);
                if(section==0)
                {
                    var diagram=Mark(entry,"Actual tower ports",Shape.Diagram,102,88,226,226,inks[i]);
                    diagram.glyph=i;
                    ui.diagrams[i]=diagram;
                }
                else if(section==1)
                {
                    Mark(entry,"Wax seal",Shape.Seal,113,99,204,204,Night,2);
                    Art(entry,"Runes",Asset("PlaceHolders/MagicCircles/Circle_Runes"),88,74,254,254,inks[glyph]);
                    Mark(entry,"Sigil",Shape.Glyph,167,153,96,96,inks[glyph]).glyph=glyph;
                }
                else Art(entry,"Illustration",Asset("Enemies/"+artNames[i]),117,97,196,208,tint);
                chapter.stats[i]=Text(entry,"Live values","",0,331,430,49,18,Rust,true);
                Body(entry,"Field guide",notes[section][i],0,390,430,130);
                if(section<2)
                    Body(entry,"Key",section==0?"Mint arrows receive energy. Gold arrows send it.":"Distant targets snap to your reach. Hold to chant, then release when the runes align.",0,530,430,41,16);
                entry.gameObject.SetActive(i==0);
            }
        }

        static void BuildResonance(RectTransform p)
        {
            Body(p,"Energy",EnergyGuide,63,145,420,149);
            Body(p,"Rites",RitesGuide,63,306,420,165);
            ui.rites=new Button[2];ui.riteAccents=new GameObject[2];
            for(int i=0;i<2;i++)
            {
                var b=Action(p,i==0?"Tempo":"Focus",i==0?"Tempo":"Focus",63+i*220,485,206,58,i==0?Cmd.Tempo:Cmd.Focus);
                ui.rites[i]=b;ui.riteAccents[i]=Underline(b,206,58,i==0);
            }
            ui.resonanceStatus=Text(p,"Availability","",63,555,425,42,17,Rust,true);
            Text(p,"Heading","Field notes",587,47,420,50,32,Leaf,true,TextAlignmentOptions.Left);
            Body(p,"Instructions",TrialGuide,587,145,420,151);
            ui.fieldNotes=Text(p,"Results","",587,310,427,252,21,Rust,true,TextAlignmentOptions.TopLeft);
            ui.fieldNotes.lineSpacing=14;
        }

        static void BuildControls(RectTransform p)
        {
            Text(p,"Heading","Spellcraft",587,47,420,50,32,Leaf,true,TextAlignmentOptions.Left);
            Body(p,"Building",PlanGuide,63,141,428,467);
            Body(p,"Battle",BattleGuide,587,141,428,467);
        }
    }
}
