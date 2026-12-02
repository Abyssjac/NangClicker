using System.Collections.Generic;
using JackyUtility;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NangClicker.HexWave
{
    [DefaultExecutionOrder(-55), DisallowMultipleComponent, RequireComponent(typeof(HexWaveManager), typeof(SpellManager))]
    public sealed class HexBuildManager : MonoBehaviour
    {
        [SerializeField] private Camera inputCamera;
        [SerializeField] private Key_HexBuildablePP[] slots =
            { Key_HexBuildablePP.AbsorbWall, Key_HexBuildablePP.RelayWall, Key_HexBuildablePP.SpellTower };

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
        private HexCoordinate pendingCell;
        private int pendingDirection;
        private float elapsed;
        private LineRenderer[] preview;
        private Material markerMaterial;
        private HexCoordinate checkedCell;
        private int checkedVersion = -1;
        private double checkedUntil;
        private bool cachedBuildAllowed;

        public bool BuildMode { get; private set; }
        public int SelectedSlot { get; private set; }
        public int Direction { get; private set; }
        public float ChargeProgress => pending != null ? Mathf.Clamp01(elapsed / Mathf.Max(0.1f, pending.chargeDuration)) : 0;
        public string Status { get; private set; }
        public void Configure(Camera camera) => inputCamera = camera;

        private void Awake()
        {
            map = GetComponent<HexWaveManager>();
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
                HidePreview();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                spells.CancelCurrent();
                Finish(false);
                BuildMode = !BuildMode;
                if (!BuildMode) HidePreview();
                return;
            }

            if (!BuildMode) return;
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
                Status = ChargeProgress >= 1 ? "Release to build" : "Chanting";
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

            bool allowed = CanPreview(tile);
            if (!allowed) Status = tile.IsBuildableFloor
                ? "Occupied or needed for a route" : "Choose a marked buildable hex";
            ShowPreview(tile.Coordinate, buildable, Direction, allowed);
            if (allowed && Input.GetMouseButtonDown(0)) Begin(buildable, tile.Coordinate);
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

        private void Begin(HexBuildableProperty buildable, HexCoordinate cell)
        {
            var player = PlayerManager.Instance != null ? PlayerManager.Instance.ActivePlayer : null;
            if (player == null || !map.CanRaiseTerrainAt(cell)) return;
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
            bool built = commit && map.PlaceStructure(pendingCell, pending, pendingDirection);
            if (built)
            {
                structures.Add(new Structure
                {
                    data = pending, cell = pendingCell, direction = pendingDirection,
                    nextFire = map.World.Time, markers = CreateMarkers()
                });
                Status = pending.displayName + " built";
            }
            else if (commit) Status = "Build site changed";
            pending = null;
            if (lockedPlayer != null) lockedPlayer.ReleaseMovementLock(this);
            lockedPlayer = null;
            chant?.Finish(built);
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
            if (preview == null) preview = CreateMarkers();
            if (preview == null) return;
            preview[0].transform.parent.gameObject.SetActive(true);
            DrawMarkers(preview, cell, data, direction, valid ? data.color : new Color(1, 0.27f, 0.23f), false);
        }

        private void HidePreview()
        {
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

        private void OnApplicationFocus(bool focused) { if (!focused) Finish(false); }
        private void OnDisable() => Finish(false);
        private void OnDestroy() { if (markerMaterial != null) Destroy(markerMaterial); }
    }
}