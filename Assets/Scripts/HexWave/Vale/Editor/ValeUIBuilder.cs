using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Cmd=NangClicker.HexWave.ValeUI.Command;
using Shape=NangClicker.HexWave.ValeUIMark.Shape;

namespace NangClicker.HexWave.Editor
{
    public static partial class ValeUIBuilder
    {
        static readonly Vector2 TL=new(0,1),TR=new(1,1),TC=new(.5f,1),BL=new(0,0),BR=new(1,0),
            BC=new(.5f,0),Mid=new(.5f,.5f);
        static readonly Color Pine=Ink(0x123430), Night=Ink(0x0a2524), Edge=Ink(0xb79354),
            Mint=Ink(0x96eac0), Gold=Ink(0xf5d080), Paper=Ink(0xf6eacc), Snow=Ink(0xfff6df),
            Moss=Ink(0x235147), Rust=Ink(0x883f28), Leaf=Ink(0x304b3b), Dark=Ink(0x2f2824);
        static readonly Color[] inks={Ink(0xff9380),Ink(0xffb384),Ink(0xff9dcd),Ink(0xfad05f),
            Ink(0x91e4a5),Ink(0xa6d7ff),Ink(0x7df3e0),Ink(0xffde80),Ink(0xd7b5ff)};
        static readonly string[] towers={"Lance","Fan","Nova","Amp","Prism","Bend"};
        static readonly string[] spells={"Pulse","Starfall","Gravity Well"};
        static readonly int[] prices={30,35,40,20,10,10};
        static TMP_FontAsset font;
        static ValeUI ui;
        static Color Ink(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Sprite Asset(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Visuals/"+name+".png");

        [MenuItem("Tools/Rune Vale/Repair canvas renderers")]
        public static void RepairRenderers()
        {
            if(Application.isPlaying)return;
            var canvas=Object.FindFirstObjectByType<ValeUI>();
            if(!canvas)return;
            foreach(var m in canvas.GetComponentsInChildren<ValeUIMark>(true))
            {
                if(!m.TryGetComponent<CanvasRenderer>(out _))
                    m.gameObject.AddComponent<CanvasRenderer>();
                m.SetAllDirty();
            }
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        }

        [MenuItem("Tools/Rune Vale/Add editable interface")]
        public static void Build()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying)throw new System.InvalidOperationException("Build in Edit Mode.");
            foreach(var root in scene.GetRootGameObjects())
                if(root.GetComponentInChildren<ValeUI>(true))
                    throw new System.InvalidOperationException("Vale UI already exists. Manual edits preserved.");

            font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var go=new GameObject("Rune Vale  |  Interface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            go.GetComponent<Canvas>().sortingOrder=20;
            var scale=go.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1600,900);
            scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            ui=go.AddComponent<ValeUI>();
            EventSystem events=null;
            foreach(var item in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(item.gameObject.scene!=scene)continue;
                if(!events)events=item;
                else item.enabled=false;
            }
            if(!events)events=new GameObject("Vale  |  EventSystem",typeof(EventSystem),typeof(StandaloneInputModule)).GetComponent<EventSystem>();
            events.enabled=true;
            events.gameObject.SetActive(true);
            foreach(var module in events.GetComponents<BaseInputModule>()) module.enabled=module is StandaloneInputModule;
            if(!events.TryGetComponent<StandaloneInputModule>(out _))events.gameObject.AddComponent<StandaloneInputModule>();
            events.sendNavigationEvents=false;
            events.firstSelectedGameObject=null;
            BuildField();
            BuildWindows();
            BuildBook();
            ui.shade.SetActive(false);
            EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(scene);
            ui=null;
        }

