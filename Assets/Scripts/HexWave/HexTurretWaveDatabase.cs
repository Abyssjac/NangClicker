using JackyUtility;
using UnityEngine;
namespace NangClicker.HexWave
{
    [CreateAssetMenu(fileName="HexTurretWaveDB_",menuName="AllPropertyDatabases/HexTurretWaveDatabase")]
    public sealed class HexTurretWaveDatabase : EnumStringKeyedDatabase<HexTurretWaveProperty, Key_HexTurretWavePP> { }
}
