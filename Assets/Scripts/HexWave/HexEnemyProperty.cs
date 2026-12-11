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
        [Tooltip("Visible alpha height / image height, authored when replacing padded art.")]
        [Range(0.01f,1)] public float visibleHeightFraction = 1;
        [Header("Visual wave bounce (does not affect damage or movement)")]
        public bool bounceEnabled = true;
        [Min(0.001f)] public float bounceThreshold = 0.08f;
        [Min(0.05f)] public float bounceInterval = 0.45f;
        [Min(0)] public float bounceHeightGain = 1.8f;
        [Min(0.18f)] public float bounceMaxHeight = 2.8f;
        [Min(0.1f)] public float bounceGravity = 12;
        [Min(1)] public int baseDamage = 1;
        [Min(0)] public int currencyReward = 5;
    }
}