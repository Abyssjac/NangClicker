using System;
using System.Collections.Generic;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum Key_HexTurretWavePP { None, Pulse, Line, Fan, Ring }
    [Serializable] public struct HexTurretSeed
    {
        public HexCoordinate offset;
        [Min(0)] public float delay;
        [Min(0.0001f)] public float energyWeight;
    }

    [CreateAssetMenu(fileName="HexTurretWavePP_", menuName="AllProperties/HexTurretWaveProperty")]
    public sealed class HexTurretWaveProperty : EnumStringKeyedProperty<Key_HexTurretWavePP>
    {
        public List<HexCoordinate> region = new List<HexCoordinate>();
        public List<HexTurretSeed> seeds = new List<HexTurretSeed>();
        [Min(0)] public float edgeDamping = 1;
        [Min(1)] public int absorptionWidth = 1;
        public bool Validate()
        {
            if(region==null||seeds==null||region.Count==0||seeds.Count==0||
                !HexSpellProperty.Finite(edgeDamping)||edgeDamping<0||absorptionWidth<1)return false;
            var unique=new HashSet<HexCoordinate>();
            foreach(var c in region)if(!c.IsValid||!unique.Add(c))return false;
            foreach(var seed in seeds)if(!unique.Contains(seed.offset)||!HexSpellProperty.Finite(seed.energyWeight)||
                seed.energyWeight<=0||!HexSpellProperty.Finite(seed.delay)||seed.delay<0)return false;
            return true;
        }
    }
}
