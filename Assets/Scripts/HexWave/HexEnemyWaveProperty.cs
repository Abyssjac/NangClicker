using System;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum HexPortalId { A, B, C }
    public enum Key_HexEnemyWavePP { None, Vanguard, Crossing, Quake, Confluence, LastStand, Scout, Swarm, Heavy, Mixed, Overload }

    [Serializable]
    public struct HexEnemySpawnBatch
    {
        public Key_HexEnemyPP enemy;
        [Min(1)] public int count;
        [Min(0)] public float offsetSeconds;
        [Min(0)] public float spawnSeconds;
    }

    [CreateAssetMenu(fileName = "HexEnemyWavePP_", menuName = "AllProperties/HexEnemyWaveProperty")]
    public sealed class HexEnemyWaveProperty : EnumStringKeyedProperty<Key_HexEnemyWavePP>
    {
        public string displayName;
        public HexPortalId portal;
        public HexEnemySpawnBatch[] batches = Array.Empty<HexEnemySpawnBatch>();
    }
}