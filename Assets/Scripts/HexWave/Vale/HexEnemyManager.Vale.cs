using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class HexEnemyManager
    {
        // Outside the Vale the original Eclipse and Grove movement rules still apply.
        bool vale;
        int valeWellId;
        float valeHealthScale = 1, valeSpeedScale = 1;

        public void EnableVale()
        {
            EnableGrove();
            vale = true;
        }

        public float ValeHealthScale
        {
            get => valeHealthScale;
            set => valeHealthScale = HexSpellProperty.Finite(value) ? Mathf.Clamp(value, .01f, 100f) : 1;
        }
        public float ValeSpeedScale
        {
            get => valeSpeedScale;
            set => valeSpeedScale = HexSpellProperty.Finite(value) ? Mathf.Clamp(value, .01f, 10f) : 1;
        }

        public float GroveWellRemaining => Mathf.Max(0, (float)(gravityUntil - simulationClock));
        public int ValeBlockedCount => CountValePhase(ValePhase.Blocked);
        public int ValeReturningCount => CountValePhase(ValePhase.Returning);
        public int ValeReturned { get; private set; }
        public long ValeReturnDamage { get; private set; }
        public int ValeOffRoadCount
        {
            get
            {
                int count = 0;
                if (vale)
                    foreach (var enemy in movingEnemies)
                        if (!ValePaths.Road(enemy.cell)) count++;
                return count;
            }
        }

        enum ValePhase { March, Pull, Captured, Blocked, Returning }
        struct ValeMotion
        {
            public ValePhase phase;
            public int wellId;
            public Vector3 departure, current;
        }

        int CountValePhase(ValePhase phase)
        {
            int count = 0;
            foreach (var enemy in movingEnemies)
                if (enemy.valeMotion.phase == phase) count++;
            return count;
        }

        void ResetValeCounters()
        {
            ValeReturned = 0;
            ValeReturnDamage = 0;
        }

        // Positions are local to the board, in tile spacings. Freeze the original
        // lane cursor for the whole excursion, even when crossing a different lane.
        bool AdvanceValeGravity(MovingEnemy enemy, float dt)
        {
            ref ValeMotion motion = ref enemy.valeMotion;
            bool active = simulationClock < gravityUntil;
            if (motion.phase == ValePhase.March)
            {
                if (!active || enemy.cell == HexCoordinate.Origin) return false;
                Vector3 position = Vector3.Lerp(enemy.from.ToLocalPosition(1),
                    enemy.to.ToLocalPosition(1), enemy.fraction);
                if ((position - gravityCenter).sqrMagnitude > gravityRadiusSquared) return false;
                motion.departure = motion.current = position;
                motion.wellId = valeWellId;
                motion.phase = ValePhase.Pull;
            }

            // A recast cannot cut a corner through a tower: finish retracing the
            // verified outgoing segment before a different field can capture us.
            if (!active || motion.wellId != valeWellId) motion.phase = ValePhase.Returning;
            if (motion.phase == ValePhase.Returning)
            {
                motion.current = Vector3.MoveTowards(motion.current, motion.departure, 3f * dt);
                if (motion.current.Equals(motion.departure))
                {
                    motion.phase = ValePhase.March;
                    enemy.held = false;
                    ValeReturned++;
                    // Rebuild from/to/fraction from the unchanged fractional lane
                    // cursor, consuming no extra travel time on the arrival step.
                    AdvanceGroveEnemy(enemy, 0);
                    return true;
                }
            }
            else if (motion.phase == ValePhase.Pull)
            {
                Vector3 start = motion.current;
                float amount = (enemy.boss ? 1.4f : 3.2f) * dt;
                Vector3 goal = Vector3.MoveTowards(start, gravityCenter, amount);
                if (SweepVale(start, goal, out motion.current)) motion.phase = ValePhase.Blocked;
                else if (motion.current.Equals(gravityCenter)) motion.phase = ValePhase.Captured;
                GrovePulledTiles += Vector3.Distance(start, motion.current);
            }

            enemy.held = motion.phase == ValePhase.Blocked || motion.phase == ValePhase.Captured;
            // Height interpolation, bounce, and the ordinary hurt timer all read
            // the actual occupied cell during pull, impact, capture and return.
            enemy.cell = enemy.from = enemy.to = HexCoordinate.FromLocalPosition(motion.current, 1);
            enemy.fraction = 0;
            enemy.position = waveManager.CellsRoot.TransformPoint(motion.current * waveManager.Spacing);
            enemy.position.y = waveManager.GetSimulationSurface(enemy.cell).y;
            return true;
        }

        // A step shorter than 1/4 tile can intersect only the current cell and
        // its six neighbours. Clip against the full hex, not just the destination
        // cell, so a line grazing a thin blocked corner cannot tunnel through it.
        bool SweepVale(Vector3 start, Vector3 goal, out Vector3 reached)
        {
            reached = start;
            int steps = Mathf.Max(1, Mathf.CeilToInt(4 * Vector3.Distance(start, goal)));
            for (int s = 1; s <= steps; s++)
            {
                Vector3 end = s == steps ? goal : Vector3.Lerp(start, goal, (float)s / steps);
                Vector3 delta = end - reached;
                var cell = HexCoordinate.FromLocalPosition(reached, 1);
                float first = float.PositiveInfinity;
                for (int i = 0; i < 6; i++)
                {
                    var neighbour = cell.GetNeighbor(i);
                    if (neighbour != HexCoordinate.Origin && waveManager.IsMovable(neighbour)) continue;
                    Vector3 local = reached - neighbour.ToLocalPosition(1);
                    float enter = 0, exit = 1;
                    if (Clip(local.z, delta.z, ref enter, ref exit) &&
                        Clip(.8660254f * local.x + .5f * local.z, .8660254f * delta.x + .5f * delta.z, ref enter, ref exit) &&
                        Clip(.8660254f * local.x - .5f * local.z, .8660254f * delta.x - .5f * delta.z, ref enter, ref exit))
                        first = Mathf.Min(first, enter);
                }
                if (first <= 1)
                {
                    // Stay on the free side of a shared edge when rounding to
                    // the current damage cell, including on a very shallow graze.
                    reached += delta * Mathf.Max(0, first - .001f / Mathf.Max(.001f, delta.magnitude));
                    return true;
                }
                reached = end;
            }
            return false;
        }

        static bool Clip(float start, float delta, ref float enter, ref float exit)
        {
            const float edge = .5001f;
            if (Mathf.Abs(delta) < 1e-7f) return Mathf.Abs(start) <= edge;
            float lo = (-edge - start) / delta;
            float hi = (edge - start) / delta;
            enter = Mathf.Max(enter, Mathf.Min(lo, hi));
            exit = Mathf.Min(exit, Mathf.Max(lo, hi));
            return enter <= exit;
        }
    }
}
