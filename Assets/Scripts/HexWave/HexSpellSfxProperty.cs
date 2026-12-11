using Abyss.Audio;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum Key_HexSpellSfxPP { None, ChargeLoop, Ready, Release, Cancel, Walking, CoinCollected, EnemyDefeated, BuildComplete }

    [CreateAssetMenu(fileName = "HexSpellSfxPP_", menuName = "AllProperties/HexSpellSfxProperty")]
    public sealed class HexSpellSfxProperty : EnumStringKeyedProperty<Key_HexSpellSfxPP>
    {
        public SfxCue cue;
    }
}
