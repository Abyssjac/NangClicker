using JackyUtility;
using UnityEngine;
namespace NangClicker.HexWave
{
    [CreateAssetMenu(fileName="HexEconomyDB_", menuName="AllPropertyDatabases/HexEconomyDatabase")]
    public sealed class HexEconomyDatabase : EnumStringKeyedDatabase<HexEconomyProperty, Key_HexEconomyPP> { }
}
