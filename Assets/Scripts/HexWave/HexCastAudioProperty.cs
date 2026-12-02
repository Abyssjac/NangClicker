using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum Key_HexCastAudioPP { None, Default }

    [CreateAssetMenu(fileName = "HexCastAudioPP_", menuName = "AllProperties/HexCastAudioProperty")]
    public sealed class HexCastAudioProperty : EnumStringKeyedProperty<Key_HexCastAudioPP>
    {
        public Key_HexSpellSfxPP chargeLoop = Key_HexSpellSfxPP.ChargeLoop;
        public Key_HexSpellSfxPP ready = Key_HexSpellSfxPP.Ready;
        public Key_HexSpellSfxPP release = Key_HexSpellSfxPP.Release;
        public Key_HexSpellSfxPP cancel = Key_HexSpellSfxPP.Cancel;
        [Min(0)] public float loopFadeSeconds = 0.14f;
    }
}
