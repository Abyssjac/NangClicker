using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NangClicker.HexWave
{
    /// <summary>Scene-owned binding table. Text, art and button events live on the Canvas.</summary>
    [DisallowMultipleComponent]
    public sealed class ValeUI : MonoBehaviour
    {
        public enum Command
        {
            Start=1, Test, Undo, Pause, Speed, Settings, Sound, Environment, Book, Close,
            Restart, Continue, Tempo, Focus, Campaign, Rotate,
            Tower=20, Spell=30, Chapter=40, Entry=50, Debug=60
        }

        [Serializable] public sealed class Forecast
        {
            public GameObject root;
            public Image picture;
            public TMP_Text gate, details;
        }
        [Serializable] public sealed class Chapter
        {
            public GameObject root, accent;
            public GameObject[] selected, entries;
            public TMP_Text[] stats;
        }

        [Header("Field")]
        public GameObject field, plan, battle, hint, boss, overview;
        public TMP_Text hp, wave, waveName, gold, message, speed, battleCount;
        public Image healthFill, bossFill;
        public Forecast[] forecast;
        public GameObject[] towerAccent, spellAccent;
        public RectTransform[] direction;
        public TMP_Text[] prices, charges;
        public ValeUIMark unlimitedPulse;
        [HideInInspector] public bool resonanceReady;
        [Header("Portrait")]
        public CanvasGroup portraitGroup;
        public Image portrait;
        public Image[] rings;
        [Header("Modal layers")]
        public GameObject shade, pause, settings, result, debug, book;
        public GameObject victory, defeat, proceed, retry;
        public TMP_Text pauseInfo, resultInfo, soundState, environmentState;
        [Header("Grimoire")]
        public Chapter[] chapters;
        public TMP_Text[] bookPrices;
        public ValeUIMark[] diagrams;
        public TMP_Text fieldNotes, resonanceStatus;
        public Button[] rites;
        public GameObject[] riteAccents;

        public Action<int> dispatch;
        public void Press(int command) => dispatch?.Invoke(command);

        public static void Show(GameObject item,bool visible)
        {
            if(item.activeSelf!=visible)item.SetActive(visible);
        }
        public static void Choose(GameObject[] list,int active)
        {
            for(int i=0;i<list.Length;i++)Show(list[i],i==active);
        }

        public void DisplayPortrait(Sprite frame,bool chanting,float seconds,float progress,Color tint,float alpha)
        {
            portraitGroup.alpha=alpha;
            if(frame && portrait.sprite!=frame)portrait.sprite=frame;
            for(int i=0;i<rings.Length;i++)
            {
                var ring=rings[i];
                Show(ring.gameObject,chanting);
                if(!chanting)continue;
                ring.rectTransform.localRotation=Quaternion.Euler(0,0,seconds*(i==1?-56:28+i*29));
                ring.rectTransform.localScale=Vector3.one*(.87f+.13f*progress);
                tint.a=Mathf.Lerp(.56f,1,progress);
                ring.color=tint;
            }
        }
    }
}
