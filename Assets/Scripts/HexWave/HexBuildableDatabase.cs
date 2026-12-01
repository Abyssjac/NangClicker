using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    [CreateAssetMenu(fileName = "HexBuildableDB_", menuName = "AllPropertyDatabases/HexBuildableDatabase")]
    public sealed class HexBuildableDatabase : EnumStringKeyedDatabase<HexBuildableProperty, Key_HexBuildablePP> { }
}