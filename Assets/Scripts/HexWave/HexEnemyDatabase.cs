using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    [CreateAssetMenu(fileName = "HexEnemyDB_", menuName = "AllPropertyDatabases/HexEnemyDatabase")]
    public sealed class HexEnemyDatabase : EnumStringKeyedDatabase<HexEnemyProperty, Key_HexEnemyPP> { }
}