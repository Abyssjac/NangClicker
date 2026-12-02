using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum Key_HexEnemyPP { None, Swift, Moss, Granite, Training }

    [CreateAssetMenu(fileName = "HexEnemyPP_", menuName = "AllProperties/HexEnemyProperty")]
    public sealed class HexEnemyProperty : EnumStringKeyedProperty<Key_HexEnemyPP>
    {
        public bool infiniteHealth;
        public string displayName;
        public Sprite sprite;
        [Min(1)] public int maxHealth = 10;
        [Min(0.01f)] public float moveSpeed = 1.4f;
        [Min(0.1f)] public float visualSize = 0.75f;
        [Min(1)] public int baseDamage = 1;
    }
}