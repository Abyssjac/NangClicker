using UnityEngine;

namespace NangClicker.HexWave
{
    /// <summary>Grove owns the input clock. No player or spell input runs outside Tick.</summary>
    [DisallowMultipleComponent]
    public sealed partial class GroveMage : MonoBehaviour
    {
        const float WellRadius = 2.75f, WellDuration = 4.5f, ReleaseTime = .42f;
        static readonly int[] Limit = { 3, 2, 1 };
        static readonly int[] Reach = { 4, 6, 5 };
        static readonly float[] Chant = { .55f, 1.2f, .95f };
        readonly int[] remaining = new int[3];
        HexWaveManager map;
        EclipseRun run;
        HexEnemyManager enemies;
        Camera cam;
        HexPlayerMotor player;
        SpriteRenderer body;
        EclipseSound sound;
        HexCoordinate target, wellCenter;
        float elapsed, wellLeft, releaseLeft, stepPhase, messageEnd;
        string message;
        int selected, releasedSpell;

        public HexCoordinate Cell { get; private set; }
        public bool Charging { get; private set; }
        public float Progress => Charging ? Mathf.Clamp01(elapsed / Seconds(Selected)) : 0;
        public bool PortraitVisible { get; set; } = true;
        public string Feedback => vale ? "" : Charging ? (Progress >= 1 ? "Release!" : "Hold to chant")
            : Time.unscaledTime < messageEnd ? message : "";
        public int Selected
        {
            get => selected;
            set
            {
                if ((uint)value >= Limit.Length || value == selected) return;
                Cancel();
                selected = value;
                messageEnd = 0;
            }
        }
        public bool Unlimited(int slot) => vale && slot == 0;
        // An unlimited spell always has one cast available. The UI displays infinity.
        public int Capacity(int index) => Unlimited(index) ? 1 : (uint)index < Limit.Length ? Limit[index] : 0;
        public int Remaining(int index) => Unlimited(index) ? 1 : (uint)index < remaining.Length ? remaining[index] : 0;
        public int CastRange(int index) => (uint)index < Reach.Length ? Reach[index] : 0;
        public float Seconds(int index) => Unlimited(index) ? .35f : (uint)index < Chant.Length ? Chant[index] : 0;
        public bool CanAim(HexCoordinate c) => map && map.IsMovable(c) && Cell.DistanceTo(c) <= CastRange(Selected);

        public void Setup(HexWaveManager map, Camera cam, HexPlayerMotor player)
        {
            this.map = map;
            vale = map.GetComponent<ValeStage>() != null;
            run = map.GetComponent<EclipseRun>();
            this.cam = cam;
            this.player = player;
            enemies = map.GetComponent<HexEnemyManager>();
            sound = map.GetComponent<EclipseSound>();
            // The prefab's free-roaming controller permits falling off the island.
            // Keep the prefab and its sprite; constrain motion to the authored grid.
            player.enabled = false;
            player.GetComponent<CharacterController>().enabled = false;
            if (player.TryGetComponent<HexPlayerFacing>(out var facing)) facing.enabled = false;
            body = player.GetComponentInChildren<SpriteRenderer>(true);
            body.sortingOrder = 12;
            body.transform.localScale = Vector3.one * (map.Spacing * 1.68f / body.sprite.bounds.size.y);
            if (vale) SetupValeEffects();
            else SetupEffects();
            ResetMage();
        }

        public void ResetMage()
        {
            Selected = 0;
            NewWave();
            stepPhase = 0;
            FaceRight(true);
            Relocate(player.SpawnCell != default ? player.SpawnCell : HexCoordinate.FromAxial(-3, 1));
        }

        public void NewWave()
        {
            ClearEffects();
            Limit.CopyTo(remaining, 0);
            if (vale && run && run.Phase == EclipseRun.Stage.Battle) EnsureValeExit();
        }

        public void ClearEffects()
        {
            Cancel();
            messageEnd = wellLeft = releaseLeft = 0;
            if (vale)
            {
                valeControl = false;
                HideValeWell();
                return;
            }
            if (map && map.TryGetComponent<EclipseArt>(out var art)) art.ClearStarfall();
            if (effects)
                foreach (Transform child in effects)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
            if (well) well.enabled = false;
            if (aim) aim.enabled = false;
            if (reach) reach.enabled = false;
        }

        public void Cancel()
        {
            EndCharge(false);
            if (aim) aim.enabled = false;
            if (reach) reach.enabled = false;
        }

        void OnApplicationFocus(bool focused) { if (!focused) Cancel(); }
        void OnDisable() => ClearEffects();

        void Inform(string text)
        {
            message = text;
            messageEnd = Time.unscaledTime + 1.2f;
        }

        bool Walkable(HexCoordinate c) =>
            c != HexCoordinate.Origin && map.IsMovable(c) && map.TryGetCell(c, out var tile) && !tile.IsWall;

        // Undo or a preset may have restored a tower on the player's current tile.
        void Relocate(HexCoordinate preferred)
        {
            int best = int.MaxValue;
            for (int i = 0; i < map.CellCount; i++)
            {
                var c = map.GetCellView(i).Coordinate;
                int distance = preferred.DistanceTo(c);
                if (distance >= best || !Walkable(c)) continue;
                best = distance;
                Cell = c;
                if (best == 0) break;
            }
            player.transform.position = map.GetSimulationSurface(Cell);
            Pose(false);
        }

        bool Step(Vector3 delta)
        {
            var p = player.transform.position + delta;
            if (!map.TryGetCellAtWorld(p, out var tile) || !Walkable(tile.Coordinate)) return false;
            Cell = tile.Coordinate;
            player.transform.position = p;
            return true;
        }

