using System.Collections.Generic;
using UnityEngine;
using static NangClicker.HexWave.Key_HexEnemyPP;
using static NangClicker.HexWave.HexPortalId;

namespace NangClicker.HexWave
{
    // A campaign uses the same goal, damage samples and portal queue as the sandbox.
    // Only the timeline, predictable route choices and run-local enemy stats differ.
    public sealed partial class HexEnemyManager
    {
        private const int EclipseBossDamage = 24;
        private bool eclipse;
        private bool grove;
        private double gravityUntil;
        private Vector3 gravityCenter;
        private float gravityRadiusSquared;
        private int eclipseNumber;
        private Sprite eclipseBarSprite;

        private readonly struct Pack
        {
            public readonly HexPortalId gate;
            public readonly Key_HexEnemyPP type;
            public readonly int count;
            public readonly float start, interval;
            public readonly bool boss;

            public Pack(HexPortalId gate, Key_HexEnemyPP type, int count, float start, float interval, bool boss = false)
            {
                this.gate = gate;
                this.type = type;
                this.count = count;
                this.start = start;
                this.interval = interval;
                this.boss = boss;
            }
        }

        private sealed class Assault
        {
            public readonly string name, preview;
            public readonly int gates, total;
            public readonly float vitality;
            public readonly Pack[] packs;

            public Assault(string name, string preview, float vitality, params Pack[] packs)
            {
                this.name = name;
                this.preview = preview;
                this.vitality = vitality;
                this.packs = packs;
                foreach (var pack in packs)
                {
                    gates |= 1 << (int)pack.gate;
                    total += pack.count;
                }
            }
        }

        // Times in combat seconds. Staggered departures let faster units overtake
        // escorts at the inner ring, rewarding area coverage at the merge.
        private static readonly Assault[] Campaign =
        {
            new Assault("First Light", "B   /   8 slimes", 0.60f,
                new Pack(B, Moss, 8, 0, 3)),
            new Assault("Slipstream", "A   /   12 fast goblins", 0.85f,
                new Pack(A, Swift, 6, 0, 1.6f), new Pack(A, Swift, 6, 14, 1.6f)),
            new Assault("Bound in Stone", "C   /   5 tomes, 6 slimes", 1.25f,
                new Pack(C, Granite, 5, 0, 4), new Pack(C, Moss, 6, 3, 3.6f)),
            new Assault("Twin Tides", "A + C   /   Slimes and goblins", 1.65f,
                new Pack(A, Moss, 10, 0, 2.2f), new Pack(C, Swift, 12, 3, 1.8f)),
            new Assault("Convergence", "All gates   /   Tomes at B", 2.35f,
                new Pack(B, Granite, 6, 0, 3.2f), new Pack(A, Swift, 9, 6, 2.1f),
                new Pack(C, Moss, 9, 2, 2.4f)),
            new Assault("Iron Choir", "All gates   /   Heavy flanks", 3.2f,
                new Pack(A, Granite, 6, 0, 3), new Pack(C, Granite, 6, 1, 3),
                new Pack(B, Swift, 14, 3, 1.55f)),
            new Assault("Afterimage", "All gates   /   Goblin rush", 3.85f,
                new Pack(A, Swift, 15, 0, 1.55f), new Pack(C, Swift, 15, 2, 1.55f),
                new Pack(B, Moss, 12, 0, 1.9f)),
            new Assault("Total Eclipse", "All gates   /   Lethal boss at B", 4.3f,
                new Pack(A, Moss, 11, 0, 2.1f), new Pack(C, Granite, 6, 0, 3.3f),
                new Pack(B, Granite, 1, 8, 0, true), new Pack(B, Swift, 10, 10, 1.5f))
        };

        // Repeat the last four tactical patterns. Scale health rather than object
        // count so an endless session still has bounded simultaneous enemies.
        private Assault Pattern(int number)
        {
            if (overload) return OverloadPattern(number);
            int wave = Mathf.Max(1, number);
            return Campaign[wave <= 8 ? wave - 1 : 4 + (wave - 9) % 4];
        }

