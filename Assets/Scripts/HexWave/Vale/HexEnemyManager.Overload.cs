using UnityEngine;
using static NangClicker.HexWave.Key_HexEnemyPP;

namespace NangClicker.HexWave
{
    public sealed partial class HexEnemyManager
    {
        // Only the fourth F8 formation opts in. Campaign, Continue and the
        // original three endless layouts keep the normal eighth-wave curve.
        private bool overload;
        private Assault overloadPattern;
        private int overloadNumber;
        public void EnableOverload(bool value) => overload = vale && value;

        // Independent of Vale's campaign balance. Set before forecasting a wave.
        public float OverloadHealthScale { get; set; } = 1.65f;
        public float OverloadBossScale { get; set; } = 1f;
        public float OverloadSpeedScale { get; set; } = 1f;

        public int OverloadPeak { get; private set; }
        public float OverloadDeepest { get; private set; }
        public float OverloadBossDeepest { get; private set; }

        void ResetOverloadMetrics()
        {
            OverloadPeak = 0;
            OverloadDeepest = OverloadBossDeepest = 0;
        }

        static float OverloadScale(float value) =>
            HexSpellProperty.Finite(value) ? Mathf.Clamp(value, .01f, 10f) : 1f;

        // Use one gate per class, including the Codices. Both HUD and spawner
        // read these four packs, with no truncation or ambiguous gate labels.
        Assault OverloadPattern(int number)
        {
            if (overloadPattern != null && overloadNumber == number) return overloadPattern;
            int tier = Mathf.Max(0, number - 9);
            int density = Mathf.Min(6, tier);
            int bosses = 3 + Mathf.Min(3, tier / 2);
            int gate = tier % 3;
            var slimeGate = (HexPortalId)gate;
            var rushGate = (HexPortalId)((gate+1)%3);
            var tomeGate = (HexPortalId)((gate+2)%3);
            overloadNumber = number;
            overloadPattern = new Assault("Overload", $"All gates   /   {bosses} Codices at {rushGate}", 1f,
                new Pack(slimeGate, Moss, 43 + 2*density, 0, 33.6f / (42 + 2*density)),
                new Pack(rushGate, Swift, 48 + 2*density, 0, 33.84f / (47 + 2*density)),
                new Pack(tomeGate, Granite, 33 + density, 0, 33.6f / (32 + density)),
                new Pack(rushGate, Granite, bosses, 4.2f, 22.4f / (bosses-1), true));
            return overloadPattern;
        }

        int OverloadHealth(int number, Key_HexEnemyPP type, bool boss)
        {
            int tier = Mathf.Max(0, number - 9);
            float health = boss ? 740f : type == Granite ? 490f : type == Swift ? 195f : 355f;
            health *= OverloadScale(OverloadHealthScale) * (1f + .12f * tier);
            if (boss) health *= OverloadScale(OverloadBossScale);
            return Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(1000000f, health)));
        }

        float OverloadSpeed(int number)
        {
            int tier = Mathf.Max(0, number - 9);
            return OverloadScale(OverloadSpeedScale) * (1f + Mathf.Min(.25f, .025f * tier));
        }
    }
}