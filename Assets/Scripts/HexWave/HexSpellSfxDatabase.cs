using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    [CreateAssetMenu(fileName = "HexSpellSfxDB_", menuName = "AllPropertyDatabases/HexSpellSfxDatabase")]
    public sealed class HexSpellSfxDatabase : EnumStringKeyedDatabase<HexSpellSfxProperty, Key_HexSpellSfxPP> { }
}
