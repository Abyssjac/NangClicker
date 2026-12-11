using System.Collections.Generic;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public readonly struct HexSandboxEnemySnapshot
    {
        public readonly Key_HexEnemyPP Type;
        public readonly HexCoordinate Cell;
        public readonly Vector3 Position;
        public readonly bool CanMove, Invincible;
        public readonly int Health;
        public readonly long Damage;
        public HexSandboxEnemySnapshot(Key_HexEnemyPP type, HexCoordinate cell, Vector3 position, bool canMove, bool invincible, int health, long damage)
        { Type=type;Cell=cell;Position=position;CanMove=canMove;Invincible=invincible;Health=health;Damage=damage; }
    }

    public sealed partial class HexEnemyManager
    {
        [Header("Manual sandbox (no portals or goal)")]
        [SerializeField] private bool manualSandbox;
        [SerializeField, Min(1)] private int sandboxRoamRadius=3;
        public bool IsManualSandbox => manualSandbox;
        public int SandboxEnemyCount => manualSandbox ? movingEnemies.Count : 0;

        public bool CanSpawnSandboxEnemy(HexCoordinate cell) => manualSandbox && EnsureWaveManager() &&
            waveManager.World!=null && waveManager.TryGetCellIndex(cell,out int index) &&
            !waveManager.IsNavigationBlocked(index) && !waveManager.World.IsBlocked(cell);

        public bool SpawnSandboxEnemy(Key_HexEnemyPP key,HexCoordinate cell,bool canMove,bool invincible)
        {
            if(!CanSpawnSandboxEnemy(cell)||PropertyDatabaseManager.Instance==null)return false;
            if(enemyDatabase==null)enemyDatabase=PropertyDatabaseManager.Instance.GetDatabase<HexEnemyDatabase>();
            var data=enemyDatabase!=null?enemyDatabase.GetByEnum(key):null;
            if(data==null||data.sprite==null||data.maxHealth<1||!HexSpellProperty.Finite(data.moveSpeed)||data.moveSpeed<=0)return false;
            var enemy=CreateMovingEnemy(data,cell,canMove,invincible);
            enemy.training=new HexTrainingTarget {coordinate=cell};
            RefreshSandboxLabel(enemy);
            return true;
        }

        public IReadOnlyList<HexSandboxEnemySnapshot> GetSandboxEnemies()
        {
            var result=new List<HexSandboxEnemySnapshot>();
            if(manualSandbox)foreach(var enemy in movingEnemies)result.Add(new HexSandboxEnemySnapshot(enemy.data.EnumKey,enemy.cell,
                enemy.position,enemy.canMove,enemy.invincible,enemy.hp,enemy.training?.totalDamage??0));
            return result;
        }
        public void ClearSandboxEnemies()
        {
            if(!manualSandbox)return;
            for(int i=movingEnemies.Count-1;i>=0;i--)RemoveEnemy(i);
        }
        public void ResetSandboxDamage()
        {
            if(!manualSandbox)return;
            foreach(var enemy in movingEnemies){enemy.training?.ResetStats();enemy.firstDamageTime=-1;RefreshSandboxLabel(enemy);}
        }
        public bool IsSandboxCellOccupied(HexCoordinate cell)
        {
            if(!manualSandbox)return false;
            foreach(var enemy in movingEnemies)if(enemy.cell==cell||enemy.from==cell||enemy.to==cell)return true;
            return false;
        }

        private void TickSandboxEnemies(float dt)
        {
            simulationClock+=dt;
            if(simulationClock+1e-6>=nextHurtTime){HurtMovingEnemies();nextHurtTime=simulationClock+enemyHurtStep;}
            foreach(var enemy in movingEnemies)
            {
                enemy.previousPosition=enemy.position;
                AdvanceEnemy(enemy,dt); // Manual mode has no arrival/death condition at 000.
                RefreshSandboxLabel(enemy);
            }
        }

        private void RefreshSandboxLabel(MovingEnemy enemy)
        {
            if(!manualSandbox||enemy.healthText==null)return;
            string hp=enemy.invincible?"∞":$"{enemy.hp}/{enemy.data.maxHealth}";
            var stats=enemy.training;
            double elapsed=enemy.firstDamageTime<0?0:System.Math.Max(0.001,simulationClock-enemy.firstDamageTime);
            double dps=elapsed>0?(stats?.totalDamage??0)/elapsed:0;
            enemy.healthText.fontSize=2.6f;
            enemy.healthText.rectTransform.sizeDelta=new Vector2(3.2f,0.75f);
            enemy.healthText.text=$"{hp} HP · {stats?.totalDamage??0} DMG\n<size=75%>MAX {stats?.highestHit??0} · {dps:0.0} DPS</size>";
        }

        private void EnsureSandboxRoutes(MovingEnemy enemy)
        {
            if(!enemy.canMove||waveManager.World.Attraction.Select(enemy.cell,enemy.attractionId)!=null)return;
            int version=waveManager.World.WallVersion;
            if(enemy.routeVersion==version&&enemy.routes.ContainsKey(enemy.from)&&
                (enemy.from!=enemy.to||enemy.routes[enemy.from]>0))return;
            // Pick a reachable goal near the original spawn. If pulled away, use a real path back.
            var reachable=new Dictionary<HexCoordinate,int>();
            FillSandboxRoutes(reachable,enemy.from);
            var candidates=new List<HexCoordinate>();
            foreach(var cell in reachable.Keys)
                if(cell!=enemy.from&&cell.DistanceTo(enemy.home)<=sandboxRoamRadius)candidates.Add(cell);
            if(candidates.Count==0)foreach(var cell in reachable.Keys)if(cell!=enemy.from)candidates.Add(cell);
            enemy.routes.Clear();
            if(candidates.Count>0)FillSandboxRoutes(enemy.routes,candidates[random.Next(candidates.Count)]);
            enemy.routeVersion=version;
        }

        private void FillSandboxRoutes(Dictionary<HexCoordinate,int> routes,HexCoordinate goal)
        {
            if(waveManager.World.IsBlocked(goal))return;
            var queue=new Queue<HexCoordinate>();routes[goal]=0;queue.Enqueue(goal);
            while(queue.Count>0)
            {
                var current=queue.Dequeue();
                for(int i=0;i<6;i++)
                {
                    var next=current.GetNeighbor(i);
                    if(routes.ContainsKey(next)||waveManager.World.IsBlocked(next))continue;
                    routes[next]=routes[current]+1;queue.Enqueue(next);
                }
            }
        }
    }
}
