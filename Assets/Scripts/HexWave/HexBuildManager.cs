using System.Collections.Generic;
using JackyUtility;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NangClicker.HexWave
{
    [DefaultExecutionOrder(-55), DisallowMultipleComponent, RequireComponent(typeof(HexWaveManager), typeof(SpellManager), typeof(HexEconomyManager))]
    public sealed class HexBuildManager : MonoBehaviour
    {
        [SerializeField] private Camera inputCamera;
        [SerializeField] private Key_HexBuildablePP[] slots =
            { Key_HexBuildablePP.Amplifier, Key_HexBuildablePP.Splitter, Key_HexBuildablePP.Attractor,
                Key_HexBuildablePP.LineCannon, Key_HexBuildablePP.FanCannon, Key_HexBuildablePP.RingCannon,
                Key_HexBuildablePP.AbsorbWall, Key_HexBuildablePP.OmniSplitter, Key_HexBuildablePP.RotaryRouter, Key_HexBuildablePP.WideSplitter };

        private sealed class Structure
        {
            public HexBuildableProperty data;
            public HexCoordinate cell;
            public int direction;
            public double nextFire;
            public HexSpellWave cast;
            public LineRenderer[] markers;
        }

        private readonly List<Structure> structures = new List<Structure>();
        private HexBuildableDatabase database;
        private HexSpellDatabase spellDatabase;
        private SpellManager spells;
        private HexWaveManager map;
        private ChantVisualController chant;
        private PlayerAgent lockedPlayer;
        private HexBuildableProperty pending;
        private HexEconomyManager economy;
        private HexWallet.Reservation payment;
        private HexTurretState pendingRepair;
        public HexEconomyManager Economy => economy;
        public bool IsRepairing => pendingRepair != null;
        public float RepairProgress(HexTurretState state)=>pendingRepair==state?ChargeProgress:0;
        private HexCoordinate pendingCell;
        private int pendingDirection;
        private float elapsed;
        private LineRenderer[] preview;
        private Material markerMaterial;
        private HexTurretRangeRenderer ranges;
        private HexCoordinate checkedCell;
        private int checkedVersion = -1;
        private double checkedUntil;
        private bool cachedBuildAllowed;

        public int SlotCount => slots.Length;
        public void ConfigureSlots(Key_HexBuildablePP[] values) { slots = values; SelectedSlot = 0; }
        [SerializeField, Min(0.1f)] private float demolitionSeconds = 1;
        private bool demolishing, rightConsumed;
        private HexCoordinate demolitionCell;
        private HexTurretState demolitionState;
        private float demolitionElapsed;
        public bool BuildMode { get; private set; }
        public int SelectedSlot { get; private set; }
        public int Direction { get; private set; }
        public float ChargeProgress => pending != null ? Mathf.Clamp01(elapsed / Mathf.Max(0.1f, pendingRepair != null ? pending.repairDuration : pending.chargeDuration)) : 0;
        public string Status { get; private set; }
        public void Configure(Camera camera) => inputCamera = camera;

        private void Awake()
        {
            // Upgrade the original nine-slot bar, preserving custom orders and smaller loadouts.
            if(slots.Length==9 && System.Array.IndexOf(slots,Key_HexBuildablePP.WideSplitter)<0)
            {
                System.Array.Resize(ref slots,10);
                slots[9]=Key_HexBuildablePP.WideSplitter;
            }
            map = GetComponent<HexWaveManager>();
            economy = GetComponent<HexEconomyManager>();
            ranges=GetComponent<HexTurretRangeRenderer>();
            if(ranges==null)ranges=gameObject.AddComponent<HexTurretRangeRenderer>();
            spells = GetComponent<SpellManager>();
            chant = GetComponent<ChantVisualController>();
            if (inputCamera == null) inputCamera = Camera.main;
            var shader = Shader.Find("NangClicker/Hex Spell Overlay");
            if (shader != null) markerMaterial = new Material(shader) { name = "Defense Building Marks" };
        }

        public HexBuildableProperty GetBuildable(int index)
        {
            if (database == null && PropertyDatabaseManager.Instance != null)
                database = PropertyDatabaseManager.Instance.GetDatabase<HexBuildableDatabase>();
            return database != null && index >= 0 && index < slots.Length ? database.GetByEnum(slots[index]) : null;
        }

        public void SelectSlot(int index)
        {
            if (index == SelectedSlot || GetBuildable(index) == null) return;
            Finish(false);
            SelectedSlot = index;
        }

        private void Update()
        {
            if (Time.timeScale <= 0 || inputCamera == null || !inputCamera.isActiveAndEnabled || SpellManager.EditingText() ||
                inputCamera.TryGetComponent<CameraBase>(out var controller) && controller.IsInputLocked)
            {
                Finish(false);
                demolishing = false;
                HidePreview();
                return;
            }

            if (Input.GetMouseButtonUp(1)) { demolishing = false; rightConsumed = false; }
            if (Input.GetMouseButtonDown(1) && (pending != null || spells.IsCharging))
            {
                Finish(false); spells.CancelCurrent(); rightConsumed = true; return;
            }
            if (!rightConsumed && HandleDemolition()) return;

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                spells.CancelCurrent();
                Finish(false);
                BuildMode = !BuildMode;
                if (!BuildMode) HidePreview();
                return;
            }

            if (!BuildMode) return;
            if (HexSandboxController.IsPointerOverUI(Input.mousePosition)) { HidePreview(); return; }
            if(slots.Length>=10 && (Input.GetKeyDown(KeyCode.Alpha0)||Input.GetKeyDown(KeyCode.Keypad0)))SelectSlot(9);
            for (int i = 0; i < slots.Length && i < 9; i++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)) ||
                    Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + i))) SelectSlot(i);

            if (pending != null)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
                {
                    Finish(false);
                    return;
                }
                if (Input.GetMouseButtonUp(0))
                {
                    Finish(ChargeProgress >= 1);
                    return;
                }
                if (!Input.GetMouseButton(0)) { Finish(false); return; }
                elapsed += Time.deltaTime;
                chant?.UpdateBuildingChant(ChargeProgress);
                Status = ChargeProgress >= 1 ? pendingRepair != null ? "Release to repair" : "Release to build" : pendingRepair != null ? "Repairing" : "Chanting";
                ShowPreview(pendingCell, pending, pendingDirection, true);
                return;
            }

            if (Input.GetKeyDown(KeyCode.E)) Direction = (Direction + 1) % 6;
            var buildable = GetBuildable(SelectedSlot);
            Status = buildable != null ? buildable.displayName : "Choose a structure";
            if (buildable == null || EventSystem.current != null && EventSystem.current.IsPointerOverGameObject() ||
                HexSpellTestUI.IsPointerOverPanel(Input.mousePosition) || !inputCamera.pixelRect.Contains(Input.mousePosition) ||
                !map.TryRaycastCell(inputCamera.ScreenPointToRay(Input.mousePosition), out var tile, out _))
            {
                HidePreview();
                return;
            }

            bool repair = IsRepairSite(tile.Coordinate, buildable, out _);
            bool owned = economy.Wallet != null && economy.Wallet.IsUnlocked(buildable.EnumKey);
            bool affordable = owned && economy.Wallet.CanAfford(repair ? buildable.repairCost : buildable.buildCost);
            bool allowed = affordable && (repair || CanPreview(tile));
            if (!owned) Status = "Locked · select and click Unlock";
            else if (!affordable) Status = "Not enough currency";
            else if (repair) Status = $"Hold LMB to repair · {buildable.repairCost}";
            else if (!allowed) Status = tile.IsBuildableFloor
                ? "Occupied or needed for a route" : "Choose a marked buildable hex";
            ShowPreview(tile.Coordinate, buildable, Direction, allowed);
            if (allowed && Input.GetMouseButtonDown(0)) Begin(buildable, tile.Coordinate);
        }

        public void CancelCurrent() => Finish(false);

        public void ClearPlacedStructures()
        {
            Finish(false);
            foreach (var structure in structures)
            {
                if (structure.cast != null) map.CancelSpell(structure.cast);
                if (structure.markers != null) Destroy(structure.markers[0].transform.parent.gameObject);
            }
            structures.Clear();
            demolishing = false;
        }

        public bool Demolish(HexCoordinate cell)
        {
            if (!map.IsRaisedTerrain(cell)) return false;
            bool result = map.LowerTerrain(cell);
            if (result) { Status = "Structure removed"; checkedUntil = 0; }
            return result;
        }

        private bool HandleDemolition()
        {
            if (HexSandboxController.IsPointerOverUI(Input.mousePosition) ||
                EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            { demolishing = false; return false; }
            if (!Input.GetMouseButton(1)) return false;
            if (!map.TryRaycastCell(inputCamera.ScreenPointToRay(Input.mousePosition), out var tile, out _) ||
                !map.IsRaisedTerrain(tile.Coordinate)) { demolishing = false; return false; }
            map.World.Turrets.TryGet(tile.Coordinate, out var state);
            if (Input.GetMouseButtonDown(1))
            {
                demolishing = true; demolitionCell = tile.Coordinate; demolitionState = state; demolitionElapsed = 0;
            }
            if (!demolishing) return false;
            if (demolitionCell != tile.Coordinate || demolitionState != state) { demolishing = false; rightConsumed = true; return true; }
            demolitionElapsed += Time.deltaTime;
            if (demolitionElapsed >= demolitionSeconds)
            { Demolish(demolitionCell); demolishing = false; rightConsumed = true; }
            return true;
        }

        private void OnGUI()
        {
            if (!demolishing) return;
            var point = Input.mousePosition;
            GUI.Box(new Rect(point.x + 18, Screen.height - point.y, 170, 28),
                $"REMOVE  {Mathf.Clamp01(demolitionElapsed / demolitionSeconds):P0}");
        }

        private bool CanPreview(HexCellView tile)
        {
            if (!tile.IsBuildableFloor || !map.IsMovable(tile.Coordinate)) return false;
            double now = Time.timeAsDouble;
            if (checkedCell != tile.Coordinate || checkedVersion != map.NavigationVersion || now >= checkedUntil)
            {
                checkedCell = tile.Coordinate;
                checkedVersion = map.NavigationVersion;
                checkedUntil = now + 0.12;
                cachedBuildAllowed = map.CanRaiseTerrainAt(tile.Coordinate);
            }
            return cachedBuildAllowed;
        }

        public bool IsRepairSite(HexCoordinate cell, HexBuildableProperty buildable, out HexTurretState state)
        {
            state = null;
            return buildable != null && buildable.kind == HexBuildableKind.Turret && map.World != null &&
                map.World.Turrets.TryGet(cell, out state) && state.IsBroken && state.Data.EnumKey == buildable.turret;
        }

        private void Begin(HexBuildableProperty buildable, HexCoordinate cell)
        {
            var player = PlayerManager.Instance != null ? PlayerManager.Instance.ActivePlayer : null;
            if (player == null || buildable == null || economy.Wallet == null || !economy.Wallet.IsUnlocked(buildable.EnumKey)) return;
            bool repair = IsRepairSite(cell, buildable, out var repairState);
            if (!repair && !map.CanRaiseTerrainAt(cell)) return;
            payment = economy.Wallet.Reserve(repair ? buildable.repairCost : buildable.buildCost);
            if (payment == null) return;
            pendingRepair = repair ? repairState : null;
            pending = buildable;
            pendingCell = cell;
            pendingDirection = Direction;
            elapsed = 0;
            lockedPlayer = player;
            player.AcquireMovementLock(this);
            chant?.BeginBuildingChant(map, player.GetComponent<HexPlayerMotor>());
        }

        private void Finish(bool commit)
        {
            if (pending == null) return;
            bool repair = pendingRepair != null;
            bool built = commit && (repair ? map.World.Turrets.Repair(pendingRepair) : map.PlaceStructure(pendingCell, pending, pendingDirection));
            if (built) payment.Commit();
            payment?.Dispose(); payment = null;
            if (built && !repair)
            {
                structures.Add(new Structure
                {
                    data = pending, cell = pendingCell, direction = pendingDirection,
                    nextFire = map.World.Time, markers = CreateMarkers()
                });
                Status = pending.displayName + " built";
            }
            else if (built) Status = pending.displayName + " repaired";
            else if (commit) Status = "Build / repair site changed";
            pending = null;
            pendingRepair = null;
            if (lockedPlayer != null) lockedPlayer.ReleaseMovementLock(this);
            lockedPlayer = null;
            chant?.Finish(built, false);
            if(built)GetComponent<HexGameplayAudioController>()?.BuildComplete();
            HidePreview();
        }

        private void FixedUpdate()
        {
            if (map.World == null) return;
            double now = map.World.Time;
            for (int i = structures.Count - 1; i >= 0; i--)
            {
                var structure = structures[i];
                if (!map.IsRaisedTerrain(structure.cell))
                {
                    if (structure.cast != null) map.CancelSpell(structure.cast);
                    if (structure.markers != null) Destroy(structure.markers[0].transform.parent.gameObject);
                    structures.RemoveAt(i);
                    continue;
                }
                if (structure.data.kind != HexBuildableKind.SpellTower || now < structure.nextFire ||
                    structure.cast != null && (structure.cast.Phase == HexCastPhase.Charging || structure.cast.Phase == HexCastPhase.Ready)) continue;

                if (spellDatabase == null && PropertyDatabaseManager.Instance != null)
                    spellDatabase = PropertyDatabaseManager.Instance.GetDatabase<HexSpellDatabase>();
                var spell = spellDatabase != null ? spellDatabase.GetByEnum(structure.data.spell) : null;
                var origin = structure.cell + structure.data.castOffset.Rotate(structure.direction);
                structure.nextFire = now + Mathf.Max(0.1f, structure.data.fireInterval);
                if (spell != null && !spell.terrainRaise.enabled)
                    structure.cast = map.BeginAutomaticSpell(spell, origin, structure.direction);
            }
        }

        private void LateUpdate()
        {
            foreach (var structure in structures)
                DrawMarkers(structure.markers, structure.cell, structure.data, structure.direction, structure.data.color, true);
        }

        private void ShowPreview(HexCoordinate cell, HexBuildableProperty data, int direction, bool valid)
        {
            if(data.kind==HexBuildableKind.Turret)ranges?.ShowBuildPreview(map.GetTurret(data.turret),cell,direction,valid);
            else ranges?.HideBuildPreview();
            if (preview == null) preview = CreateMarkers();
            if (preview == null) return;
            preview[0].transform.parent.gameObject.SetActive(true);
            DrawMarkers(preview, cell, data, direction, valid ? data.color : new Color(1, 0.27f, 0.23f), false);
        }

        private void HidePreview()
        {
            ranges?.HideBuildPreview();
            if (preview != null) preview[0].transform.parent.gameObject.SetActive(false);
        }

        private LineRenderer[] CreateMarkers()
        {
            if (markerMaterial == null) return null;
            var root = new GameObject("Build outline");
            root.transform.SetParent(transform, false);
            var lines = new LineRenderer[7];
            for (int i = 0; i < lines.Length; i++)
            {
                var go = new GameObject(i == 0 ? "Hex rim" : "Cast direction");
                go.transform.SetParent(root.transform, false);
                var line = lines[i] = go.AddComponent<LineRenderer>();
                line.sharedMaterial = markerMaterial;
                line.widthMultiplier = i == 0 ? 0.045f : 0.058f;
                line.positionCount = i == 0 ? 7 : 5;
                line.useWorldSpace = false;
            }
            return lines;
        }

        private void DrawMarkers(LineRenderer[] lines, HexCoordinate cell, HexBuildableProperty data, int direction, Color color, bool placed)
        {
            if (lines == null || !map.TryGetSurfacePoint(cell, out var point)) return;
            var root = lines[0].transform.parent;
            root.SetPositionAndRotation(point + Vector3.up * 0.09f, map.CellsRoot.rotation);
            root.localScale = Vector3.one * map.Spacing;
            lines[0].startColor = lines[0].endColor = color;
            for (int i = 0; i <= 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                lines[0].SetPosition(i, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 0.53f);
            }

            if (data.kind == HexBuildableKind.Turret)
            { DrawTurretPorts(lines, cell, data, direction, color); return; }

            int arrows = data.kind == HexBuildableKind.RelayWall ? Mathf.Min(6, data.inputDirections?.Length ?? 0) :
                data.kind == HexBuildableKind.SpellTower ? 1 : 0;
            for (int i = 0; i < 6; i++)
            {
                var line = lines[i + 1];
                line.enabled = i < arrows;
                if (!line.enabled) continue;
                var offset = data.kind == HexBuildableKind.SpellTower ? data.castOffset :
                    HexCoordinate.GetNeighborDirection((Mathf.Clamp(data.inputDirections[i], 0, 5) + 3) % 6);
                offset = offset.Rotate(direction);
                var axis = offset.ToLocalPosition(1).normalized;
                var side = Vector3.Cross(Vector3.up, axis);
                var tip = axis * 0.44f;
                line.SetPosition(0, data.kind == HexBuildableKind.RelayWall ? -axis * 0.36f : -axis * 0.19f);
                line.SetPosition(1, tip);
                line.SetPosition(2, tip - axis * 0.14f + side * 0.10f);
                line.SetPosition(3, tip);
                line.SetPosition(4, tip - axis * 0.14f - side * 0.10f);
                float flash = placed ? map.World.ContactFlash(cell, cell + offset) : 0;
                line.startColor = line.endColor = Color.Lerp(color, Color.white, flash);
            }
        }

        private void DrawTurretPorts(LineRenderer[] lines, HexCoordinate cell, HexBuildableProperty data, int direction, Color color)
        {
            var turret = map.GetTurret(data.turret);
            int ports = turret == null ? 0 : turret.inputs.Length + (turret.cannonEffect == HexCannonEffect.Attraction ? 0 : turret.outputs.Length);
            for (int i = 0; i < 6; i++)
            {
                var line = lines[i + 1]; line.enabled = i < ports;
                if (!line.enabled) continue;
                bool incoming = i < turret.inputs.Length;
                int d = incoming ? turret.inputs[i] : turret.outputs[i - turret.inputs.Length];
                var offset = HexCoordinate.GetNeighborDirection(d).Rotate(direction);
                var axis = offset.ToLocalPosition(1).normalized;
                var side = Vector3.Cross(Vector3.up, axis);
                var start = axis * (incoming ? 0.53f : 0.08f);
                var tip = axis * (incoming ? 0.12f : 0.57f);
                var backward = (start - tip).normalized;
                line.SetPosition(0, start); line.SetPosition(1, tip);
                line.SetPosition(2, tip + backward * 0.14f + side * 0.10f);
                line.SetPosition(3, tip); line.SetPosition(4, tip + backward * 0.14f - side * 0.10f);
                var portColor = incoming ? new Color(1, 0.61f, 0.22f) : new Color(0.22f, 1, 0.89f);
                if (color.r > 0.95f && color.g < 0.3f) portColor = color;
                line.startColor = line.endColor = portColor;
            }
        }

        private void OnApplicationFocus(bool focused) { if (!focused) Finish(false); }
        private void OnDisable() => Finish(false);
        private void OnDestroy() { if (markerMaterial != null) Destroy(markerMaterial); }
    }
}
