using UnityEngine;

namespace NangClicker.HexWave
{
    [DisallowMultipleComponent]
    public sealed class ValeStage : MonoBehaviour
    {
        [Header("Surrounding forest and ruins")]
        public bool EnableEnvironment=true;
        [Range(5,10)] public float ChaseSize=7.2f;
        [Range(4,9)] public int LanceReach=6;
        [Range(.25f,3)] public float Vitality=1;
        [Range(.5f,2)] public float March=1;
        HexTurretWaveProperty line;

        // Never mutate the registered wave asset used by the other scenes.
        internal HexTurretWaveProperty LocalLine(HexTurretWaveProperty template)
        {
            if(line || !template)return line;
            line=Instantiate(template);
            line.name="Rune Vale • Lance";
            line.region.RemoveAll(c=>c.A>=LanceReach);
            line.seeds.RemoveAll(s=>!line.region.Contains(s.offset));
            return line;
        }
        void OnDestroy(){if(line)Destroy(line);}
    }
}