        public string EclipseName(int number) => Pattern(number).name;
        public string EclipsePreview(int number) => Pattern(number).preview;
        public int EclipseTotal(int number) => Pattern(number).total;
        public int EclipseGates(int number) => Pattern(number).gates;
        public float EclipseBossFraction
        {
            get
            {
                foreach(var enemy in movingEnemies)
                    if(enemy.boss)return (float)enemy.hp / enemy.eclipseHealth;
                return 0;
            }
        }
        public bool EclipseCleared => eclipseNumber > 0 && Queued == 0 && movingEnemies.Count == 0 && targetPointsRemaining > 0;

        public void EnableGrove() => grove = true;

        public float GrovePulledTiles { get; private set; }
        public int GroveHeldCount
        {
            get
            {
                int count = 0;
                foreach (var enemy in movingEnemies) if (enemy.held) count++;
                return count;
            }
        }

        // All distances below are measured in tile spacings on the ground plane.
        // Bouncing visuals and surface waves never change the field's footprint.
        public bool GroveGravity(HexCoordinate target, float duration, float radius)
        {
            if (!grove || !eclipse || eclipseNumber < 1 || targetPointsRemaining == 0 ||
                SimulationPaused || EclipseCleared || !HexSpellProperty.Finite(duration) ||
                !HexSpellProperty.Finite(radius) || duration <= 0 || radius <= 0 ||
                !waveManager.TryGetCell(target, out var tile) || tile.IsWall) return false;
            if (vale) valeWellId++;
            gravityUntil = simulationClock + duration;
            gravityCenter = target.ToLocalPosition(1);
            gravityRadiusSquared = radius * radius;
            return true;
        }

        // A bend can enter the circle twice. Scan only the contiguous in-range
        // portion of this enemy's birth lane, never the branch of another gate.
        private int GravityAnchor(HexCoordinate[] lane, float progress)
        {
            if (simulationClock >= gravityUntil) return -1;
            int segment = Mathf.FloorToInt(progress);
            var current = Vector3.Lerp(lane[segment].ToLocalPosition(1),
                lane[segment+1].ToLocalPosition(1), progress-segment);
            if ((current-gravityCenter).sqrMagnitude > gravityRadiusSquared) return -1;

            float best = float.PositiveInfinity;
            int anchor = -1;
            for (int direction = -1; direction <= 1; direction += 2)
            {
                int start = direction < 0 ? segment : segment+1;
                // A spell may never drag an enemy into the Core.
                for (int i = start; i >= 0 && i < lane.Length-1; i += direction)
                {
                    float distance = (lane[i].ToLocalPosition(1)-gravityCenter).sqrMagnitude;
                    if (distance > gravityRadiusSquared) break;
                    if (distance > best + 0.0001f ||
                        (Mathf.Abs(best-distance) < 0.0001f && i > anchor)) continue;
                    best = distance;
                    anchor = i;
                }
            }
            return anchor;
        }

        private bool AdvanceGroveEnemy(MovingEnemy enemy, float dt)
        {
            var lane = enemy.groveLane;
            float previous = enemy.groveProgress;
            int anchor = vale ? -1 : GravityAnchor(lane, previous);
            int end = lane.Length - 1;
            if (anchor >= 0)
            {
                float pullSpeed = enemy.boss ? 0.72f : 2.75f;
                enemy.groveProgress = Mathf.MoveTowards(previous, anchor, pullSpeed * dt);
                GrovePulledTiles += Mathf.Max(0, previous - enemy.groveProgress);
            }
            else enemy.groveProgress += enemy.eclipseSpeed * dt / waveManager.Spacing;
            enemy.held = anchor >= 0 && enemy.groveProgress == anchor;
            if (overload)
            {
                float depth = Mathf.Clamp01(enemy.groveProgress / end);
                if (enemy.boss) OverloadBossDeepest = Mathf.Max(OverloadBossDeepest, depth);
                else OverloadDeepest = Mathf.Max(OverloadDeepest, depth);
            }
            if (enemy.groveProgress >= end) return true;

            int segment = Mathf.FloorToInt(enemy.groveProgress);
            enemy.from = lane[segment];
            enemy.to = lane[segment+1];
            enemy.fraction = enemy.groveProgress - segment;
            enemy.cell = enemy.fraction < 0.5f ? enemy.from : enemy.to;
            enemy.position = Vector3.Lerp(waveManager.GetSimulationSurface(enemy.from),
                waveManager.GetSimulationSurface(enemy.to), enemy.fraction);
            return false;
        }

