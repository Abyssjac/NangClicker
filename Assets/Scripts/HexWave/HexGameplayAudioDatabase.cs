using JackyUtility;
using UnityEngine;
namespace NangClicker.HexWave
{
    [CreateAssetMenu(fileName="HexGameplayAudioDB_", menuName="AllPropertyDatabases/HexGameplayAudioDatabase")]
    public sealed class HexGameplayAudioDatabase : EnumStringKeyedDatabase<HexGameplayAudioProperty, Key_HexGameplayAudioPP> { }
}
