using System.Collections.Generic;
using JackyUtility;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NangClicker.HexWave
{
    public enum HexSpellDirectionMode { ManualRotation = 0, PlayerToTarget = 1 }

    [DefaultExecutionOrder(-50), DisallowMultipleComponent, RequireComponent(typeof(HexWaveManager))]
    public sealed class SpellManager : MonoBehaviour
    {
        [SerializeField] private HexWaveManager waveManager;
        [SerializeField] private Camera inputCamera;
        [SerializeField] private HexSpellPreviewRenderer preview;
        [SerializeField] private bool showRangePreview = true;
        [SerializeField, Range(0, 32)] private int maxCastDistance = 4;
        private HexSpellReleaseVisual releaseVisual;
        [SerializeField] private ChantVisualController chantVisuals;
        [Min(0)] [SerializeField] private float defaultCooldownSeconds = 3f;
        [Tooltip("Optional duration by slot index. Negative or missing entries use the default.")]
        [SerializeField] private float[] slotCooldownOverrides = { 1f, 5f, 5f };

        private double[] cooldownEnds = System.Array.Empty<double>();
        private int castingSlot = -1;
        private bool wasShowingRangePreview;
        [SerializeField] private Key_HexSpellPP[] slots = { Key_HexSpellPP.CommonAttack, Key_HexSpellPP.CircleAttack, Key_HexSpellPP.ArcAttack };
        [SerializeField] private int selectedSlot;
        [SerializeField] private HexSpellDirectionMode directionMode = HexSpellDirectionMode.PlayerToTarget;
        [SerializeField] private LayerMask terrainQueryMask = ~0;
        private PlayerAgent lockedPlayer;
        private int lastAutoDirection;
        [Range(0, 5), SerializeField] private int direction;
        [SerializeField] private float strengthMultiplier = 1;
        private HexSpellDatabase database;
        private HexBuildManager building;
        private HexSpellWave activeCast;
        private HexSpellProperty chargingSpell;
        private float chargingMultiplier;
        private readonly List<MagicCircleBehaviour> chargingCircles = new List<MagicCircleBehaviour>();
        public int SelectedSlot => selectedSlot;
        public int CastingSlot => castingSlot;

        public void ResetCooldowns() => System.Array.Clear(cooldownEnds, 0, cooldownEnds.Length);

        public float GetCooldownRemaining(int slot) =>
            slot >= 0 && slot < cooldownEnds.Length
                ? Mathf.Max(0, (float)(cooldownEnds[slot] - Time.timeAsDouble))
                : 0;

        private void StartCooldown(int slot)
        {
            if (slot < 0 || slot >= slots.Length) return;
            if (cooldownEnds.Length != slots.Length) System.Array.Resize(ref cooldownEnds, slots.Length);
            float seconds = defaultCooldownSeconds;
            if (slot < slotCooldownOverrides.Length && slotCooldownOverrides[slot] >= 0)
                seconds = slotCooldownOverrides[slot];
            if (HexSpellProperty.Finite(seconds))
                cooldownEnds[slot] = Time.timeAsDouble + Mathf.Max(0, seconds);
        }
        public int Direction => activeCast != null ? activeCast.Direction :
            directionMode == HexSpellDirectionMode.ManualRotation ? direction : lastAutoDirection;
        public HexSpellDirectionMode DirectionMode => directionMode;
        public Key_HexSpellPP[] Slots => slots;
        public HexWaveManager WaveManager => waveManager;
        public HexSpellProperty SelectedSpell => GetSpell(selectedSlot);
        public HexSpellWave ActiveCast => activeCast;
        public bool IsCharging => activeCast != null;
        public bool IsReady => activeCast != null && activeCast.Phase == HexCastPhase.Ready;
        public float ChargeProgress => activeCast?.ChargeProgress ?? 0;
        public float ChargeElapsed => activeCast?.ChargeElapsed ?? 0;
        public float ChargeDuration => activeCast?.ChargeDuration ?? 0;
        private void Awake()
        {
            if (waveManager == null) waveManager = GetComponent<HexWaveManager>();
            if (inputCamera == null) inputCamera = Camera.main;
            if (preview == null) preview = GetComponent<HexSpellPreviewRenderer>();
            if (chantVisuals == null) chantVisuals = GetComponent<ChantVisualController>();
            building = GetComponent<HexBuildManager>();
            releaseVisual = GetComponent<HexSpellReleaseVisual>();
        }
        public HexSpellProperty GetSpell(int slot)
        {
            if (database == null && PropertyDatabaseManager.Instance != null)
                database = PropertyDatabaseManager.Instance.GetDatabase<HexSpellDatabase>();
            return database != null && slot >= 0 && slot < slots.Length ? database.GetByEnum(slots[slot]) : null;
        }
        public void SelectSlot(int slot)
        {
            if (slot < 0 || slot >= slots.Length || slot == selectedSlot) return;
            CancelCurrent(); selectedSlot = slot;
        }
        public void RotateDirection()
        {
            if (IsCharging || directionMode != HexSpellDirectionMode.ManualRotation) return; // The committed aim cannot rotate during a held cast.
            direction = (direction + 1) % 6;
        }
        public static int QuantizeDirection(HexCoordinate player, HexCoordinate target, int fallback = 0)
        {
            Vector3 delta = target.ToLocalPosition(1) - player.ToLocalPosition(1);
            if (delta.sqrMagnitude < 0.000001f) return (fallback % 6 + 6) % 6;
            float best = float.NegativeInfinity; int result = 0;
            for (int i = 0; i < 6; i++)
            {
                var axis = HexCoordinate.GetNeighborDirection(1).Rotate(i).ToLocalPosition(1).normalized;
                float score = Vector3.Dot(delta.normalized, axis);
                if (score > best + 0.000001f) { best = score; result = i; }
            }
            return result;
        }
        private bool TryPlayer(out PlayerAgent player, out HexCellView cell)
        {
            player = PlayerManager.Instance != null ? PlayerManager.Instance.ActivePlayer : null;
            cell = null;
            var motor = player != null ? player.GetComponent<HexPlayerMotor>() : null;
            return motor != null && motor.TryGetCurrentCell(out cell);
        }
        private int AimDirection(HexCoordinate target)
        {
            if (directionMode == HexSpellDirectionMode.ManualRotation) return direction;
            if (TryPlayer(out _, out var playerCell)) lastAutoDirection = QuantizeDirection(playerCell.Coordinate, target, lastAutoDirection);
            return lastAutoDirection;
        }
        public int MaxCastDistance => maxCastDistance;

        public bool TryResolveAim(HexCoordinate requested, out HexCoordinate anchor, out int aim)
        {
            anchor = requested;
            aim = direction;
            if (!requested.IsValid || !TryPlayer(out _, out var playerCell)) return false;
            aim = AimDirection(requested);
            int range = Mathf.Clamp(maxCastDistance, 0, 32);
            var player = playerCell.Coordinate;
            int distance = player.DistanceTo(requested);
            if (distance <= range) return true;
            if (range == 0) { anchor = player; return true; }
            var start = player.ToLocalPosition(1);
            var projected = start + (requested.ToLocalPosition(1) - start) * ((float)range / distance);
            var rounded = HexCoordinate.FromLocalPosition(projected, 1);
            if (rounded.DistanceTo(player) <= range) { anchor = rounded; return true; }

            float best = float.PositiveInfinity;
            for (int a = -range; a <= range; a++)
                for (int b = -range; b <= range; b++)
                {
                    var offset = HexCoordinate.FromAxial(a, b);
                    if (offset.DistanceTo(HexCoordinate.Origin) != range) continue;
                    var candidate = player + offset;
                    float error = (candidate.ToLocalPosition(1) - projected).sqrMagnitude;
                    if (error >= best) continue;
                    best = error;
                    anchor = candidate;
                }
            return true;
        }

        private bool TryGetPointerTarget(out HexCoordinate target)
        {
            target = default;
            var ray = inputCamera.ScreenPointToRay(Input.mousePosition);
            if (waveManager.TryRaycastCell(ray, out var hit, out _, 1000, terrainQueryMask.value))
            {
                target = hit.Coordinate;
                return true;
            }
            var root = waveManager.CellsRoot;
            var plane = new Plane(root.up, root.TransformPoint(Vector3.up * HexColumnMeshBuilder.TopDatum));
            if (!plane.Raycast(ray, out float distance)) return false;
            target = HexCoordinate.FromLocalPosition(root.InverseTransformPoint(ray.GetPoint(distance)), waveManager.Spacing);
            return true;
        }

        private void ReleaseMovementLock()
        {
            if (lockedPlayer != null) lockedPlayer.ReleaseMovementLock(this);
            lockedPlayer = null;
        }
        public bool BeginAt(HexCoordinate origin)
        {
            if (activeCast != null || waveManager == null || GetCooldownRemaining(selectedSlot) > 0) return false;
            if (!TryPlayer(out var player, out _)) return false;
            if (!TryResolveAim(origin, out origin, out int castDirection)) return false;
            chargingSpell = SelectedSpell; chargingMultiplier = strengthMultiplier;
            activeCast = waveManager.BeginSpell(chargingSpell, origin, castDirection, chargingMultiplier);
            if (activeCast != null)
            {
                castingSlot = selectedSlot;
                lockedPlayer = player;
                player.AcquireMovementLock(this);
                releaseVisual?.Track(activeCast);
                BeginMagicCircles();
                if (chantVisuals != null && chantVisuals.isActiveAndEnabled) chantVisuals.Begin(activeCast, waveManager, player.GetComponent<HexPlayerMotor>());
            }
            return activeCast != null;
        }
        public bool ReleaseCurrent()
        {
            if (activeCast == null) return false;
            bool result = false;
            if (IsReady) result = waveManager.ReleaseSpell(activeCast);
            else waveManager.CancelSpell(activeCast);
            FinishSession(result);
            return result;
        }
        public void CancelCurrent()
        {
            if (activeCast != null && waveManager != null) waveManager.CancelSpell(activeCast);
            FinishSession(false);
        }
        private void FinishSession(bool released)
        {
            if (activeCast != null)
            {
                StartCooldown(castingSlot);
                EndMagicCircles(released);
                if (chantVisuals != null)
                {
                    chantVisuals.Finish(released);
                }
            }
            ReleaseMovementLock();
            activeCast = null;
            chargingSpell = null;
            castingSlot = -1;
            if (preview != null) preview.Hide();
        }

        private void Update()
        {
            if (building != null && building.BuildMode) return;
            if (!showRangePreview && preview != null && wasShowingRangePreview) preview.Hide();
            wasShowingRangePreview = showRangePreview;
            if (activeCast != null && activeCast.Phase != HexCastPhase.Charging && activeCast.Phase != HexCastPhase.Ready)
            {
                FinishSession(activeCast.Phase == HexCastPhase.Released);
            }
            bool locked = Time.timeScale <= 0 || inputCamera == null || !inputCamera.isActiveAndEnabled ||
                inputCamera.TryGetComponent<CameraBase>(out var cameraBase) && cameraBase.IsInputLocked || EditingText();
            if (locked) { CancelCurrent(); return; }
            for (int i = 0; i < Mathf.Min(slots.Length, 9); i++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)) || Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + i))) SelectSlot(i);
            if (Input.GetKeyDown(building != null ? KeyCode.E : KeyCode.R) && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt) &&
                !Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl)) RotateDirection();
            if (activeCast != null)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) { CancelCurrent(); return; }
                UpdateMagicCircles();
                if (showRangePreview && preview != null && chargingSpell != null)
                    preview.Show(waveManager, chargingSpell, activeCast.Origin, activeCast.Direction, chargingMultiplier);
                if (Input.GetMouseButtonUp(0)) ReleaseCurrent();
                else if (!Input.GetMouseButton(0)) CancelCurrent();
                return;
            }
            var spell = SelectedSpell;
            if (spell == null || EventSystem.current != null && EventSystem.current.IsPointerOverGameObject() ||
                HexSpellTestUI.IsPointerOverPanel(Input.mousePosition) || HexSandboxController.IsPointerOverUI(Input.mousePosition) || !inputCamera.pixelRect.Contains(Input.mousePosition))
            { if (preview != null) preview.Hide(); return; }
            if (!TryGetPointerTarget(out var rawTarget) || !TryResolveAim(rawTarget, out var anchor, out int aim))
            { if (preview != null) preview.Hide(); return; }
            if (showRangePreview && preview != null) preview.Show(waveManager, spell, anchor, aim, strengthMultiplier);
            if (Input.GetMouseButtonDown(0)) BeginAt(rawTarget);
        }
        private void OnApplicationFocus(bool focused) { if (!focused) CancelCurrent(); }
        private void OnDisable() => CancelCurrent();

        private void BeginMagicCircles()
        {
            var style = chargingSpell.magicCircleStyle;
            var layout = chargingSpell.magicCircleLayout;
            if (style == null || style.material == null || style.layers.Count == 0 || layout == null) return;

            foreach (var placement in layout.BuildPlacements(activeCast, waveManager))
            {
                var instance = new GameObject($"Magic Circle {placement.Cell}");
                instance.transform.SetParent(transform, false);
                var circle = instance.AddComponent<MagicCircleBehaviour>();
                circle.Initialize(style, waveManager, placement, activeCast.Direction);
                chargingCircles.Add(circle);
            }
            UpdateMagicCircles();
        }

        private void UpdateMagicCircles()
        {
            foreach (var circle in chargingCircles)
                if (circle != null) circle.SetCharge(ChargeProgress, IsReady);
        }

        private void EndMagicCircles(bool released)
        {
            foreach (var circle in chargingCircles)
            {
                if (circle == null) continue;
                circle.SetCharge(ChargeProgress, ChargeProgress >= 1);
                circle.End(released);
            }
            chargingCircles.Clear();
        }

        internal static bool EditingText()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && (selected.GetComponent<UnityEngine.UI.InputField>() != null || selected.GetComponent<TMPro.TMP_InputField>() != null);
        }
    }
}
