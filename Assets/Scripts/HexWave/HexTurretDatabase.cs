using JackyUtility;
using UnityEngine;
namespace NangClicker.HexWave
{
    [CreateAssetMenu(fileName="HexTurretDB_",menuName="AllPropertyDatabases/HexTurretDatabase")]
    public sealed class HexTurretDatabase : EnumStringKeyedDatabase<HexTurretProperty, Key_HexTurretPP> { }
}
