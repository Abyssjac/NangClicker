using UnityEngine;
using Cmd=NangClicker.HexWave.ValeUI.Command;
using static NangClicker.HexWave.ValeUI;

namespace NangClicker.HexWave
{
    public sealed partial class EclipseRun
    {
        ValeUI valeUI;
        int shownWave=-1, shownHP=-1, remainingEnemies=-1;
        long shownGold=-1;
        float lastBookUpdate;

        void InitValeUI()
        {
            valeUI=FindFirstObjectByType<ValeUI>();
            if(!valeUI)
            {
                Debug.LogError("The Rune Vale scene needs its editable Canvas.",this);
                return;
            }
            valeUI.dispatch=ValeCommand;
            // The diagrams use the same tower data that the simulation resolves.
            for(int i=0;i<6;i++)
            {
                int price=Price(i);
                valeUI.prices[i].text=price.ToString();
                if(valeUI.bookPrices!=null && i<valeUI.bookPrices.Length && valeUI.bookPrices[i])
                    valeUI.bookPrices[i].text=price+" g";
                var data=map.GetTurret(catalog[i].turret);
                var mark=valeUI.diagrams[i];
                mark.inputs=System.Array.ConvertAll(data.inputs,key=>(key+5)%6);
                mark.outputs=System.Array.ConvertAll(data.outputs,key=>(key+5)%6);
                if(i<3)
                {
                    var region=map.GetTurretWave(data.wave).region;
                    var cells=new Vector2[region.Count];
                    for(int j=0;j<cells.Length;j++)
                    {
                        var q=region[j].Rotate(5).ToLocalPosition(1);
                        cells[j]=new Vector2(q.x,q.z+1);
                    }
                    mark.footprint=cells;
                }
                mark.SetVerticesDirty();
                valeUI.chapters[0].stats[i].text=i<3?
                    $"Charge  {data.requiredEnergy:0}     /     Output  {data.outputEnergy:0}":
                    $"Transfer reach    {data.propagationLength} tiles";
            }
            for(int i=0;i<3;i++)
            {
                int uses=mage.Capacity(i);
                string count=mage.Unlimited(i)?"Unlimited":$"{uses} {(uses==1?"cast":"casts")}";
                valeUI.chapters[1].stats[i].text=$"{count}    /    {mage.Seconds(i):0.00} s    /    {mage.CastRange(i)} tiles";
            }
            for(int i=0;i<4;i++)
            {
                var enemy=Creature(i);
                valeUI.chapters[2].stats[i].text=i==3?"Lethal on arrival":$"Core damage    {enemy.baseDamage}";
            }
        }

        void ValeCommand(int id)
        {
            if(!Ready)return;
            int key=id%10;
            switch(id/10)
            {
                case 2:
                    selected=key; sound.Cue(9);break;
                case 3:
                    if(!overview)SelectSpell(key);
                    break;
                case 4:
                    chapter=key;page=0;break;
                case 5:
                    page=key;break;
                case 6:
                    CloseOverlay();Restart(key);shownWave=-1;break;
                default:
                    switch((Cmd)id)
                    {
                        case Cmd.Start:Launch();break;
                        case Cmd.Pause:Overlay(false);break;
                        case Cmd.Speed:fast=!fast;Time.timeScale=fast?2:1;break;
                        case Cmd.Settings:Overlay(false,true);break;
                        case Cmd.Sound:sound.Muted=!sound.Muted;break;
                        case Cmd.Environment:vale.EnableEnvironment=!vale.EnableEnvironment;break;
                        case Cmd.Book:Overlay(true);break;
                        case Cmd.Close:CloseOverlay();break;
                        case Cmd.Campaign:CloseOverlay();Restart(0);shownWave=-1;break;
                        case Cmd.Continue:ContinueRun();break;
                        case Cmd.Tempo:
                        case Cmd.Focus:
                            if(Wave>=4 && Phase==Stage.Plan)
                            {
                                rite=(Cmd)id==Cmd.Tempo?0:1;
                                Rebuild();
                            }
                            break;
                    }
                    break;
            }
            lastBookUpdate=0;
            TickValeUI();
        }

