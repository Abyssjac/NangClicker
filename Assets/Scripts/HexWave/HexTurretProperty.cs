using System;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum Key_HexTurretPP { None, Amplifier, Redirector, Splitter, Merger, Reservoir, LineCannon, FanCannon, RingCannon, Attractor, OmniSplitter, RotaryRouter, WideSplitter }
    public enum HexCannonEffect { Wave, Attraction }
    public enum HexTurretKind { Amplifier, Redirector, Splitter, Merger, Reservoir, Cannon, RotaryRouter }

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
        [Header("Durability (successful outputs before breaking)")]
        [Tooltip("Maximum durability. No automatic recovery; repair with the same buildable type.")]
        [Min(1)] public int uses = 3;
        [HideInInspector, Min(0.01f)] public float cooldownSeconds = 5; // Legacy data; no automatic repair.
        [Header("Wave-front detection")]
        [Tooltip("Equivalent local wave amplitude needed to detect an incoming front. Controlled spell lifts are excluded.")]
        [Min(0.0001f)] public float triggerHeight = 0.008f;
        [Range(0.05f,0.9f)] public float rearmRatio = 0.3f;
        [Min(0.01f)] public float rearmSeconds = 0.08f;
        [Tooltip("Sample the front's local energy peak for this duration before receiving it.")]
        [Min(0.01f)] public float captureSeconds = 0.4f;
        [Header("Output")]
        [Min(0)] public float outputDelay = 0.035f;
        [Tooltip("Transport energy multiplier; Cannon ignores this and uses outputEnergy. Equivalent impulse scales with the square root of this value.")]
        [Min(0.01f)] public float energyGain = 1;
        public Key_HexTurretWavePP wave = Key_HexTurretWavePP.Pulse;
        [Tooltip("For SinglePath output: number of floor cells, counting the outlet's adjacent cell as 1.")]
        [Min(1)] public int propagationLength = 6;
        [Header("Cannon charging (independent of output energy)")]
        [Min(0.0001f)] public float requiredEnergy = 1;
        [Range(0,1)] public float receptionEfficiency = 1;
        [Min(0.0001f)] public float outputEnergy = 100;
        [Tooltip("Minimum time between successful cannon attacks, Charge is capped at Required Energy and cleared on activation.")]
        [Min(0.01f)] public float attackInterval = 0.5f;
        public HexCannonEffect cannonEffect;
        [Header("Attraction cannon")]
        [Min(1)] public int attractionRadius = 4;
        [Min(0.01f)] public float attractionSeconds = 8;
        [Min(0.01f)] public float pullSpeed = 0.45f;
        [Min(0)] public float sinkDepth = 0.65f;
        [Min(0.01f)] public float sinkTransitionSeconds = 0.6f;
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
            if(propagationLength<1 || (kind==HexTurretKind.Cannon&&(!Positive(requiredEnergy)||!Positive(outputEnergy)||
                !Positive(attackInterval)||!HexSpellProperty.Finite(receptionEfficiency)||receptionEfficiency<0||receptionEfficiency>1)))
            {error="Invalid path length or cannon charging settings.";return false;}
            if(cannonEffect==HexCannonEffect.Attraction && (kind!=HexTurretKind.Cannon || attractionRadius<1 || !Positive(attractionSeconds) || !Positive(pullSpeed) || !Positive(sinkTransitionSeconds) || !HexSpellProperty.Finite(sinkDepth) || sinkDepth<0))
            {error="Invalid attraction settings.";return false;}
            if(kind==HexTurretKind.RotaryRouter && (inputs.Length!=5 || outputs.Length!=1 || Array.IndexOf(inputs,outputs[0])>=0))
            {error="Rotary Router needs five inlets and one distinct outlet.";return false;}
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
