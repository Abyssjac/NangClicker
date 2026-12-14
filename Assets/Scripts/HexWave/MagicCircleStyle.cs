using System;
using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    [Serializable]
    public sealed class MagicCircleLayer
    {
        public Sprite sprite;
        [Tooltip("Center of the visible rune in normalized texture coordinates (bottom left origin).")]
        public Vector2 artworkCenter=new Vector2(0.5f,0.5f);
        [Range(0.01f,1)] public float artworkWidth=1;
        [Tooltip("X/Z and height in tile units, relative to the circle's center.")]
        public Vector3 localPosition;
        [Min(0)] public float scale = 1;
        public float initialAngle;
        public bool faceCastDirection;
        public float degreesPerSecond;
        [Range(0, 1)] public float appearAt;
        [Tooltip("Zero uses the full charge. Otherwise this layer completes by the selected charge progress.")]
        [Range(0, 1)] public float completeAt;
        [Min(0)] public float riseFrom;
        [Range(0.01f, 1)] public float buildScale = 1;
        [ColorUsage(false, true)] public Color tint = Color.white;
        public Gradient colorOverCharge = new Gradient();
        public AnimationCurve opacityOverCharge = AnimationCurve.EaseInOut(0, 0, 0.3f, 1);
        public AnimationCurve emissionOverCharge = AnimationCurve.Linear(0, 0.75f, 1, 3);
        [Range(0, 1)] public float readyPulse;
    }

    [CreateAssetMenu(menuName = "Hex Wave/Magic Circle Style", fileName = "MagicCircleStyle")]
    public sealed class MagicCircleStyle : ScriptableObject
    {
        public Material material;
        public ParticleSystem chargeParticles;
        public List<MagicCircleLayer> layers = new List<MagicCircleLayer>();
        [Min(0)] public float readyPulseHz = 1.5f;
        [Min(0)] public float releaseFlash = 1.5f;
        [Min(0)] public float releaseSeconds = 0.28f;
        [Min(0)] public float cancelSeconds = 0.16f;
    }
}
