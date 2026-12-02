using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    [CreateAssetMenu(fileName = "HexCastAudioDB_", menuName = "AllPropertyDatabases/HexCastAudioDatabase")]
    public sealed class HexCastAudioDatabase : EnumStringKeyedDatabase<HexCastAudioProperty, Key_HexCastAudioPP> { }
}
