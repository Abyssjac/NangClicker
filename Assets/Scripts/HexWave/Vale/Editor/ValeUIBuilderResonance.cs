using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cmd=NangClicker.HexWave.ValeUI.Command;
using Shape=NangClicker.HexWave.ValeUIMark.Shape;

namespace NangClicker.HexWave.Editor
{
    public static partial class ValeUIBuilder
    {
        // Upgrade the existing scene in place. The caller inspects and saves it.
        [MenuItem("Tools/Rune Vale/Update Resonance UI")]
        public static void UpdateResonance()
        {
            Scene scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode || scene.path!="Assets/Scenes/S_RuneVale.unity")
                throw new System.InvalidOperationException("Open S_RuneVale in Edit Mode first.");

            ValeUI target=null;
            foreach(var root in scene.GetRootGameObjects())
            foreach(var candidate in root.GetComponentsInChildren<ValeUI>(true))
            {
                if(target)throw new System.InvalidOperationException("More than one ValeUI in this scene.");
                target=candidate;
            }
            if(!target)throw new System.InvalidOperationException("No existing ValeUI in this scene.");
            if(target.resonanceReady)return;
            if(target.debug.transform.Find("Overload") || target.charges[0].transform.parent.Find("Unlimited"))
                throw new System.InvalidOperationException("Resonance objects already exist. Check the Canvas bindings.");

            const string operation="Update Rune Vale Resonance UI";
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(operation);
            try
            {
                ui=target;
                font=ui.wave.font;
                Undo.RegisterFullObjectHierarchyUndo(ui.gameObject,operation);
                ConfigureResonance(true);
                EditorUtility.SetDirty(ui);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
            finally { ui=null; font=null; }
        }

        static TMP_Text Label(Transform parent,string path)
        {
            var child=parent.Find(path);
            if(!child || !child.TryGetComponent<TMP_Text>(out var label))
                throw new System.InvalidOperationException($"Missing {parent.name}/{path}. Check the Canvas layout.");
            return label;
        }

        static void FitNumber(TMP_Text label)
        {
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.fontSizeMax=label.fontSize;
            label.fontSizeMin=Mathf.Min(label.fontSize,13);
            label.enableAutoSizing=true;
        }

        static void ConfigureResonance(bool upgrade)
        {
            if(upgrade)
            {
                // Preserve the existing objects, including any custom styling or event bindings.
                var key=ui.field.transform.Find("Grimoire/Key");
                if(key)key.gameObject.SetActive(false);
                if(ui.waveName)ui.waveName.gameObject.SetActive(false);
                Label(ui.plan.transform,"Start wave/Label").text="Start Wave";
                Label(ui.debug.transform,"Hint").text=DebugHint;
                ui.retry.GetComponent<TMP_Text>().text=LossAdvice;
                for(int chapter=0;chapter<2;chapter++)
                {
                    int revised=chapter==0?5:2;
                    for(int i=0;i<revised;i++)
                        Label(ui.chapters[chapter].entries[i].transform,"Field guide").text=notes[chapter][i];
                }
                Label(ui.chapters[2].entries[3].transform,"Field guide").text=notes[2][3];
                var resonance=ui.chapters[3].root.transform;
                Label(resonance,"Energy").text=EnergyGuide;
                Label(resonance,"Rites").text=RitesGuide;
                Label(resonance,"Instructions").text=TrialGuide;
                Label(ui.rites[1].transform,"Label").text="Focus";
                if(ui.rites[1].name=="Echo")ui.rites[1].name="Focus";
                var controls=ui.chapters[4].root.transform;
                Label(controls,"Building").text=PlanGuide;
                Label(controls,"Battle").text=BattleGuide;
            }
            var caption=Label(ui.field.transform,"Grimoire/Caption").rectTransform;
            caption.sizeDelta=new Vector2(114,caption.sizeDelta.y);
            caption.anchoredPosition=new Vector2(104,caption.anchoredPosition.y);

            var index=ui.wave.rectTransform;
            var plate=(RectTransform)index.parent;
            index.sizeDelta=new Vector2(plate.rect.width-86,plate.rect.height-12);
            index.anchorMin=index.anchorMax=Mid;
            index.anchoredPosition=Vector2.zero;
            ui.wave.fontSize=23;
            ui.wave.alignment=TextAlignmentOptions.Center;
            foreach(RectTransform child in plate)
                if(child.name=="Point")
                    child.anchoredPosition=new Vector2(child.anchoredPosition.x,-plate.rect.height/2);
            FitNumber(ui.wave);
            FitNumber(ui.gold);
            FitNumber(ui.battleCount);
            foreach(var pack in ui.forecast)FitNumber(pack.details);

            ui.bookPrices=new TMP_Text[prices.Length];
            for(int i=0;i<prices.Length;i++)
                ui.bookPrices[i]=Label(ui.chapters[0].selected[i].transform.parent,"Price");
            ui.bookPrices[3].text=prices[3]+" g";
            ui.prices[3].text=prices[3].ToString();
            FitNumber(ui.prices[3]);

            var debug=(RectTransform)ui.debug.transform;
            var close=(RectTransform)debug.Find("Back");
            debug.sizeDelta+=new Vector2(0,66);
            close.anchoredPosition-=new Vector2(0,66);
            var overload=Action(debug,"Overload","Overload    /    High pressure",39,402,412,55,Cmd.Debug,4);
            if(upgrade)Undo.RegisterCreatedObjectUndo(overload.gameObject,"Add Overload");
            var charges=ui.charges[0];
            var loop=Mark(charges.transform.parent,"Unlimited",Shape.Infinity,60,63,28,17,charges.color,2.5f);
            if(upgrade)Undo.RegisterCreatedObjectUndo(loop.gameObject,"Add unlimited Pulse symbol");
            loop.rectTransform.anchoredPosition=charges.rectTransform.anchoredPosition;
            charges.gameObject.SetActive(false);
            ui.unlimitedPulse=loop;
            ui.resonanceReady=true;
        }
    }
}
