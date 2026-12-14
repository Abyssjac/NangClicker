using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class HexEnemyManager
    {
        [Header("Portal routing")]
        [SerializeField] private bool enablePathVariation=true;
        [SerializeField,Range(0,1)] private float alternativePathChance=0.5f;
        [SerializeField,Min(0)] private int maxConsecutiveDetours=1;
        [SerializeField] private bool preventImmediateBacktrack=true;
        [SerializeField,Min(0)] private int directApproachDistance=2;
        [SerializeField] private bool preferOpenCells;
        [SerializeField,Min(0)] private float crowdWeight=1;
        [Header("Presentation")]
        [SerializeField,Min(0)] private float knockupHeightMultiplier=1;
        [Header("Manual portal waves without base damage")]
        [SerializeField] private bool showcase;
        public int Killed {get;private set;}
        public int Escaped {get;private set;}
        public int Queued => pendingSpawns.Count-spawnIndex;
        public IReadOnlyList<Key_HexEnemyWavePP> AvailableWaves => waveOrder;
        public string DescribeWave(int index)
        {
            var wave=waveDatabase.GetByEnum(waveOrder[index]);
            int count=0;
            foreach(var batch in wave.batches)count+=batch.count;
            return $"{wave.displayName}   /   {wave.portal}   /   {count}";
        }
        public bool ShowcaseReady=>showcase&&wavesReady&&navigationReady;
        private readonly Dictionary<HexEnemyPortal,List<HexCoordinate>> spawnBags=new Dictionary<HexEnemyPortal,List<HexCoordinate>>();
        private readonly Dictionary<HexEnemyPortal,int> lastRadius=new Dictionary<HexEnemyPortal,int>();
        private int lastWallVersion=-1;
        private readonly Dictionary<HexCoordinate,int> occupancy=new Dictionary<HexCoordinate,int>();
        private readonly List<HexCoordinate> lateral=new List<HexCoordinate>(6);

        public void ConfigureShowcase(HexEnemyPortal[] gates,Key_HexEnemyWavePP[] waves)
        {
            showcase=true;
            manualSandbox=false;
            ConfigurePortalWaves(gates,waves,null);
        }

        public bool QueueWave(int index)
        {
            if(!ShowcaseReady||index<0||index>=waveOrder.Length)return false;
            var wave=waveDatabase.GetByEnum(waveOrder[index]);
            if(spawnIndex>0){pendingSpawns.RemoveRange(0,spawnIndex);spawnIndex=0;}
            Schedule(wave,portalLookup[wave.portal],simulationClock);
            RefreshPortals();
            return true;
        }

        private void RefreshPortals()
        {
            foreach(var p in portals)
            {
                bool active=false;
                for(int i=spawnIndex;i<pendingSpawns.Count;i++)
                    if(pendingSpawns[i].source==p){active=true;break;}
                p.SetHighlighted(active);
            }
        }
        public void ResetShowcase()
        {
            if(!showcase)return;
            for(int i=movingEnemies.Count-1;i>=0;i--)RemoveEnemy(i);
            pendingSpawns.Clear();spawnBags.Clear();spawnIndex=Killed=Escaped=0;
            RefreshPortals();
        }

        // A bag is consumed once per gate. RebuildDistanceField invalidates all bags.
        private bool TrySpawnCell(HexEnemyPortal gate,out HexCoordinate result)
        {
            result=gate.Cell;
            if(!distanceField.ContainsKey(result)||waveManager.World.IsBlocked(result))return false;
            if(lastWallVersion!=waveManager.World.WallVersion)
            {
                spawnBags.Clear();
                lastWallVersion=waveManager.World.WallVersion;
            }
            if(!spawnBags.TryGetValue(gate,out var bag))
                spawnBags.Add(gate,bag=new List<HexCoordinate>());
            if(!lastRadius.TryGetValue(gate,out var radius)||radius!=gate.SpawnRadius)
            {
                bag.Clear();lastRadius[gate]=gate.SpawnRadius;
            }
            if(bag.Count==0)
            {
                var seen=new HashSet<HexCoordinate>{result};
                bag.Add(result);
                int start=0;
                for(int d=0;d<gate.SpawnRadius&&start<bag.Count;d++)
                {
                    int end=bag.Count;
                    for(;start<end;start++)for(int k=0;k<6;k++)
                    {
                        var next=bag[start].GetNeighbor(k);
                        if(next==HexCoordinate.Origin||!seen.Add(next)||!distanceField.ContainsKey(next)||
                           waveManager.World.IsBlocked(next))continue;
                        bag.Add(next);
                    }
                }
            }
            while(bag.Count>0)
            {
                int i=random.Next(bag.Count);
                var next=bag[i];bag[i]=bag[bag.Count-1];bag.RemoveAt(bag.Count-1);
                if(waveManager.World.IsBlocked(next))continue;
                result=next;return true;
            }
            return true; // Gate itself was checked above.
        }

        private void CountOccupants()
        {
            occupancy.Clear();
            foreach(var e in movingEnemies)
            {
                ReserveCell(e.cell);
                if(e.to!=e.cell)ReserveCell(e.to);
            }
        }
        private void ReserveCell(HexCoordinate cell)
        {
            occupancy.TryGetValue(cell,out int n);occupancy[cell]=n+1;
        }
        private float Weight(HexCoordinate cell)=>occupancy.TryGetValue(cell,out int n)?1f/(1+crowdWeight*n):1;
        private bool PickAdvance(MovingEnemy enemy,out HexCoordinate next)
        {
            next=enemy.from;
            if(!distanceField.TryGetValue(next,out int d)||d==0)return false;
            coordinateBuffer.Clear();lateral.Clear();
            bool vary=enablePathVariation&&d>directApproachDistance&&enemy.detours<maxConsecutiveDetours;
            for(int k=0;k<6;k++)
            {
                var c=enemy.from.GetNeighbor(k);
                if(!distanceField.TryGetValue(c,out int dist))continue;
                if(dist<d)coordinateBuffer.Add(c);
                else if(vary&&dist==d&&(!preventImmediateBacktrack||enemy.previousCell!=c))lateral.Add(c);
            }
            if(coordinateBuffer.Count==0)return false;
            if(preventImmediateBacktrack&&coordinateBuffer.Count>1&&enemy.previousCell.HasValue)
                coordinateBuffer.Remove(enemy.previousCell.Value);
            bool detour=lateral.Count>0&&random.NextDouble()<alternativePathChance;
            var candidates=detour?lateral:coordinateBuffer;
            enemy.detours=detour?enemy.detours+1:0;
            if(!preferOpenCells){next=candidates[random.Next(candidates.Count)];return true;}
            float total=0;
            foreach(var c in candidates)total+=Weight(c);
            double roll=random.NextDouble()*total;
            foreach(var c in candidates){next=c;roll-=Weight(c);if(roll<=0)break;}
            return true;
        }

        public void MakeRoomForLayout(HashSet<HexCoordinate> reserved)
        {
            if(!showcase)return;
            foreach(var e in movingEnemies)
            {
                if(!reserved.Contains(e.cell)&&!reserved.Contains(e.from)&&!reserved.Contains(e.to))continue;
                int distance=int.MaxValue;
                var dest=e.cell;
                foreach(var c in distanceField.Keys)
                {
                    if(c==HexCoordinate.Origin||reserved.Contains(c)||c.DistanceTo(e.cell)>=distance)continue;
                    distance=c.DistanceTo(e.cell);dest=c;
                }
                e.from=e.to=e.cell=dest;
                e.position=e.previousPosition=waveManager.GetSimulationSurface(dest);
                e.fraction=0;e.attractionId=0;e.previousCell=null;e.detours=0;
            }
        }
    }
}
