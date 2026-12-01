using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    [CreateAssetMenu(fileName = "HexEnemyWaveDB_", menuName = "AllPropertyDatabases/HexEnemyWaveDatabase")]
    public sealed class HexEnemyWaveDatabase : EnumStringKeyedDatabase<HexEnemyWaveProperty, Key_HexEnemyWavePP> { }
}