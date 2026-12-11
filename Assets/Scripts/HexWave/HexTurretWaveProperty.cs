using System;
using System.Collections.Generic;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum Key_HexTurretWavePP { None, Pulse, Line, Fan, Ring, TransferPath }
    public enum HexTurretWaveShape { Region, SinglePath }
    [Serializable] public struct HexTurretSeed
    {
        public HexCoordinate offset;
        [Min(0)] public float delay;
        [Min(0.0001f)] public float energyWeight;
    }

    [CreateAssetMenu(fileName="HexTurretWavePP_", menuName="AllProperties/HexTurretWaveProperty")]
    public sealed class HexTurretWaveProperty : EnumStringKeyedProperty<Key_HexTurretWavePP>
    {
        public HexTurretWaveShape shape;
        [Header("One-shot directional transport (SinglePath only)")]
        public bool oneShot;
        [Min(0.0001f)] public float maxOutputEnergy = 100;
        [Min(0.0001f)] public float maxPulseHeight = 0.8f;
        [Min(0.01f)] public float secondsPerCell = 0.12f;
        [Min(0.02f)] public float pulseDuration = 0.4f;
        public AnimationCurve heightCurve = new AnimationCurve(new Keyframe(0,0,0,0),new Keyframe(0.5f,1,0,0),new Keyframe(1,0,0,0));
        public bool IsDirected => shape == HexTurretWaveShape.SinglePath && oneShot;
        [Tooltip("Only used by SinglePath. Physical walls override this response. Sideways links do not exist.")]
        public HexSpellEdgeMode pathEndMode = HexSpellEdgeMode.Fixed;
        public List<HexCoordinate> region = new List<HexCoordinate>();
        public List<HexTurretSeed> seeds = new List<HexTurretSeed>();
        [Min(0)] public float edgeDamping = 1;
        [Min(1)] public int absorptionWidth = 1;
        public bool Validate()
        {
            if(!Enum.IsDefined(typeof(HexTurretWaveShape),shape)||
                (shape==HexTurretWaveShape.SinglePath&&pathEndMode!=HexSpellEdgeMode.Fixed&&
                 pathEndMode!=HexSpellEdgeMode.Free&&pathEndMode!=HexSpellEdgeMode.Absorb))return false;
            if(IsDirected && (!Positive(maxOutputEnergy)||!Positive(maxPulseHeight)||!Positive(secondsPerCell)||!Positive(pulseDuration)||
                heightCurve==null||heightCurve.length<2||!HexSpellProperty.Finite(heightCurve.Evaluate(0))||!HexSpellProperty.Finite(heightCurve.Evaluate(1))||
                Mathf.Abs(heightCurve.Evaluate(0))>0.0001f||Mathf.Abs(heightCurve.Evaluate(1))>0.0001f))return false;
            if(region==null||seeds==null||region.Count==0||seeds.Count==0||
                !HexSpellProperty.Finite(edgeDamping)||edgeDamping<0||absorptionWidth<1)return false;
            if(IsDirected)for(int i=0;i<=32;i++)if(!HexSpellProperty.Finite(heightCurve.Evaluate(i/32f)))return false;
            var unique=new HashSet<HexCoordinate>();
            foreach(var c in region)if(!c.IsValid||!unique.Add(c))return false;
            foreach(var seed in seeds)if(!unique.Contains(seed.offset)||
                (shape==HexTurretWaveShape.SinglePath&&seed.offset!=HexCoordinate.Origin)||!HexSpellProperty.Finite(seed.energyWeight)||
                seed.energyWeight<=0||!HexSpellProperty.Finite(seed.delay)||seed.delay<0)return false;
            return true;
        }

        private static bool Positive(float x) => HexSpellProperty.Finite(x) && x > 0;

        /// <summary>The shared geometry query for emitted physics and range overlays. Origin is outlet cell 1.</summary>
        public List<HexCoordinate> ResolveCells(HexWaveWorld world,HexCoordinate origin,int direction,int length=6,
            HexCoordinate? additionalWall=null)
        {
            var result=new List<HexCoordinate>();
            if(world==null)return result;
            bool Blocked(HexCoordinate cell)=>world.IsBlocked(cell)||(additionalWall.HasValue&&additionalWall.Value==cell);
            if(shape==HexTurretWaveShape.SinglePath)
            {
                var axis=HexCoordinate.GetNeighborDirection(1).Rotate(direction);
                var cell=origin;
                for(int i=0;i<length;i++,cell+=axis){if(Blocked(cell))break;result.Add(cell);}
                return result;
            }
            var allowed=new HashSet<HexCoordinate>();
            foreach(var offset in region)allowed.Add(origin+offset.Rotate(direction));
            var visited=new HashSet<HexCoordinate>{origin};var queue=new Queue<HexCoordinate>();queue.Enqueue(origin);
            while(queue.Count>0)
            {
                var cell=queue.Dequeue();if(!allowed.Contains(cell)||Blocked(cell))continue;
                result.Add(cell);
                for(int d=0;d<6;d++){var next=cell.GetNeighbor(d);if(allowed.Contains(next)&&visited.Add(next))queue.Enqueue(next);}
            }
            result.Sort();return result;
        }
    }
}
