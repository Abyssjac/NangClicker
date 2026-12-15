using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class GroveMage
    {
        bool vale, valeControl;
        public float ValeChantSeconds => Charging ? elapsed : 0;
        public Sprite ValePortrait => Charging && frames != null && frames.Length > 0
            ? frames[Mathf.FloorToInt(elapsed * 12) % frames.Length] : idle;

        void FaceRight(bool right)
        {
            if (!vale) { body.flipX = right; return; }
            // The sprite shader uses object space directly and ignores Unity's flip uniform.
            body.flipX = false;
            Vector3 scale = body.transform.localScale;
            scale.x = Mathf.Abs(scale.x) * (right ? -1 : 1);
            body.transform.localScale = scale;
        }

        // Test the entire pocket, not just the six immediate neighbours. Only move a
        // trapped wizard after the player has committed their final planning layout.
        void EnsureValeExit()
        {
            var queue = new Queue<HexCoordinate>();
            var seen = new HashSet<HexCoordinate>();
            int nearest = int.MaxValue;
            var safe = Cell;
            for (int i = 0; i < map.CellCount; i++)
            {
                var c = map.GetCellView(i).Coordinate;
                if (!ValePaths.Road(c) || !Walkable(c)) continue;
                queue.Enqueue(c);
                seen.Add(c);
            }
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c == Cell) return;
                int d = c.DistanceTo(Cell);
                if (d < nearest) { nearest = d; safe = c; }
                for (int i = 0; i < 6; i++)
                {
                    var n = c.GetNeighbor(i);
                    if (Walkable(n) && seen.Add(n)) queue.Enqueue(n);
                }
            }
            if (safe != Cell) Relocate(safe);
        }

        // Intersect the ray with the cube-distance boundary, then choose the
        // closest legal floor to that intersection. Do not snap an in-range
        // pointer on a tower to an unrelated neighbour.
        public HexCoordinate ValeAim(HexCoordinate requested)
        {
            if (Charging) return target;
            int range = CastRange(Selected);
            int distance = Cell.DistanceTo(requested);
            if (distance <= range) return requested;
            var origin = Cell.ToLocalPosition(1);
            var hit = Vector3.Lerp(origin, requested.ToLocalPosition(1), (float)range / distance);
            var best = Cell;
            float score = float.PositiveInfinity;
            for (int a = -range; a <= range; a++)
                for (int b = Mathf.Max(-range, -range-a); b <= Mathf.Min(range, range-a); b++)
                {
                    var c = Cell + HexCoordinate.FromAxial(a,b);
                    float error = (c.ToLocalPosition(1) - hit).sqrMagnitude;
                    if (error >= score || !map.IsMovable(c)) continue;
                    best = c;
                    score = error;
                }
            return best;
        }

        public void TickVale(bool allowControl, bool pointerOnBoard, HexCoordinate hover)
        {
            if (!vale || !map) return;
            valeControl = allowControl && Time.timeScale > 0 && (!run || run.Phase == EclipseRun.Stage.Battle);
            UpdateValeWell();
            if (!valeControl)
            {
                Cancel();
                Pose(false);
                return;
            }
            if (!Walkable(Cell)) { Cancel(); Relocate(Cell); }
            if (Move() || Input.GetMouseButtonDown(1))
            {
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
            if (!pointerOnBoard || Remaining(Selected) == 0)
            {
                HideValePreview();
                return;
            }
            var center = ValeAim(hover);
            if (!CanAim(center)) { HideValePreview(); return; }
            PreviewVale(center);
            if (Input.GetMouseButtonDown(0)) BeginChant(center);
        }
    }
}
