using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace NangClicker.HexWave.Editor
{
    public static class HexExpansionPlayVerification
    {
        private static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        public static string LastReport {get;private set;}
        private static EditorApplication.CallbackFunction sample;
        private static object Call(object obj,string method,params object[] args)=>obj.GetType().GetMethod(method,Hidden).Invoke(obj,args);
        public static string Begin(string screenshot)
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Play sandbox first.");
            if(sample!=null)EditorApplication.update-=sample;
            var map=UnityEngine.Object.FindFirstObjectByType<HexWaveManager>();var ui=map.GetComponent<HexSandboxController>();
            var enemies=map.GetComponent<HexEnemyManager>();var chant=map.GetComponent<ChantVisualController>();
            var layout=map.GetComponent<HexInitialTurretLayout>();var economy=map.GetComponent<HexEconomyManager>();
            ui.ResetAllWaves();ui.ClearEnemies();ui.RemoveAllTowers();Time.timeScale=1;
            int checks=0;Action<bool,string> check=(ok,why)=>{if(!ok)throw new InvalidOperationException(why);checks++;};
            long balance=economy.Wallet.Balance;
            layout.SetEntry(new HexInitialTurret{cell=HexCoordinate.FromAxial(-5,0),buildable=Key_HexBuildablePP.OmniSplitter,direction=1});
            layout.SetEntry(new HexInitialTurret{cell=HexCoordinate.FromAxial(-7,0),buildable=Key_HexBuildablePP.RotaryRouter,direction=2});
            layout.RestoreInitialLayout();check(map.World.Turrets.States.Count==2,"Apply initial layout");
            foreach(var tower in map.World.Turrets.States.Values)check(tower.UsesLeft==tower.Data.uses&&tower.StoredEnergy==0,"Full durability and zero initial energy");
            check(economy.Wallet.Balance==balance,"Preplacement is free");
            map.ResetSimulation();check(map.World.Turrets.States.Count==2,"Simulation reset restores initial layout");
            ui.RemoveAllTowers();check(map.World.Turrets.States.Count==0,"Sandbox demolition does not restore layout");
            layout.RestoreInitialLayout();check(map.World.Turrets.States.Count==2,"Explicit restore works");
            ui.SelectCell(HexCoordinate.FromAxial(2,-1));ui.SpawnSelected(Key_HexEnemyPP.Swift,false,true);
            var bounce=UnityEngine.Object.FindFirstObjectByType<HexEnemyBounceVisual>();
            var before=enemies.GetSandboxEnemies()[0];bounce.ObserveWave(0,100);check(!bounce.Airborne,"Zero damage-height lift cannot launch");
            bounce.ObserveWave(1,3);check(bounce.Airborne,"Visual launch");
            Call(chant,"BeginBuildingChant",map,UnityEngine.Object.FindFirstObjectByType<HexPlayerMotor>());
            var runes=(Image[])typeof(ChantVisualController).GetField("runeImages",Hidden).GetValue(chant);
            check(runes.Length==3&&Array.TrueForAll(runes,r=>r!=null&&r.enabled&&!r.raycastTarget),"Three nonblocking rune layers shown");
            var angles=new float[3];for(int i=0;i<3;i++)angles[i]=runes[i].rectTransform.localEulerAngles.z;
            float started=Time.realtimeSinceStartup,peak=0;bool ready=false,captured=false;
            LastReport="Running visual checks";
            sample=()=>
            {
                try
                {
                    if(!EditorApplication.isPlaying)throw new InvalidOperationException("Play stopped before verification completed.");
                    peak=Mathf.Max(peak,bounce.VisualHeight);
                    float elapsed=Time.realtimeSinceStartup-started;
                    if(elapsed>0.45f&&!ready)
                    {
                        for(int i=0;i<3;i++)check(Mathf.DeltaAngle(angles[i],runes[i].rectTransform.localEulerAngles.z)*(i==1?-1:1)>0,"Independent rotation direction "+i);
                        var label=bounce.GetComponentInChildren<TMPro.TMP_Text>();
                        check(label.transform.position.y>bounce.transform.position.y+bounce.VisualHeight+1,"Health label follows airborne sprite");
                        Call(chant,"UpdateBuildingChant",1f);ready=true;
                        check(Array.TrueForAll(runes,r=>r.enabled),"READY keeps rune layers visible");
                    }
                    if(elapsed>0.6f&&!captured){ScreenCapture.CaptureScreenshot(screenshot);captured=true;}
                    if(elapsed<3)return;
                    check(peak>0.25f,"Enemy visibly leaves floor");
                    check(!bounce.Airborne&&bounce.VisualHeight<0.02f,"Enemy lands and settles");
                    var after=enemies.GetSandboxEnemies()[0];check(after.Cell==before.Cell&&after.Health==before.Health&&after.Damage==before.Damage,"Visual motion cannot change grid, HP or damage");
                    Call(chant,"End");check(Array.TrueForAll(runes,r=>!r.enabled),"End hides every rune");
                    LastReport="Expansion Play verification passed: "+checks+" checks; layout/reset, wallet isolation, bounce, rune directions/READY/end.";
                    Debug.Log(LastReport);EditorApplication.update-=sample;sample=null;
                }
                catch(Exception e){LastReport="FAILED: "+e;Debug.LogError(LastReport);EditorApplication.update-=sample;sample=null;}
            };
            EditorApplication.update+=sample;return LastReport;
        }
    }
}