        public void SetupEclipse()
        {
            eclipse = true;
            eclipseNumber = 0;
            gravityUntil = 0;
            GrovePulledTiles = 0;
            ResetValeCounters();
            ResetOverloadMetrics();
            initialTargetPoints = 24;
            SimulationPaused = false;
            ResetEnemySimulation();
        }

        public void StartEclipseWave(int number)
        {
            if (!eclipse || !ShowcaseReady || number < 1 || Queued != 0 ||
                movingEnemies.Count != 0 || targetPointsRemaining == 0) return;
            eclipseNumber = number;
            gravityUntil = 0;
            GrovePulledTiles = 0;
            ResetValeCounters();
            ResetOverloadMetrics();
            var pattern = Pattern(number);
            foreach (var pack in pattern.packs)
            {
                var data = enemyDatabase.GetByEnum(pack.type);
                var gate = portalLookup[pack.gate];
                for (int i = 0; i < pack.count; i++)
                {
                    pendingSpawns.Add(new Spawn
                    {
                        time = simulationClock + (pack.start + i * pack.interval) * (overload ? 1f : 1.23f),
                        enemy = data, source = gate, boss = pack.boss
                    });
                }
            }
            pendingSpawns.Sort((a, b) => a.time.CompareTo(b.time));
            RefreshPortals();
        }

        // Path preview and movement share the same shortest-path tie breaker.
        public void EclipseRoute(HexPortalId gate, List<HexCoordinate> path)
        {
            path.Clear();
            if (!portalLookup.TryGetValue(gate, out var source)) return;
            var cell = source.Cell;
            path.Add(cell);
            while (NextEclipseCell(cell, out var next))
            {
                path.Add(next);
                cell = next;
            }
        }

        private bool NextEclipseCell(HexCoordinate current, out HexCoordinate next)
        {
            if (vale) return ValePaths.Next(current, out next);
            if (grove) return GrovePaths.Next(current, out next);
            next = current;
            if (!distanceField.TryGetValue(current, out int distance) || distance == 0) return false;
            for (int i = 0; i < 6; i++)
            {
                var candidate = current.GetNeighbor(i);
                if (!distanceField.TryGetValue(candidate, out int d) || d >= distance) continue;
                next = candidate;
                return true;
            }
            return false;
        }

        public struct EclipseGroup
        {
            public HexPortalId gate;
            public HexEnemyProperty data;
            public int count,health;
            public bool boss;
        }

        // Shared roads give the central outlet more contact time. Let the
        // third wave warn a single straight-line defence before the heavy flanks.
        static readonly float[] GroveVitality = { .60f, .85f, 1.95f, 2.5f, 3.4f, 3.6f, 4f, 4.3f };