        void Pose(bool moving)
        {
            var foot = player.transform.position;
            if (map.TryGetSurfacePoint(Cell, out var surface))
                foot.y = surface.y + .06f * map.Spacing;
            player.transform.position = foot;
            body.transform.rotation = cam.transform.rotation;
            float lift = moving ? Mathf.Abs(Mathf.Sin(stepPhase)) * .085f : 0;
            // charfront is centred, while the original prefab sprite has a foot pivot.
            float anchor = -body.sprite.bounds.min.y * body.transform.lossyScale.y;
            body.transform.position = foot + cam.transform.up * (anchor + lift * map.Spacing);
            if (!vale) DrawGround(mark, foot, 1.05f, Charging ? Tint[Selected] : new Color(1, .84f, .32f), 24);
        }

        bool Move()
        {
            int x = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            int y = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
            if (x == 0 && y == 0) { Pose(false); return false; }
            if (x != 0) FaceRight(x > 0);
            var right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            var forward = Vector3.Cross(right, Vector3.up);
            var dir = (right * x + forward * y).normalized;
            float travel = 4.6f * Mathf.Min(.12f, Time.deltaTime);
            int steps = Mathf.Max(1, Mathf.CeilToInt(travel / .16f));
            var delta = dir * (map.Spacing * travel / steps);
            Vector3 before = player.transform.position;
            for (int i = 0; i < steps; i++)
            {
                if (Step(delta)) continue;
                // Slide along an oblique hex edge instead of getting stuck at its corner.
                if (!map.TryGetCellAtWorld(player.transform.position + delta, out var blocked)) break;
                var normal = (blocked.Coordinate.ToLocalPosition(1) - Cell.ToLocalPosition(1)).normalized;
                if (!Step(Vector3.ProjectOnPlane(delta, normal))) break;
            }
            float distance = (player.transform.position - before).magnitude / map.Spacing;
            stepPhase += distance * 3.8f;
            Pose(distance > .001f);
            return true;
        }

        public void Tick(bool battle, bool pointerOnBoard, HexCoordinate hover)
        {
            if (vale) { TickVale(battle, pointerOnBoard, hover); return; }
            if (Time.timeScale <= 0) return;
            if (!Walkable(Cell)) { Cancel(); Relocate(Cell); }
            bool moving = Move();
            DrawActiveEffects();
            if (!battle || moving || Input.GetMouseButtonDown(1))
            {
                if (Charging) Inform("Cancelled");
                Cancel();
                return;
            }
            if (Charging)
            {
                AdvanceChant(Time.deltaTime);
                if (Input.GetMouseButtonUp(0)) EndChant(pointerOnBoard);
                else if (!Input.GetMouseButton(0)) Cancel();
                return;
            }
            Preview(pointerOnBoard, hover);
            if (pointerOnBoard && Input.GetMouseButtonDown(0)) BeginChant(hover);
        }

        public bool BeginChant(HexCoordinate c)
        {
            if (!map || Charging || (run && run.Phase != EclipseRun.Stage.Battle)) return false;
            if (vale)
            {
                if (!valeControl) return false;
                c = ValeAim(c);
            }
            if (Remaining(Selected) <= 0) { Inform("Refills next wave"); return false; }
            if (!CanAim(c))
            {
                Inform(map.IsMovable(c) ? "Move closer" : "Aim at open ground");
                return false;
            }
            target = c;
            releaseLeft = elapsed = 0;
            Charging = true;
            FaceRight(Vector3.Dot(cam.transform.right, map.GetSimulationSurface(target) - player.transform.position) > 0);
            if (vale) PreviewVale(target);
            else BeginCircle();
            BeginSound();
            return true;
        }

        public void AdvanceChant(float dt)
        {
            if (!Charging || !HexSpellProperty.Finite(dt) || dt <= 0) return;
            bool wasReady = Progress >= 1;
            elapsed += dt;
            UpdateSound(!wasReady && Progress >= 1);
            if (vale) DrawValeCircle(target);
            if (circle) circle.SetCharge(Progress, Progress >= 1);
        }

        public bool EndChant(bool pointerOnBoard)
        {
            if (!Charging) return false;
            if (!pointerOnBoard || Progress < 1 || (run && run.Phase != EclipseRun.Stage.Battle))
            {
                Inform(pointerOnBoard && Progress < 1 ? "Hold longer" : "Cancelled");
                Cancel();
                return false;
            }
            bool success = CanAim(target);
            if (success && Selected == 2)
                success = enemies.GroveGravity(target, WellDuration, WellRadius);
            else if (success)
            {
                var shape = map.GetTurretWave(Selected == 0 ? Key_HexTurretWavePP.Pulse : Key_HexTurretWavePP.Ring);
                success = vale && Selected == 0
                    ? map.World.TryEmitValePulse(target, shape, map.SimulationSettings)
                    : map.World.TryEmitTurretWave(target, 0, Selected == 0 ? 96 : 220, 1,
                        shape, map.SimulationSettings, 6);
            }
            EndCharge(success);
            if (!success) { Inform("Cast blocked"); return false; }
            if (!Unlimited(Selected)) remaining[Selected]--;
            releasedSpell = Selected;
            releaseLeft = ReleaseTime;
            if (!vale && Selected == 1 && map.TryGetComponent<EclipseArt>(out var art)) art.Starfall(target);
            if (Selected == 2)
            {
                wellCenter = target;
                wellLeft = WellDuration;
                if (vale) ShowValeWell();
                else DrawGround(well, map.GetSimulationSurface(wellCenter), WellRadius * 2, Tint[2], -48);
            }
            if (!sound) sound = map.GetComponent<EclipseSound>();
            if (sound) sound.Cue(8);
            Inform(Selected == 0 ? "Pulse" : Selected == 1 ? "Starfall" : "Gravity Well");
            return true;
        }
    }
}
