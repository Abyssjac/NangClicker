using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NangClicker.HexWave
{
    [DisallowMultipleComponent]
    public sealed class HexSpellTestUI : MonoBehaviour
    {
        [SerializeField] private SpellManager manager;
        [SerializeField] private Vector2 slotOffset = new Vector2(42, 44);
        private RectTransform panel;
        private Image[] frames, icons;
        private TMP_Text[] cooldownLabels;
        private Button[] buttons;
        private HexBuildManager building;
        private TMP_Text modeLabel, currencyLabel, unlockLabel;
        private TMP_Text[] priceLabels;
        private Button unlockButton;
        private static HexSpellTestUI active;
        private Texture2D portraitShade, footerShade;

        public static bool IsPointerOverPanel(Vector2 screenPoint) => active != null && active.panel != null &&
            RectTransformUtility.RectangleContainsScreenPoint(active.panel, screenPoint);

        private void Start()
        {
            if (manager == null) manager = GetComponent<SpellManager>();
            if (manager == null) return;
            active = this;
            building = GetComponent<HexBuildManager>();
            var root = new GameObject("Spell HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0;

            CreateBacking(root.transform);
            var chant = GetComponent<ChantVisualController>();
            if (chant != null) chant.Bind(root.transform);

            int count = Mathf.Max(manager.Slots.Length, building != null ? building.SlotCount : 0);
            panel = MakeRect("Spell Slots", root.transform, new Vector2(count * 88, 82), slotOffset);
            if (building != null)
            {
                modeLabel = MakeText("Action mode", root.transform, new Vector2(900, 32), slotOffset + Vector2.up * 83, 19);
                modeLabel.alignment = TextAlignmentOptions.MidlineLeft;
            }
            currencyLabel = MakeText("Currency", root.transform, new Vector2(520, 40), new Vector2(42, -28), 24);
            currencyLabel.rectTransform.anchorMin = currencyLabel.rectTransform.anchorMax = currencyLabel.rectTransform.pivot = new Vector2(0, 1);
            currencyLabel.alignment = TextAlignmentOptions.MidlineLeft;
            var unlockRect = MakeRect("Unlock selected tower", root.transform, new Vector2(420, 32), slotOffset + Vector2.up * 120);
            var unlockFace = unlockRect.gameObject.AddComponent<Image>(); unlockFace.color = new Color(0.12f, 0.25f, 0.28f, 0.95f);
            unlockButton = unlockRect.gameObject.AddComponent<Button>();
            unlockLabel = MakeText("Unlock price", unlockRect, new Vector2(420, 32), Vector2.zero, 19);
            unlockButton.onClick.AddListener(() => { if (building != null && building.BuildMode) building.Economy.TryUnlock(building.GetBuildable(building.SelectedSlot)); });
            priceLabels = new TMP_Text[count];
            frames = new Image[count];
            icons = new Image[count];
            cooldownLabels = new TMP_Text[count];
            buttons = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var slot = MakeRect("Slot " + (i + 1), panel, new Vector2(78, 78), new Vector2(i * 88, 0));
                frames[i] = slot.gameObject.AddComponent<Image>();
                buttons[i] = slot.gameObject.AddComponent<Button>();
                buttons[i].targetGraphic = frames[i];
                buttons[i].transition = Selectable.Transition.None;
                buttons[i].onClick.AddListener(() =>
                {
                    if (building != null && building.BuildMode) building.SelectSlot(index);
                    else manager.SelectSlot(index);
                });

                var inside = MakeRect("Face", slot, new Vector2(72, 72), new Vector2(3, 3)).gameObject.AddComponent<Image>();
                inside.color = new Color(0.05f, 0.075f, 0.092f, 0.96f);
                inside.raycastTarget = false;
                var icon = MakeRect("Icon", slot, new Vector2(53, 53), new Vector2(12, 15));
                icons[i] = icon.gameObject.AddComponent<Image>();
                icons[i].preserveAspect = true;
                icons[i].raycastTarget = false;

                MakeText("Hotkey", slot, new Vector2(19, 20), new Vector2(3, 56), 13).text = ((i + 1)%10).ToString();
                cooldownLabels[i] = MakeText("Cooldown", slot, new Vector2(73, 42), new Vector2(3, 27), 25);
                priceLabels[i] = MakeText("Build price", slot, new Vector2(70, 18), new Vector2(4, 6), 13);
            }

            if (EventSystem.current == null)
            {
                var events = new GameObject("Spell UI EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(transform, false);
            }
            Update();
        }

        private void Update()
        {
            if (frames == null || manager == null) return;
            bool buildMode = building != null && building.BuildMode;
            var wallet = building != null && building.Economy != null ? building.Economy.Wallet : null;
            currencyLabel.text = wallet == null ? "Currency unavailable" : wallet.Infinite ? $"GOLD  ∞   [F8]   (balance {wallet.Balance})" : $"GOLD  {wallet.Available}   [F8] ∞";
            var selectedBuildable = buildMode ? building.GetBuildable(building.SelectedSlot) : null;
            bool lockedSelection = selectedBuildable != null && (wallet == null || !wallet.IsUnlocked(selectedBuildable.EnumKey));
            unlockButton.gameObject.SetActive(lockedSelection);
            if (lockedSelection)
            {
                unlockLabel.text = $"UNLOCK {selectedBuildable.displayName} · {selectedBuildable.unlockCost} GOLD";
                unlockButton.interactable = wallet != null && wallet.CanAfford(selectedBuildable.unlockCost) && Time.timeScale > 0;
            }
            panel.sizeDelta = new Vector2((buildMode ? building.SlotCount : manager.Slots.Length) * 88, 82);
            if (modeLabel != null) modeLabel.text = buildMode ? "BUILD  ·  " + building.Status : "SPELLS   [TAB] BUILD";
            for (int i = 0; i < frames.Length; i++)
            {
                var spell = buildMode ? null : manager.GetSpell(i);
                var structure = buildMode ? building.GetBuildable(i) : null;
                frames[i].gameObject.SetActive(buildMode ? structure != null : spell != null);
                bool selected = i == (buildMode ? building.SelectedSlot : manager.SelectedSlot);
                float cooldown = buildMode ? 0 : manager.GetCooldownRemaining(i);
                frames[i].color = selected ? new Color(1, 0.76f, 0.36f) : new Color(0.39f, 0.51f, 0.52f);
                icons[i].sprite = structure != null ? structure.icon : spell != null ? spell.icon : null;
                icons[i].enabled = icons[i].sprite != null;
                bool locked = structure != null && (wallet == null || !wallet.IsUnlocked(structure.EnumKey));
                priceLabels[i].text = structure == null ? "" : locked ? $"Unlock {structure.unlockCost}" : $"Build {structure.buildCost}";
                icons[i].color = locked ? new Color(0.25f, 0.25f, 0.25f) : buildMode && structure != null ? structure.color : cooldown > 0 ? new Color(0.42f, 0.47f, 0.47f) :
                    selected ? Color.white : new Color(0.68f, 0.77f, 0.79f);
                cooldownLabels[i].text = locked ? "LOCK" : buildMode && structure != null && structure.kind == HexBuildableKind.Turret
                    ? HexTurretVisualManager.Symbol(manager.WaveManager.GetTurret(structure.turret))
                    : cooldown > 0 ? $"{cooldown:0.0}" : "";
                buttons[i].interactable = (structure != null || spell != null) && Time.timeScale > 0;
            }
        }

        private void OnDestroy()
        {
            if (active == this) active = null;
            if (portraitShade != null) Destroy(portraitShade);
            if (footerShade != null) Destroy(footerShade);
        }

        private void CreateBacking(Transform canvas)
        {
            var left = MakeRect("Portrait Backing", canvas, Vector2.zero, Vector2.zero);
            left.anchorMax = new Vector2(0, 1);
            left.sizeDelta = new Vector2(480, 0);
            portraitShade = SetBacking(left, true);

            var footer = MakeRect("HUD Backing", canvas, Vector2.zero, Vector2.zero);
            footer.anchorMax = new Vector2(1, 0);
            footer.sizeDelta = new Vector2(0, 168);
            footerShade = SetBacking(footer, false);
        }

        private static Texture2D SetBacking(RectTransform rect, bool horizontal)
        {
            const int samples = 64;
            var texture = new Texture2D(horizontal ? samples : 1, horizontal ? 1 : samples, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.DontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            var colors = new Color32[samples];
            for (int i = 0; i < colors.Length; i++)
            {
                float t = (float)i / (samples - 1);
                float opacity = Mathf.SmoothStep(horizontal ? 0.78f : 0.81f, 0, t);
                colors[i] = new Color32(9, 18, 24, (byte)(255 * opacity));
            }
            texture.SetPixels32(colors);
            texture.Apply(false, true);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return texture;
        }

        private static RectTransform MakeRect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static TMP_Text MakeText(string name, Transform parent, Vector2 size, Vector2 position, float fontSize)
        {
            var text = MakeRect(name, parent, size, position).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1, 0.94f, 0.82f);
            text.raycastTarget = false;
            return text;
        }
    }
}
