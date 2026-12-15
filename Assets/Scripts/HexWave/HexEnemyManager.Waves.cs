using System;
using System.Collections.Generic;
using JackyUtility;
using TMPro;
using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class HexEnemyManager
    {
        [Header("Portal waves")]
        [SerializeField] private bool usePortalWaves;
        [SerializeField] private HexEnemyPortal[] portals = Array.Empty<HexEnemyPortal>();
        [SerializeField] private Key_HexEnemyWavePP[] waveOrder = Array.Empty<Key_HexEnemyWavePP>();
        [Min(0), SerializeField] private float waveBreak = 6;
        [Min(0), SerializeField] private float firstWaveDelay = 8;
        [SerializeField] private TMP_Text waveLabel;

        private sealed class MovingEnemy
        {
            public HexEnemyProperty data;
            public Transform view;
            public HexEnemyBounceVisual bounce;
            public int hp;
            public int eclipseHealth;
            public float eclipseSpeed;
            public HexCoordinate[] groveLane;
            public float groveProgress;
            public ValeMotion valeMotion;
            public bool held;
            public bool boss;
            public Transform healthFill;
            public HexTrainingTarget training;
            public TMP_Text healthText;
            public HexCoordinate from, to, cell;
            public Vector3 position, previousPosition;
            public float fraction;
            public int attractionId;
            public bool canMove=true,invincible;
            public HexCoordinate home;
            public int routeVersion=-1, detours;
            public HexCoordinate? previousCell;
            public double firstDamageTime=-1;
            public readonly Dictionary<HexCoordinate,int> routes=new Dictionary<HexCoordinate,int>();
        }

        private struct Spawn
        {
            public double time;
            public HexEnemyProperty enemy;
            public HexEnemyPortal source;
            public bool boss;
        }

        private readonly List<MovingEnemy> movingEnemies = new List<MovingEnemy>();
        private readonly List<Spawn> pendingSpawns = new List<Spawn>();
        private readonly Dictionary<HexPortalId, HexEnemyPortal> portalLookup = new Dictionary<HexPortalId, HexEnemyPortal>();
        private readonly Dictionary<HexCoordinate, int> alternateRoutes = new Dictionary<HexCoordinate, int>();
        private readonly Queue<HexCoordinate> routeQueue = new Queue<HexCoordinate>();
        private HexEnemyDatabase enemyDatabase;
        private HexEnemyWaveDatabase waveDatabase;
        private HexEnemyPortal activePortal;
        private int waveIndex, spawnIndex;
        private double waveStart;
        private bool waveActive, wavesReady, wavesCleared;
        private string waveMessage;

        public int ActiveWaveNumber => !showcase && wavesReady && !wavesCleared ? waveIndex + 1 : 0;
        public HexPortalId? ActivePortalId => activePortal != null ? activePortal.Id : (HexPortalId?)null;
        public bool WavesCleared => wavesCleared;

        public void ConfigurePortalWaves(HexEnemyPortal[] sources, Key_HexEnemyWavePP[] order, TMP_Text label)
        {
            usePortalWaves = true;
            portals = sources;
            waveOrder = order;
            waveLabel = label;
        }

        private void StartPortalWaves()
        {
            var databaseManager = PropertyDatabaseManager.Instance;
            enemyDatabase = databaseManager != null ? databaseManager.GetDatabase<HexEnemyDatabase>() : null;
            waveDatabase = databaseManager != null ? databaseManager.GetDatabase<HexEnemyWaveDatabase>() : null;
            portalLookup.Clear();
            foreach (var portal in portals)
            {
                if (portal == null || portal.Cell == HexCoordinate.Origin ||
                    !distanceField.ContainsKey(portal.Cell) || !portalLookup.TryAdd(portal.Id, portal))
                {
                    FailWaveSetup("The scene has a missing, duplicate or unreachable portal.");
                    return;
                }
            }

            if (enemyDatabase == null || waveDatabase == null || waveOrder.Length == 0)
            {
                FailWaveSetup("Enemy and wave databases and a wave order are required.");
                return;
            }

            foreach (var key in waveOrder)
            {
                var wave = waveDatabase.GetByEnum(key);
                if (wave == null || !portalLookup.ContainsKey(wave.portal) || wave.batches == null || wave.batches.Length == 0)
                {
                    FailWaveSetup($"Wave {key} needs a valid portal and at least one spawn batch.");
                    return;
                }
                foreach (var batch in wave.batches)
                {
                    var enemy = enemyDatabase.GetByEnum(batch.enemy);
                    if (enemy == null || enemy.sprite == null || enemy.maxHealth < 1 || enemy.baseDamage < 1 ||
                        !HexSpellProperty.Finite(enemy.moveSpeed) || enemy.moveSpeed <= 0 || batch.count < 1 ||
                        !HexSpellProperty.Finite(batch.offsetSeconds) || batch.offsetSeconds < 0 ||
                        !HexSpellProperty.Finite(batch.spawnSeconds) || batch.spawnSeconds < 0)
                    {
                        FailWaveSetup($"Wave {key} has an invalid spawn batch for {batch.enemy}.");
                        return;
                    }
                }
            }

            wavesReady = true;
            wavesCleared = false;
            waveIndex = 0;
            pendingSpawns.Clear();
            spawnIndex=0;
            if(showcase){RefreshPortals();return;}
            PrepareWave(firstWaveDelay);
        }

        private void FailWaveSetup(string message)
        {
            wavesReady = false;
            Debug.LogError(message, this);
            SetWaveMessage(message);
        }

        private void PrepareWave(float delay)
        {
            pendingSpawns.Clear();
            spawnIndex = 0;
            waveActive = false;
            waveStart = simulationClock + delay;
            var wave = waveDatabase.GetByEnum(waveOrder[waveIndex]);
            activePortal = portalLookup[wave.portal];
            foreach (var portal in portals) portal.SetHighlighted(portal == activePortal);

            Schedule(wave,activePortal,waveStart);
        }

        private void Schedule(HexEnemyWaveProperty wave,HexEnemyPortal source,double start)
        {
            foreach (var batch in wave.batches)
            {
                var enemy = enemyDatabase.GetByEnum(batch.enemy);
                for (int i = 0; i < batch.count; i++)
                {
                    float fraction = batch.count == 1 ? 0 : (float)i / (batch.count - 1);
                    pendingSpawns.Add(new Spawn { source=source, time = start + batch.offsetSeconds + fraction * batch.spawnSeconds, enemy = enemy });
                }
            }
            pendingSpawns.Sort((a, b) => a.time.CompareTo(b.time));
        }

        private void TickPortalWaves(float dt)
        {
            if (!wavesReady || wavesCleared || ((!showcase || eclipse) && targetPointsRemaining <= 0)) return;
            simulationClock += dt;
            if(preferOpenCells && !vale)CountOccupants();

            if (simulationClock + 1e-6 >= nextHurtTime)
            {
                HurtMovingEnemies();
                nextHurtTime += enemyHurtStep;
            }

            for (int i = movingEnemies.Count - 1; i >= 0; i--)
            {
                var enemy = movingEnemies[i];
                enemy.previousPosition = enemy.position;
                if (!AdvanceEnemy(enemy, dt)) continue;
                if (showcase)
                {
                    Escaped++;
                    RemoveEnemy(i);
                    if (eclipse)
                    {
                        RecordGoal(1, enemy.boss ? EclipseBossDamage : enemy.data.baseDamage);
                        if (targetPointsRemaining == 0) return;
                    }
                    continue;
                }
                if (enemy.data.infiniteHealth)
                {
                    enemy.from = enemy.to = enemy.cell = activePortal.Cell;
                    enemy.fraction = 0;
                    enemy.position = enemy.previousPosition = waveManager.GetSimulationSurface(activePortal.Cell);
                    continue;
                }
                RemoveEnemy(i);
                RecordGoal(1, enemy.data.baseDamage);
                if (targetPointsRemaining <= 0) return;
            }

            if(!showcase)waveActive |= simulationClock >= waveStart;
            bool spawned=false;
            while(spawnIndex<pendingSpawns.Count && pendingSpawns[spawnIndex].time<=simulationClock)
            {
                var request=pendingSpawns[spawnIndex];
                var cell = request.source.Cell;
                if (!eclipse && !TrySpawnCell(request.source, out cell)) break;
                var spawnedEnemy = CreateMovingEnemy(request.enemy,cell,true,request.enemy.infiniteHealth,request.boss);
                if (grove) spawnedEnemy.groveLane = (vale ? ValePaths.Lanes : GrovePaths.Lanes)[(int)request.source.Id];
                spawnIndex++;
                spawned=true;
            }
            if(showcase)
            {
                if (spawned)
                {
                    if (overload) OverloadPeak = Mathf.Max(OverloadPeak, movingEnemies.Count);
                    RefreshPortals();
                }
                if(spawnIndex==pendingSpawns.Count && spawnIndex>0){pendingSpawns.Clear();spawnIndex=0;}
                return;
            }

            if (waveActive && spawnIndex == pendingSpawns.Count && !movingEnemies.Exists(enemy => !enemy.data.infiniteHealth))
            {
                if (++waveIndex >= waveOrder.Length)
                {
                    wavesCleared = true;
                    activePortal.SetHighlighted(false);
                    activePortal = null;
                    SetWaveMessage("ALL WAVES CLEARED");
                    return;
                }
                PrepareWave(waveBreak);
            }

            string title = $"WAVE {waveIndex + 1}/{waveOrder.Length}  ·  GATE {activePortal.Id}";
            SetWaveMessage(waveActive ? $"{title}  ·  {movingEnemies.Count + pendingSpawns.Count - spawnIndex} SLIMES"
                : $"{title} IN {Mathf.CeilToInt((float)(waveStart - simulationClock))}s");
        }

        private void SetWaveMessage(string message)
        {
            if (waveLabel == null || waveMessage == message) return;
            waveMessage = message;
            waveLabel.text = message;
        }

        private MovingEnemy CreateMovingEnemy(HexEnemyProperty data,HexCoordinate cell,bool canMove,bool invincible, bool boss = false)
        {
            var instance = new GameObject(data.displayName, typeof(HexFacingCamera));
            instance.transform.SetParent(transform, true);
            var body = new GameObject("Body",typeof(SpriteRenderer));body.transform.SetParent(instance.transform,false);
            var sprite = body.GetComponent<SpriteRenderer>();
            sprite.sprite = data.sprite;
            float spriteHeight = Mathf.Max(0.01f, data.sprite.bounds.size.y);
            instance.transform.localScale = Vector3.one * data.visualSize / (spriteHeight * Mathf.Clamp(data.visibleHeightFraction,0.01f,1));
            var position = waveManager.GetSimulationSurface(cell);
            instance.transform.position = position + Vector3.up * 0.025f;
            var healthText = eclipse ? null : CreateHealthText(instance.transform, data);
            var bounce=instance.AddComponent<HexEnemyBounceVisual>();
            var enemy=new MovingEnemy
            { bounce=bounce, data = data, hp = data.maxHealth, healthText = healthText, from = cell, to = cell, cell = cell, home=cell, canMove=canMove,invincible=invincible, position = position, previousPosition = position, view = instance.transform };
            if (eclipse) InitializeEclipseEnemy(enemy, sprite, boss);
            bounce.Initialize(body.transform,data,eclipse ? enemy.healthFill.parent : healthText.transform);
            movingEnemies.Add(enemy);return enemy;
        }

        private TMP_Text CreateHealthText(Transform parent, HexEnemyProperty data)
        {
            var label = new GameObject("Health", typeof(TextMeshPro));
            label.transform.SetParent(parent, false);
            float scale = Mathf.Max(0.001f, parent.localScale.y);
            label.transform.localPosition = Vector3.up * (data.visualSize + 0.20f) / scale;
            label.transform.localScale = Vector3.one / scale;
            var text = label.GetComponent<TextMeshPro>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = 3.2f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1, 0.96f, 0.82f);
            text.rectTransform.sizeDelta = new Vector2(1.7f, 0.45f);
            text.text = data.infiniteHealth ? "∞  ·  0 DMG" : $"{data.maxHealth} / {data.maxHealth}";
            text.GetComponent<MeshRenderer>().sortingOrder = 2;
            return text;
        }

        private bool AdvanceEnemy(MovingEnemy enemy, float dt)
        {
            if (vale && AdvanceValeGravity(enemy, dt)) return false;
            if (grove) return AdvanceGroveEnemy(enemy, dt);
            var attraction = waveManager.World.Attraction.Select(enemy.cell, enemy.attractionId);
            int owner = attraction != null ? attraction.Id : 0;
            if(manualSandbox)EnsureSandboxRoutes(enemy);
            var routes = attraction != null ? attraction.Routes : manualSandbox ? enemy.routes : distanceField;
            if (owner != enemy.attractionId)
            {
                enemy.attractionId = owner;
                // Reverse an existing edge without changing world position when the new goal is behind us.
                if (enemy.from != enemy.to && routes.TryGetValue(enemy.from, out int fromDistance) &&
                    (!routes.TryGetValue(enemy.to, out int toDistance) || fromDistance < toDistance))
                { var previous = enemy.from; enemy.from = enemy.to; enemy.to = previous; enemy.fraction = 1 - enemy.fraction; }
            }
            float movement = (attraction != null ? attraction.Data.pullSpeed : manualSandbox && !enemy.canMove ? 0 :
                eclipse ? enemy.eclipseSpeed : enemy.data.moveSpeed) * dt;
            while (movement > 0)
            {
                if (enemy.from == enemy.to)
                {
                    if (!manualSandbox && attraction == null && enemy.cell == HexCoordinate.Origin) return true;
                    if (!manualSandbox && attraction==null)
                    {
                        if (eclipse)
                        {
                            if (!NextEclipseCell(enemy.from, out enemy.to)) break;
                        }
                        else if(!PickAdvance(enemy,out enemy.to))break;
                        if(preferOpenCells)ReserveCell(enemy.to);
                    }
                    else if (!PickRouteCell(routes, enemy.from, out enemy.to)) break;
                }

                if (!waveManager.TryGetCellIndex(enemy.to, out int index) || waveManager.IsNavigationBlocked(index))
                {
                    if (enemy.fraction <= 0 || !waveManager.TryGetCellIndex(enemy.from, out int startIndex) ||
                        waveManager.IsNavigationBlocked(startIndex)) break;

                    float back = movement / SegmentLength(enemy);
                    enemy.fraction = Mathf.Max(0, enemy.fraction - back);
                    if (enemy.fraction == 0) enemy.to = enemy.from;
                    break;
                }

                float length = SegmentLength(enemy);
                float step = Mathf.Min(movement, (1 - enemy.fraction) * length);
                enemy.fraction += step / length;
                movement -= step;
                if (enemy.fraction < 0.999999f) break;
                enemy.previousCell=enemy.from;
                enemy.from = enemy.to;
                enemy.fraction = 0;
                enemy.cell = enemy.from;
                if (!manualSandbox && attraction == null && enemy.cell == HexCoordinate.Origin) return true;
            }

            Vector3 a = waveManager.GetSimulationSurface(enemy.from);
            Vector3 b = waveManager.GetSimulationSurface(enemy.to);
            enemy.position = Vector3.Lerp(a, b, enemy.fraction);
            if (Mathf.Abs(enemy.fraction - 0.5f) > 0.00001f &&
                waveManager.TryGetCellAtWorld(enemy.position, out var occupied))
                enemy.cell = occupied.Coordinate;
            return !manualSandbox && attraction == null && enemy.cell == HexCoordinate.Origin;
        }

        private float SegmentLength(MovingEnemy enemy)
        {
            Vector3 a = waveManager.GetSimulationSurface(enemy.from);
            Vector3 b = waveManager.GetSimulationSurface(enemy.to);
            return Mathf.Max(0.001f, new Vector2(b.x - a.x, b.z - a.z).magnitude);
        }

        private bool PickNextCell(HexCoordinate current, out HexCoordinate next)
        {
            return PickRouteCell(distanceField, current, out next);
        }

        private bool PickRouteCell(Dictionary<HexCoordinate, int> routes, HexCoordinate current, out HexCoordinate next)
        {
            next = current;
            if (!routes.TryGetValue(current, out int distance) || distance == 0) return false;
            coordinateBuffer.Clear();
            for (int direction = 0; direction < 6; direction++)
            {
                HexCoordinate neighbor = current.GetNeighbor(direction);
                if (routes.TryGetValue(neighbor, out int adjacentDistance) && adjacentDistance < distance)
                    coordinateBuffer.Add(neighbor);
            }
            if (coordinateBuffer.Count == 0) return false;
            next = coordinateBuffer[random.Next(coordinateBuffer.Count)];
            return true;
        }

        private void LateUpdate()
        {
            if (!usePortalWaves && !manualSandbox) return;
            float blend = Time.timeScale==0 ? 1 : Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            int clustered = 0;
            foreach (var enemy in movingEnemies)
            {
                Vector3 position = Vector3.Lerp(enemy.previousPosition, enemy.position, blend);
                // Keep the centre readable when several health bars share a capture point.
                // Only the renderers spread out. The simulated hit cell and return path stay exact.
                if (vale && enemy.valeMotion.phase == ValePhase.Captured && clustered++ > 0)
                {
                    float angle = 2.39996f * clustered + .85f * (float)simulationClock;
                    position += new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)) *
                        (waveManager.Spacing * Mathf.Min(.38f,.21f*Mathf.Sqrt(clustered)));
                }
                // During an excursion the samples already contain the actual
                // ground heights. Interpolate all axes across the tile edge.
                if (!vale || enemy.valeMotion.phase == ValePhase.March)
                {
                    Vector3 a = waveManager.TryGetSurfacePoint(enemy.from, out var surfaceA) ? surfaceA : enemy.position;
                    Vector3 b = waveManager.TryGetSurfacePoint(enemy.to, out var surfaceB) ? surfaceB : enemy.position;
                    position.y = Mathf.Lerp(a.y, b.y, enemy.fraction);
                }
                position.y += 0.025f;
                enemy.view.position = position;
                if(enemy.bounce!=null && waveManager.TryGetCellIndex(enemy.cell,out int index))
                    enemy.bounce.ObserveWave(waveManager.GetDamageHeight(index),waveManager.World.Velocity(enemy.cell),knockupHeightMultiplier);
            }
        }

        private void HurtMovingEnemies()
        {
            var settings = DamageSettings;
            for (int i = movingEnemies.Count - 1; i >= 0; i--)
            {
                var enemy = movingEnemies[i];
                if (!waveManager.TryGetCellIndex(enemy.cell, out int index)) continue;
                long damage = HexWaveDamage.Evaluate(waveManager.GetDamageHeight(index), settings);
                if (damage <= 0) continue;
                if(manualSandbox)
                {
                    if(enemy.training==null)enemy.training=new HexTrainingTarget {coordinate=enemy.cell};
                    enemy.training.coordinate=enemy.cell;enemy.training.Sample(waveManager.GetDamageHeight(index),settings,simulationClock);
                    while(enemy.training.damageHistory.Count>0&&enemy.training.damageHistory[0].x<simulationClock-10)enemy.training.damageHistory.RemoveAt(0);
                    if(enemy.firstDamageTime<0)enemy.firstDamageTime=simulationClock-settings.interval;
                }
                if (enemy.invincible)
                {
                    if (enemy.training == null) enemy.training = new HexTrainingTarget { coordinate = enemy.cell };
                    if(!manualSandbox)enemy.training.Sample(waveManager.GetDamageHeight(index), settings, simulationClock);
                    if(!manualSandbox)enemy.training.damageHistory.Clear();
                    if(manualSandbox)RefreshSandboxLabel(enemy);
                    else if (enemy.healthText != null) enemy.healthText.text = $"∞  ·  {enemy.training.totalDamage} DMG";
                    continue;
                }
                if (vale && enemy.valeMotion.phase == ValePhase.Returning)
                    ValeReturnDamage += Math.Min(enemy.hp, damage);
                enemy.hp = (int)Math.Max(0, enemy.hp - damage);
                if (eclipse) UpdateEclipseHealth(enemy);
                if (enemy.healthText != null) enemy.healthText.text = $"{enemy.hp} / {enemy.data.maxHealth}";
                if(manualSandbox)RefreshSandboxLabel(enemy);
                if (enemy.hp == 0)
                {
                    if(showcase)Killed++;
                    if (!eclipse) GetComponent<HexEconomyManager>()?.RewardKill(enemy.data, enemy.position);
                    if (!eclipse) GetComponent<HexGameplayAudioController>()?.EnemyDefeated();
                    RemoveEnemy(i);
                }
            }
        }

        private void RemoveEnemy(int index)
        {
            var enemy = movingEnemies[index];
            Destroy(enemy.view.gameObject);
            movingEnemies.RemoveAt(index);
        }

        private bool CanBlockPortalRoute(HexCoordinate cell)
        {
            if (vale) return !ValePaths.Road(cell) && movingEnemies.Count == 0;
            if (grove && GrovePaths.Road(cell)) return false;
            foreach (var portal in portals)
                if (portal == null || portal.Cell == cell) return false;
            foreach (var enemy in movingEnemies)
                if (enemy.cell == cell || enemy.from == cell || enemy.to == cell) return false;
            alternateRoutes.Clear();
            FillDistanceField(alternateRoutes, cell);
            foreach (var portal in portals)
                if (!alternateRoutes.ContainsKey(portal.Cell)) return false;
            foreach (var enemy in movingEnemies)
                if (!alternateRoutes.ContainsKey(enemy.cell) || !alternateRoutes.ContainsKey(enemy.to)) return false;
            return true;
        }
    }
}