        static RectTransform Rect(Transform parent,string title,float x,float y,float w,float h,Vector2? anchor=null)
        {
            var r=(RectTransform)new GameObject(title,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=anchor??TL;
            r.sizeDelta=new Vector2(w,h);
            r.anchoredPosition=new Vector2(x+w*.5f,-y-h*.5f);
            return r;
        }
        static RectTransform Layer(Transform parent,string name)
        {
            var r=Rect(parent,name,0,0,0,0);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
            return r;
        }
        static TMP_Text Text(Transform p,string title,string content,float x,float y,float w,float h,
            float size,Color tone,bool bold=false,TextAlignmentOptions align=TextAlignmentOptions.Center)
        {
            var t=Rect(p,title,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            t.font=font;
            t.color=tone;
            t.fontSize=size;
            t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            t.alignment=align;
            t.raycastTarget=false;
            t.text=content;
            return t;
        }
        static Image Art(Transform p,string title,Sprite sprite,float x,float y,float w,float h,Color tint)
        {
            var a=Rect(p,title,x,y,w,h).gameObject.AddComponent<Image>();
            a.sprite=sprite;
            a.color=tint;
            a.preserveAspect=sprite;
            a.raycastTarget=false;
            return a;
        }
        static ValeUIMark Mark(Transform p,string title,Shape kind,float x,float y,float w,float h,
            Color tone,float stroke=0,Vector2? anchor=null)
        {
            var m=Rect(p,title,x,y,w,h,anchor).gameObject.AddComponent<ValeUIMark>();
            m.shape=kind;m.stroke=stroke;m.color=tone;m.edge=Edge;
            m.raycastTarget=false;
            return m;
        }
        static RectTransform Panel(Transform p,string title,float x,float y,float w,float h,Vector2? anchor=null)
        {
            var m=Mark(p,title,Shape.Panel,x,y,w,h,Pine,1.5f,anchor);
            m.raycastTarget=true;
            return m.rectTransform;
        }
        static Button Action(Transform p,string title,string label,float x,float y,float w,float h,Cmd code,int index=0,
            bool main=false,Vector2? anchor=null,float size=18)
        {
            var face=Mark(p,title,Shape.Panel,x,y,w,h,main?Gold:Moss,main?2:1,anchor);
            face.edge=main?Edge:new Color32(120,139,103,255);
            face.raycastTarget=true;
            var b=face.gameObject.AddComponent<Button>();
            b.targetGraphic=face;
            var cb=b.colors;
            cb.colorMultiplier=1.3f;
            cb.normalColor=cb.selectedColor=new Color(.77f,.77f,.77f);
            cb.highlightedColor=new Color(.94f,.94f,.94f);
            cb.pressedColor=new Color(.65f,.65f,.65f);
            cb.disabledColor=new Color(.48f,.48f,.48f,.74f);
            cb.fadeDuration=.08f;
            b.colors=cb;
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            UnityEventTools.AddIntPersistentListener(b.onClick,ui.Press,(int)code+index);
            if(label!=null)Text(b.transform,"Label",label,3,0,w-6,h,size,main?Night:Snow,true);
            return b;
        }
        static GameObject Underline(Button b,float w,float h,bool on)
        {
            var mark=Art(b.transform,"Selection",null,7,h-5,w-14,3,Gold);
            mark.gameObject.SetActive(on);
            return mark.gameObject;
        }

        static void BuildField()
        {
            var field=Layer(ui.transform,"01  Field");
            ui.field=field.gameObject;
            var portrait=Rect(field,"Portrait",-14,-372,326,372,BL);
            ui.portraitGroup=portrait.gameObject.AddComponent<CanvasGroup>();
            ui.portraitGroup.blocksRaycasts=false;
            ui.rings=new Image[3];
            string[] rune={"big","middle","small"};
            for(int i=0;i<3;i++)
            {
                var ring=Art(portrait,rune[i]+" rune",Asset("PlaceHolders/PortraitRunes/"+rune[i]+"_rune"),-20,-37,370,370,Gold);
                ui.rings[i]=ring;
                ring.gameObject.SetActive(false);
            }
            ui.portrait=Art(portrait,"Chant animation",Asset("CharSide/Char_Idle_0"),0,0,326,372,Color.white);
            var health=Panel(field,"Core",24,20,252,68);
            Mark(health,"Coin rim",Shape.Seal,9,7,54,54,Night,1);
            Art(health,"Heart",Asset("PlaceHolders/ThreeGates/Base_Crystal"),14,11,44,44,Color.white);
            Text(health,"Title","CORE",78,10,67,28,17,Mint,true,TextAlignmentOptions.Left);
            ui.hp=Text(health,"Health","24 / 24",145,9,84,28,21,Snow,true,TextAlignmentOptions.Right);
            Art(health,"Health track",null,78,45,151,8,Night);
            ui.healthFill=Art(health,"Health fill",null,78,45,151,8,Mint);
            ui.healthFill.rectTransform.pivot=new Vector2(0,.5f);
            ui.healthFill.rectTransform.anchoredPosition=new Vector2(78,-49);
            var wave=Panel(field,"Wave",-140,15,280,70,TC);
            ui.wave=Text(wave,"Index","WAVE  1 / 8",13,7,254,23,16,Gold,true);
            ui.waveName=Text(wave,"Encounter","First Light",10,28,260,35,24,Snow,true);
            for(int j=0;j<2;j++)Mark(wave,"Point",Shape.Diamond,24+j*218,15,12,12,Edge);
            var gold=Panel(field,"Treasury",-235,20,135,62,TR);
            Mark(gold,"Coin",Shape.Coin,16,15,32,32,Gold,2);
            ui.gold=Text(gold,"Gold","60",50,0,76,62,23,Gold,true);
            var settings=Action(field,"Settings",null,-86,20,62,62,Cmd.Settings,anchor:TR);
            Mark(settings.transform,"Menu",Shape.Menu,16,16,30,30,Snow);
            var guide=Action(field,"Grimoire",null,22,-80,172,58,Cmd.Book,anchor:BL);
            Mark(guide.transform,"Book",Shape.Codex,10,10,37,37,Paper);
            Text(guide.transform,"Caption","Grimoire",47,0,87,58,18,Snow,true);
            Text(guide.transform,"Key","G",138,0,26,58,16,Gold,true);
            var tip=Panel(field,"Notices",-264,-172,528,42,BC);
            ui.hint=tip.gameObject;
            ui.message=Text(tip,"Feedback","",10,0,508,42,17,Snow);
            ui.hint.SetActive(false);

            BuildPlan(Layer(field,"Planning"));
            BuildBattle(Layer(field,"Battle"));
        }

        static void BuildPlan(RectTransform plan)
        {
            ui.plan=plan.gameObject;
            var tray=Panel(plan,"Tower belt",-312,-122,624,111,BC);
            ui.towerAccent=new GameObject[6];ui.prices=new TMP_Text[6];ui.direction=new RectTransform[6];
            for(int i=0;i<6;i++)
            {
                var b=Action(tray,towers[i],null,8+102*i,8,98,95,Cmd.Tower,i);
                var p=b.transform;
                Text(p,"Hotkey",(i+1).ToString(),6,5,17,20,15,Gold,true);
                var m=Mark(p,"Port glyph",Shape.Glyph,32,6,34,34,inks[i]);m.glyph=i;ui.direction[i]=m.rectTransform;
                Text(p,"Tower name",towers[i],0,41,98,22,17,Snow,true);
                Mark(p,"Cost coin",Shape.Coin,27,68,14,14,Gold,1);
                ui.prices[i]=Text(p,"Price",prices[i].ToString(),41,62,34,24,17,Gold,true);
                ui.towerAccent[i]=Underline(b,98,95,i==0);
            }
            Action(plan,"Start wave","Start Wave   <size=68%>SPACE</size>",-276,-86,248,66,Cmd.Start,main:true,anchor:BR,size:21);
            var banner=Panel(plan,"Forecast",-230,99,206,42,TR);
            Text(banner,"Heading","INCOMING",6,0,194,42,16,Gold,true);
            ui.forecast=new ValeUI.Forecast[4];
            for(int i=0;i<4;i++)
            {
                var row=Panel(plan,"Group "+(i+1),-230,145+i*65,206,61,TR);
                ui.forecast[i]=new ValeUI.Forecast{
                    root=row.gameObject,
                    picture=Art(row,"Enemy",Asset("Enemies/slime"),38,4,54,53,Color.white),
                    gate=Text(row,"Gate","B",6,2,32,57,19,Gold,true),
                    details=Text(row,"Count and HP","x8\n12 HP",97,2,104,56,17,Snow,true,TextAlignmentOptions.Left)
                };
                row.gameObject.SetActive(i==0);
            }
        }

        static void BuildBattle(RectTransform battle)
        {
            ui.battle=battle.gameObject;
            var belt=Panel(battle,"Spell belt",-232,-120,464,108,BC);
            ui.spellAccent=new GameObject[3];ui.charges=new TMP_Text[3];
            for(int i=0;i<3;i++)
            {
                var b=Action(belt,spells[i],null,8+150*i,8,148,92,Cmd.Spell,i);
                Text(b.transform,"Hotkey",(i+1).ToString(),6,4,22,23,16,Gold,true);
                Mark(b.transform,"Spell seal",Shape.Glyph,57,6,34,34,inks[i+6]).glyph=i+6;
                Text(b.transform,"Spell name",spells[i],2,40,144,22,17,Snow,true);
                ui.charges[i]=Text(b.transform,"Charges","3 / 3",2,61,144,21,16,inks[6+i],true);
                ui.spellAccent[i]=Underline(b,148,92,i==0);
            }
            var speed=Action(battle,"Speed","1x",-214,-79,76,59,Cmd.Speed,anchor:BR,size:21);
            ui.speed=speed.GetComponentInChildren<TMP_Text>();
            Action(battle,"Pause","Pause",-126,-79,102,59,Cmd.Pause,anchor:BR,size:18);
            var tally=Panel(battle,"Enemy count",-235,96,211,44,TR);
            ui.battleCount=Text(tally,"Remaining","8 remaining",4,0,203,44,18,Snow);
            var banner=Panel(battle,"Black Codex",-142,94,284,54,TC);
            ui.boss=banner.gameObject;
            Text(banner,"Name","BLACK CODEX",0,3,284,28,17,Snow,true);
            Art(banner,"Life track",null,17,35,250,9,Night);
            ui.bossFill=Art(banner,"Life",null,17,35,250,9,Ink(0xed7263));
            ui.bossFill.rectTransform.pivot=new Vector2(0,.5f);
            ui.bossFill.rectTransform.anchoredPosition=new Vector2(17,-39.5f);
            var map=Panel(battle,"Overview",-222,-173,444,42,BC);
            ui.overview=map.gameObject;
            Text(map,"Hint","Overview     /     Press Tab to resume casting",4,0,436,42,17,Gold,true);
            ui.battle.SetActive(false);
        }
    }
}