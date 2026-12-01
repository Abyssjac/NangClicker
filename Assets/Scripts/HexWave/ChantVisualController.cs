using Abyss.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NangClicker.HexWave
{
    [DisallowMultipleComponent]
    public sealed class ChantVisualController : MonoBehaviour
    {
        [SerializeField] private Sprite idlePortrait;
        [SerializeField] private Sprite chantPortrait;
        [SerializeField] private Vector2 portraitOffset = new Vector2(24, 153);
        [SerializeField] private Vector2 portraitSize = new Vector2(385, 590);
        [SerializeField] private Vector2 lineOffset = new Vector2(0, 50);
        [SerializeField] private MagicCircleStyle footCircleStyle;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private SfxCue chantCue;
        [SerializeField] private SfxCue shortChantCue;
        [SerializeField] private SfxCue readyCue;
        [SerializeField] private SfxCue releaseCue;
        [SerializeField, Min(0)] private float shortChantMaximum = 5.4f;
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
            var portraitRect = MakeRect("Chant Portrait", canvas, Vector2.zero, Vector2.zero, portraitSize, portraitOffset);
            portrait = portraitRect.gameObject.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            SetPortrait(session != null && !endedChant);

            line = MakeText("Chant Text", canvas, new Vector2(720, 64), lineOffset, 39);
            line.fontStyle = FontStyles.Italic;
            ready = MakeText("Chant Ready", canvas, new Vector2(250, 24), lineOffset + new Vector2(0, 61), 17);
            ready.characterSpacing = 12;
            ready.color = new Color(1, 0.79f, 0.43f);
            lastLit = -1;
        }

        internal void Begin(HexSpellWave cast, HexSpellProperty spell, HexWaveManager terrain, HexPlayerMotor player)
        {
            BeginChant(terrain, player, cast.ChargeDuration, spell.chantCue, null);
            session = cast;
        }

        internal void BeginBuildingChant(HexBuildableProperty structure, HexWaveManager terrain, HexPlayerMotor player) =>
            BeginChant(terrain, player, structure.chargeDuration, structure.chantCue, "By stone and root, take form.");

        private void BeginChant(HexWaveManager terrain, HexPlayerMotor player, float duration, SfxCue overrideCue, string text)
        {
            End();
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

            var cue = overrideCue != null ? overrideCue :
                duration <= shortChantMaximum && shortChantCue != null ? shortChantCue : chantCue;
            if (audioManager != null && cue != null)
                audioHandle = audioManager.PlaySfx(cue);
            RefreshLine(0);
        }

        private void LateUpdate()
        {
            if (session == null) return;
            if (session.Phase == HexCastPhase.Charging || session.Phase == HexCastPhase.Ready)
                UpdateProgress(session.ChargeProgress);
            else
                End();
        }

        internal void UpdateBuildingChant(float progress) => UpdateProgress(progress);

        private void UpdateProgress(float progress)
        {
            if (progress < 1)
            {
                RefreshLine(progress);
                if (footCircle != null) footCircle.SetCharge(progress, false);
                return;
            }

            if (!endedChant)
            {
                StopChant();
                if (audioManager != null && readyCue != null) audioManager.PlaySfx(readyCue);
                RefreshLine(1);
                readyUntil = Time.unscaledTime + 0.9f;
                if (ready != null) ready.text = "READY";
            }
            if (ready != null && Time.unscaledTime >= readyUntil) ready.text = "";
        }

        internal void PlayRelease()
        {
            if (audioManager != null && releaseCue != null) audioManager.PlaySfx(releaseCue);
        }

        internal void End()
        {
            StopChant();
            session = null;
            if (line != null) line.text = "";
            if (ready != null) ready.text = "";
        }

        private void StopChant()
        {
            endedChant = true;
            audioHandle.Stop(0.14f);
            audioHandle = default;
            if (footCircle != null)
            {
                footCircle.gameObject.SetActive(false);
                Destroy(footCircle.gameObject);
                footCircle = null;
            }
            SetPortrait(false);
        }

        private void OnDisable() => End();

        private void SetPortrait(bool chanting)
        {
            if (portrait == null) return;
            portrait.sprite = chanting && chantPortrait != null ? chantPortrait : idlePortrait;
            portrait.enabled = portrait.sprite != null;
            portrait.color = chanting ? Color.white : new Color(0.83f, 0.86f, 0.84f, 0.88f);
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
