using System;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum Key_HexTurretPP { None, Amplifier, Redirector, Splitter, Merger, Reservoir, LineCannon, FanCannon, RingCannon }
    public enum HexTurretKind { Amplifier, Redirector, Splitter, Merger, Reservoir, Cannon }

    [CreateAssetMenu(fileName="HexTurretPP_", menuName="AllProperties/HexTurretProperty")]
    public sealed class HexTurretProperty : EnumStringKeyedProperty<Key_HexTurretPP>
    {
        [Header("Identity and ports (local hex directions)")]
        public string displayName;
        public HexTurretKind kind;
        public Color color = Color.cyan;
        public int[] inputs = { 4 };
        public int[] outputs = { 1 };
        public float[] outputWeights = { 1 };
        [Header("Shared availability")]
        [Min(1)] public int uses = 3;
        [Min(0.01f)] public float cooldownSeconds = 5;
        [Header("Wave-front detection")]
        [Tooltip("Equivalent local wave amplitude needed to detect an incoming front. Controlled spell lifts are excluded.")]
        [Min(0.0001f)] public float triggerHeight = 0.008f;
        [Range(0.05f,0.9f)] public float rearmRatio = 0.3f;
        [Min(0.01f)] public float rearmSeconds = 0.08f;
        [Tooltip("Sample the front's local energy peak for this duration before receiving it.")]
        [Min(0.01f)] public float captureSeconds = 0.4f;
        [Header("Output")]
        [Min(0)] public float outputDelay = 0.035f;
        [Tooltip("Energy multiplier. Equivalent impulse/amplitude scales with its square root: 64 means 8x before propagation losses.")]
        [Min(0.01f)] public float energyGain = 1;
        public Key_HexTurretWavePP wave = Key_HexTurretWavePP.Pulse;
        [Header("Merger / Reservoir")]
        [Min(0.01f)] public float mergeWindow = 0.6f;
        [Min(1)] public int collectCount = 3;

        public bool Validate(out string error)
        {
            error = null;
            if(inputs==null || outputs==null || outputWeights==null || inputs.Length==0 ||
                outputs.Length==0 || outputs.Length!=outputWeights.Length) error="Ports and weights are required.";
            else if(uses<1 || collectCount<1 || !Positive(cooldownSeconds) || !Positive(triggerHeight) ||
                !Positive(rearmSeconds) || !Positive(captureSeconds) || !Positive(energyGain) || !Positive(mergeWindow) ||
                !HexSpellProperty.Finite(outputDelay) || outputDelay<0 || !HexSpellProperty.Finite(rearmRatio) || rearmRatio<=0 || rearmRatio>=1)
                error="Invalid timing or gain.";
            if(error!=null)return false;
            var ports=new System.Collections.Generic.HashSet<int>();
            foreach(int d in inputs)if(d<0||d>5||!ports.Add(d)){error="Inputs must be unique hex directions.";return false;}
            ports.Clear();
            float total=0;
            for(int i=0;i<outputs.Length;i++){
                if(outputs[i]<0||outputs[i]>5||!ports.Add(outputs[i])||!Positive(outputWeights[i])){
                    error="Outputs need unique directions and positive weights.";return false;}
                total+=outputWeights[i];
            }
            if(!Positive(total)){error="Invalid output weights.";return false;}
            if(kind==HexTurretKind.Merger&&inputs.Length<2){error="Merger needs two inputs.";return false;}
            return true;
        }
        private static bool Positive(float value)=>HexSpellProperty.Finite(value)&&value>0;
    }
}
