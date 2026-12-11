using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum Key_HexEconomyPP { None, Main }

    [CreateAssetMenu(fileName="HexEconomyPP_", menuName="AllProperties/HexEconomyProperty")]
    public sealed class HexEconomyProperty : EnumStringKeyedProperty<Key_HexEconomyPP>
    {
        [Min(0)] public int initialCurrency = 60;
        public Key_HexBuildablePP[] initiallyUnlocked = { Key_HexBuildablePP.LineCannon };
    }
}
