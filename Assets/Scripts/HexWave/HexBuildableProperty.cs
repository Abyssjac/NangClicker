using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum Key_HexBuildablePP { None, AbsorbWall, RelayWall, SpellTower, Amplifier, Redirector, Splitter, Merger, Reservoir, LineCannon, FanCannon, RingCannon }
    public enum HexBuildableKind { AbsorbWall, RelayWall, SpellTower, Turret }

    [CreateAssetMenu(fileName = "HexBuildablePP_", menuName = "AllProperties/HexBuildableProperty")]
    public sealed class HexBuildableProperty : EnumStringKeyedProperty<Key_HexBuildablePP>
    {
        public Key_HexTurretPP turret;
        public string displayName;
        public Sprite icon;
        public HexBuildableKind kind;
        public Color color = Color.white;
        [Min(0.1f)] public float chargeDuration = 4;
        [Min(0.01f)] public float height = 0.8f;
        [Tooltip("Zero keeps this structure until the level restarts.")]
        [Min(0)] public float holdSeconds;
        [Header("Relay Wall")]
        [Tooltip("World neighbor indices before applying the placement rotation. Each exit is opposite its entry.")]
        public int[] inputDirections = { 3, 4 };
        [Range(1, 3)] public float relayGain = 1.5f;
        [Range(1, 6)] public int relayHops = 2;
        [Header("Spell Tower")]
        public Key_HexSpellPP spell;
        [Min(0.1f)] public float fireInterval = 6;
        public HexCoordinate castOffset = new HexCoordinate(1, 0, -1);
    }
}