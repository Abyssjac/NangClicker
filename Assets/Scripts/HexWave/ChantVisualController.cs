using Abyss.Audio;
using JackyUtility;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NangClicker.HexWave
{
    [DisallowMultipleComponent]
    public sealed class ChantVisualController : MonoBehaviour
    {
        [Header("Portrait rune layers: inner / middle / outer")]
        [SerializeField] private Sprite[] portraitRunes = new Sprite[3];
        [SerializeField] private Vector3 runeSpeeds = new Vector3(24,-12,6);
        [SerializeField] private float runeDiameter = 640;
        [SerializeField] private Vector2 runeCenterOffset = new Vector2(0,65);
        private readonly Image[] runeImages = new Image[3];
        [SerializeField] private Sprite idlePortrait;
        [SerializeField] private Sprite chantPortrait;
        [SerializeField] private Sprite[] chantFrames = System.Array.Empty<Sprite>();
        [SerializeField, Min(0.1f)] private float portraitFramesPerSecond = 9;
        private float portraitElapsed;
        [SerializeField] private Vector2 portraitOffset = new Vector2(24, 153);
        [SerializeField] private Vector2 portraitSize = new Vector2(385, 590);
        [SerializeField] private Vector2 lineOffset = new Vector2(0, 50);
        [SerializeField] private MagicCircleStyle footCircleStyle;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private Key_HexCastAudioPP audioProfile = Key_HexCastAudioPP.Default;
        private HexCastAudioDatabase audioDatabase;
        private HexSpellSfxDatabase sfxDatabase;
        private HexCastAudioProperty currentAudio;
        private bool sessionOpen;
        [SerializeField] private TMP_FontAsset chantFont;
        [SerializeField] private string[] phrases =
        {
            "By stone and root, rise.",
            "Earth below, awaken.",
            "Let these words become a wave.",
            "By the quiet earth, gather."
        };

        private HexSpellWave session;
        private MagicCircleBehaviour footCircle;
        private SfxHandle audioHandle;
        private Image portrait;
        private TMP_Text line;
        private TMP_Text ready;
        private string phrase;
        private int lastLit;
        private float readyUntil;
        private bool endedChant;

        internal void Bind(Transform canvas)
        {
            for(int i=2;i>=0;i--)
            {
                var rect=MakeRect("Portrait Rune "+i,canvas,Vector2.zero,new Vector2(0.5f,0.5f),
                    Vector2.one*runeDiameter,portraitOffset+portraitSize*0.5f+runeCenterOffset);
                var image=runeImages[i]=rect.gameObject.AddComponent<Image>();
                image.sprite=portraitRunes!=null&&i<portraitRunes.Length?portraitRunes[i]:null;
                image.preserveAspect=true;image.raycastTarget=false;image.enabled=false;
            }
            var portraitRect = MakeRect("Chant Portrait", canvas, Vector2.zero, Vector2.zero, portraitSize, portraitOffset);
            portrait = portraitRect.gameObject.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            SetPortrait(sessionOpen);

            line = MakeText("Chant Text", canvas, new Vector2(720, 64), lineOffset, 39);
            line.fontStyle = FontStyles.Italic;
            ready = MakeText("Chant Ready", canvas, new Vector2(250, 24), lineOffset + new Vector2(0, 61), 17);
            ready.characterSpacing = 12;
            ready.color = new Color(1, 0.79f, 0.43f);
            lastLit = -1;
        }

        internal void Begin(HexSpellWave cast, HexWaveManager terrain, HexPlayerMotor player)
        {
            BeginChant(terrain, player, null);
            session = cast;
        }

        internal void BeginBuildingChant(HexWaveManager terrain, HexPlayerMotor player) =>
            BeginChant(terrain, player, "By stone and root, take form.");

        private void BeginChant(HexWaveManager terrain, HexPlayerMotor player, string text)
        {
            End();
            ResolveAudio();
            sessionOpen = true;
            portraitElapsed = 0;
            endedChant = false;
            phrase = text ?? (phrases != null && phrases.Length > 0 ? phrases[Random.Range(0, phrases.Length)] : null);
            if (string.IsNullOrWhiteSpace(phrase)) phrase = "By stone and root, rise.";
            lastLit = -1;
            SetPortrait(true);

            if (footCircleStyle != null && footCircleStyle.material != null && player != null)
            {
                var instance = new GameObject("Player Chant Circle");
                instance.transform.SetParent(transform, false);
                footCircle = instance.AddComponent<MagicCircleBehaviour>();
                footCircle.InitializeForPlayer(footCircleStyle, terrain, player);
            }

            if (currentAudio != null) audioHandle = Play(currentAudio.chargeLoop);
            RefreshLine(0);
        }

        private void Update()
        {
            if(!sessionOpen || Time.timeScale<=0)return;
            portraitElapsed += Time.deltaTime;
            for(int i=0;i<runeImages.Length;i++)if(runeImages[i]!=null)
                runeImages[i].rectTransform.Rotate(0,0,runeSpeeds[i]*Time.deltaTime);
            SetPortrait(true);
        }

        private void LateUpdate()
        {
            if (session == null) return;
            if (session.Phase == HexCastPhase.Charging || session.Phase == HexCastPhase.Ready)
                UpdateProgress(session.ChargeProgress);
            else
                Finish(session.Phase == HexCastPhase.Released);
        }

        internal void UpdateBuildingChant(float progress) => UpdateProgress(progress);

        private void UpdateProgress(float progress)
        {
            if (!sessionOpen) return;
            if (progress < 1)
            {
                RefreshLine(progress);
                if (footCircle != null) footCircle.SetCharge(progress, false);
                return;
            }

            if (!endedChant)
            {
                endedChant = true;
                StopLoop();
                if (footCircle != null) footCircle.SetCharge(1, true);
                if (currentAudio != null) Play(currentAudio.ready);
                RefreshLine(1);
                readyUntil = Time.unscaledTime + 0.9f;
                if (ready != null) ready.text = "READY";
            }
            if (ready != null && Time.unscaledTime >= readyUntil) ready.text = "";
        }

        private void ResolveAudio()
        {
            var registry = PropertyDatabaseManager.Instance;
            if (registry == null) return;
            if (audioDatabase == null) audioDatabase = registry.GetDatabase<HexCastAudioDatabase>();
            if (sfxDatabase == null) sfxDatabase = registry.GetDatabase<HexSpellSfxDatabase>();
            currentAudio = audioDatabase != null ? audioDatabase.GetByEnum(audioProfile) : null;
        }

        private SfxHandle Play(Key_HexSpellSfxPP key)
        {
            if (audioManager == null || sfxDatabase == null || key == Key_HexSpellSfxPP.None) return default;
            var sound = sfxDatabase.GetByEnum(key);
            return sound != null && sound.cue != null ? audioManager.PlaySfx(sound.cue) : default;
        }

        internal void Finish(bool released, bool playRelease = true)
        {
            if (!sessionOpen) return;
            sessionOpen = false;
            StopLoop();
            if (currentAudio != null && (!released || playRelease)) Play(released ? currentAudio.release : currentAudio.cancel);
            ClearVisuals(released);
        }

        internal void End()
        {
            sessionOpen = false;
            StopLoop();
            ClearVisuals(false);
        }

        private void StopLoop()
        {
            audioHandle.Stop(currentAudio != null ? currentAudio.loopFadeSeconds : 0.14f);
            audioHandle = default;
        }

        private void ClearVisuals(bool released)
        {
            endedChant = true;
            session = null;
            if (footCircle != null)
            {
                footCircle.End(released);
                footCircle = null;
            }
            if (line != null) line.text = "";
            if (ready != null) ready.text = "";
            SetPortrait(false);
        }

        private void OnDisable() => End();

        private void SetPortrait(bool chanting)
        {
            for(int i=0;i<runeImages.Length;i++)if(runeImages[i]!=null)
                runeImages[i].enabled=chanting&&runeImages[i].sprite!=null;
            if (portrait == null) return;
            Sprite image=chanting && chantPortrait!=null?chantPortrait:idlePortrait;
            if(chanting && chantFrames!=null && chantFrames.Length>0)
            {int frame=Mathf.FloorToInt(portraitElapsed*Mathf.Max(0.1f,portraitFramesPerSecond))%chantFrames.Length;if(chantFrames[frame]!=null)image=chantFrames[frame];}
            portrait.sprite = image;
            portrait.enabled = portrait.sprite != null;
            portrait.color = Color.white;
        }

        private void RefreshLine(float progress)
        {
            if (line == null || phrase == null) return;
            int lit = Mathf.Clamp(Mathf.FloorToInt(phrase.Length * progress), 0, phrase.Length);
            if (lit == lastLit) return;
            lastLit = lit;
            line.text = $"<color=#FFE5AC>{phrase.Substring(0, lit)}</color><color=#747E83>{phrase.Substring(lit)}</color>";
        }

        private TMP_Text MakeText(string label, Transform parent, Vector2 size, Vector2 origin, float fontSize)
        {
            var rect = MakeRect(label, parent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), size, origin);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = chantFont != null ? chantFont : TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform MakeRect(string label, Transform parent, Vector2 anchor, Vector2 pivot,
            Vector2 size, Vector2 position)
        {
            var obj = new GameObject(label, typeof(RectTransform));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
