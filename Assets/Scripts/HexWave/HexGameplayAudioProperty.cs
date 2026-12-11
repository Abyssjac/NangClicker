using JackyUtility;
using UnityEngine;
namespace NangClicker.HexWave
{
    public enum Key_HexGameplayAudioPP { None, Default }
    [CreateAssetMenu(fileName="HexGameplayAudioPP_", menuName="AllProperties/HexGameplayAudioProperty")]
    public sealed class HexGameplayAudioProperty : EnumStringKeyedProperty<Key_HexGameplayAudioPP>
    {
        public Key_HexSpellSfxPP walking = Key_HexSpellSfxPP.Walking;
        public Key_HexSpellSfxPP coinCollected = Key_HexSpellSfxPP.CoinCollected;
        public Key_HexSpellSfxPP enemyDefeated = Key_HexSpellSfxPP.EnemyDefeated;
        public Key_HexSpellSfxPP buildComplete = Key_HexSpellSfxPP.BuildComplete;
    }
}
