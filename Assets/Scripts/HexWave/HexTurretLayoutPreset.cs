using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    [CreateAssetMenu(menuName="Hex Wave/Turret layout preset")]
    public sealed class HexTurretLayoutPreset : ScriptableObject
    {
        public string displayName;
        public HexCoordinate activationCell;
        [Range(0,5)] public int activationRotation;
        public HexCoordinate suggestedPlayerCell;
        public List<HexInitialTurret> entries=new List<HexInitialTurret>();
    }
}