        void TickValeUI()
        {
            if(!valeUI || !Ready)return;
            var v=valeUI;
            bool planning=Phase==Stage.Plan;
            Show(v.field,!Modal);Show(v.shade,Modal);
            if(Modal)
            {
                Show(v.debug,debugVale);
                Show(v.book,book&&!debugVale);
                Show(v.settings,menu&&!book&&!debugVale);
                Show(v.result,Finished&&!book&&!menu&&!debugVale);
                Show(v.pause,!menu&&!Finished&&!book&&!debugVale);
                if(Time.unscaledTime<lastBookUpdate)return;
                lastBookUpdate=Time.unscaledTime+.20f;
                if(book)TickGrimoire();
                else if(menu)
                {
                    v.soundState.text=sound.Muted?"Sound off":"Sound on";
                    v.environmentState.text=vale.EnableEnvironment?"Scenery on":"Scenery off";
                }
                else
                {
                    string stats=$"Wave {Wave}     /     {enemies.Killed} slain     /     Core {lastHp}\n{(int)Elapsed/60:00}:{(int)Elapsed%60:00} in battle";
                    if(Finished)
                    {
                        bool won=Phase==Stage.Won;
                        Show(v.victory,won); Show(v.proceed,won);
                        Show(v.defeat,!won); Show(v.retry,!won);
                        v.resultInfo.text=stats;
                    }
                    else v.pauseInfo.text=stats;
                }
                return;
            }
            lastBookUpdate=0;
            Show(v.plan,planning);Show(v.battle,!planning);
            if(shownHP!=lastHp)
            {
                shownHP=lastHp;
                v.hp.text=$"{lastHp} / 24";
                v.healthFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,151*Mathf.Clamp01(lastHp/24f));
                v.healthFill.color=lastHp<9?Coral:Mint;
            }
            if(shownWave!=Wave)
            {
                shownWave=Wave;
                v.wave.text=endless?$"WAVE  {Wave}":$"WAVE  {Wave} / 8";
                for(int i=0;i<v.forecast.Length;i++)
                {
                    var row=v.forecast[i];
                    Show(row.root,i<forecast.Count);
                    if(i>=forecast.Count)continue;
                    var pack=forecast[i];
                    row.gate.text=pack.gate.ToString();
                    row.picture.sprite=pack.data.sprite;
                    row.picture.color=pack.boss?Coral:Color.white;
                    row.details.text=$"x{pack.count}\n{pack.health} HP";
                }
            }
            if(shownGold!=Gold)
            {
                shownGold=Gold;
                v.gold.text=Gold.ToString();
                for(int i=0;i<6;i++)v.prices[i].color=Gold>=Price(i)?Gilt:Coral;
            }

            var location=cam.WorldToViewportPoint(grovePlayer.transform.position);
            float opacity=location.x<.20f&&location.y<.44f?.27f:1f;
            if(planning && inside && Input.mousePosition.x<Screen.width*.20f && Input.mousePosition.y<Screen.height*.43f) opacity=.23f;
            v.DisplayPortrait(mage.ValePortrait,mage.Charging,mage.ValeChantSeconds,mage.Progress,Tints[mage.Selected],opacity);

            bool feedback=planning&&(test>0||Time.unscaledTime<noticeEnd);
            Show(v.hint,feedback);
            if(feedback)v.message.text=test>0?$"Network test     {Mathf.CeilToInt(test)} s":notice;
            if(planning)
            {
                Choose(v.towerAccent,selected);
                for(int i=0;i<6;i++)
                    v.direction[i].localRotation=Quaternion.Euler(0,0,i==selected?-60*facing:0);
                return;
            }
            Choose(v.spellAccent,mage.Selected);
            Show(v.overview,overview);
            for(int i=0;i<3;i++)
            {
                bool unlimited=mage.Unlimited(i);
                if(i==0 && v.unlimitedPulse)
                {
                    Show(v.unlimitedPulse.gameObject,unlimited);
                    Show(v.charges[i].gameObject,!unlimited);
                    if(unlimited)continue;
                }
                if(unlimited)
                {
                    v.charges[i].text="Unlimited";
                    v.charges[i].color=Tints[i];
                    continue;
                }
                v.charges[i].SetText("{0} / {1}",(float)mage.Remaining(i),(float)mage.Capacity(i));
                v.charges[i].color=mage.Remaining(i)>0?Tints[i]:Coral;
            }
            v.speed.text=fast?"2x":"1x";
            int left=enemies.TotalEnemyCount+enemies.Queued;
            if(left!=remainingEnemies)
            {
                remainingEnemies=left;
                v.battleCount.text=$"{left} remaining";
            }
            float hp=enemies.EclipseBossFraction;
            Show(v.boss,hp>0);
            if(hp>0)v.bossFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,250*hp);
        }

        void TickGrimoire()
        {
            var v=valeUI;
            for(int i=0;i<v.chapters.Length;i++)
            {
                var section=v.chapters[i];
                Show(section.root,i==chapter);
                Show(section.accent,i==chapter);
                if(chapter!=i||i>=3)continue;
                Choose(section.selected,page);Choose(section.entries,page);
            }
            if(chapter!=3)return;
            bool canChoose=Wave>=4&&Phase==Stage.Plan;
            foreach(var b in v.rites)b.interactable=canChoose;
            Choose(v.riteAccents,Wave<4?-1:rite);
            v.resonanceStatus.text=Wave<4?"Unlocks on wave 4":canChoose?"Choose a rite":"Change rites between waves";
            if(!hasResult){v.fieldNotes.text="No completed test this wave.";return;}
            string report="";
            for(int i=0;i<3;i++)
            {
                int n=ValePaths.Lanes[i].Length-1;
                int score=Mathf.RoundToInt((float)trialDamage[i]/n);
                int delta=score-Mathf.RoundToInt((float)priorDamage[i]/n);
                report+=$"Gate {(char)('A'+i)}        {score}        "+(hasPrior?delta.ToString("+0;-0;0"):"")+"\n";
            }
            v.fieldNotes.text=report+$"\n{Shots} shots     /     {Relays} transfers";
        }
    }
}