        int EclipseHealth(int wave, HexEnemyProperty data, bool boss)
        {
            if (overload) return OverloadHealth(wave, data.EnumKey, boss);
            int index = wave <= 8 ? Mathf.Max(0, wave - 1) : 4 + (wave - 9) % 4;
            float vitality = (grove ? GroveVitality[index] : Pattern(wave).vitality)
                * (1 + .12f * Mathf.Max(0,wave-8));
            if (vale)
            {
                // The short Lance no longer tracks the Codex across the last bend.
                // Tune only this scene. The first two teaching waves keep their original health.
                vitality *= ValeHealthScale * (boss ? .72f : wave < 3 ? 1 : .85f);
            }
            return Mathf.Clamp(Mathf.RoundToInt(data.maxHealth*vitality*(boss?2.16f:1f)),1,1000000);
        }
        public void EclipseForecast(int number,List<EclipseGroup> result)
        {
            result.Clear();
            foreach(var pack in Pattern(number).packs)
            {
                var data=enemyDatabase.GetByEnum(pack.type);
                int index=result.FindIndex(p=>p.gate==pack.gate&&p.data==data&&p.boss==pack.boss);
                if(index<0)result.Add(new EclipseGroup{gate=pack.gate,data=data,count=pack.count,
                    health=EclipseHealth(number,data,pack.boss),boss=pack.boss});
                else
                {
                    var group=result[index];
                    group.count+=pack.count;
                    result[index]=group;
                }
            }
        }

        private void InitializeEclipseEnemy(MovingEnemy enemy, SpriteRenderer body, bool boss)
        {
            var type = enemy.data.EnumKey;
            float endless = Mathf.Max(0, eclipseNumber - 8);
            
            enemy.boss = boss;
            enemy.hp = enemy.eclipseHealth = EclipseHealth(eclipseNumber,enemy.data,boss);
            enemy.eclipseSpeed = (boss ? 0.42f : type == Granite ? 0.55f : type == Swift ? 1.07f : 0.75f)
                * (1f + Mathf.Min(0.35f, 0.015f * endless));
            // The three roads now span 11 to 17 steps rather than nine.
            if (vale)
            {
                float tilesPerSecond = boss ? 1.10f : type == Granite ? 1.35f : type == Swift ? 2.18f : 1.52f;
                float speedScale = overload ? OverloadSpeed(eclipseNumber) :
                    ValeSpeedScale * (1f + Mathf.Min(0.35f, 0.015f * endless));
                enemy.eclipseSpeed = tilesPerSecond * waveManager.Spacing * speedScale;
            }
            else if (grove) enemy.eclipseSpeed *= 1.35f;

            if (boss)
            {
                enemy.view.name = "The Black Codex";
                enemy.view.localScale *= 1.85f;
                body.color = new Color(1.65f, 0.7f, 0.8f);
            }
            else if (type == Swift) enemy.view.localScale *= 0.52f;

            if (eclipseBarSprite == null)
            {
                var white = Texture2D.whiteTexture;
                eclipseBarSprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                    new Vector2(0, 0.5f), white.width, 0, SpriteMeshType.FullRect);
            }
            var back = CreateBar(enemy.view, 3, new Color(0.07f, 0.04f, 0.09f));
            float barWidth = boss ? 1.85f : 0.65f;
            float inverse = 1f / enemy.view.localScale.y;
            float size = enemy.data.visualSize * (boss ? 1.85f : type == Swift ? 0.52f : 1f);
            back.localPosition = new Vector3(-0.5f * barWidth, size + 0.13f, 0) * inverse;
            back.localScale = new Vector3(barWidth, boss ? 0.15f : 0.085f, 1) * inverse;
            enemy.healthFill = CreateBar(back, 4, boss ? new Color(1f, 0.75f, 0.16f) : new Color(1, 0.32f, 0.32f));
            UpdateEclipseHealth(enemy);
        }

        private Transform CreateBar(Transform parent, int order, Color color)
        {
            var bar = new GameObject("Vitality", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            bar.transform.SetParent(parent, false);
            bar.sprite = eclipseBarSprite;
            bar.sortingOrder = order;
            bar.color = color;
            return bar.transform;
        }

        private static void UpdateEclipseHealth(MovingEnemy enemy)
        {
            enemy.healthFill.localScale = new Vector3((float)enemy.hp / enemy.eclipseHealth, 0.70f, 1);
        }

        private void OnDestroy()
        {
            if (eclipseBarSprite != null) Destroy(eclipseBarSprite);
        }
    }
}
