using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace NangClicker.HexWave.Editor
{
    public static class HexEconomyVerification
    {
        private static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Hidden).Invoke(target, args);
        private static HexCoordinate C(int a, int b) => HexCoordinate.FromAxial(a, b);

        [MenuItem("Tools/Hex Wave/Verify Economy And Attraction")]
        public static void RunMenu() => Debug.Log(Run());
        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run outside Play Mode.");
            int checks = 0;
            Action<bool, string> check = (ok, message) => { if (!ok) throw new InvalidOperationException(message); checks++; };
            var wallet = new HexWallet(60, new[] { Key_HexBuildablePP.LineCannon });
            check(wallet.IsUnlocked(Key_HexBuildablePP.LineCannon) && !wallet.IsUnlocked(Key_HexBuildablePP.Amplifier), "Only Line Cannon starts unlocked.");
            var reservation = wallet.Reserve(25);
            check(wallet.Balance == 60 && wallet.Available == 35, "Chant reserves without deducting balance.");
            check(wallet.Reserve(36) == null, "Reserved money cannot fund another transaction.");
            check(wallet.TryUnlock(Key_HexBuildablePP.Amplifier, 30) && wallet.Balance == 30 && wallet.Available == 5, "Unlock spends only unreserved balance.");
            check(!wallet.TryUnlock(Key_HexBuildablePP.Amplifier, 30), "Unlock cannot be charged twice.");
            reservation.Dispose(); reservation.Dispose();
            check(wallet.Balance == 30 && wallet.Available == 30, "Cancelled chant refunds its reservation once.");
            reservation = wallet.Reserve(25);
            check(reservation.Commit() && !reservation.Commit() && wallet.Balance == 5 && wallet.Available == 5, "Successful commit deducts once.");
            wallet.Infinite = true;
            check(!wallet.IsUnlocked(Key_HexBuildablePP.Attractor), "Infinite funds do not unlock everything.");
            check(wallet.TryUnlock(Key_HexBuildablePP.Attractor, 1000) && wallet.Balance == 5, "Infinite unlock is free but explicit.");
            reservation = wallet.Reserve(1000); wallet.Infinite = false;
            check(reservation.Commit() && wallet.Balance == 5, "Infinite reservation remains free after cheat toggle.");
            reservation = wallet.Reserve(5); wallet.Infinite = true;
            check(reservation.Commit() && wallet.Balance == 0, "Previously funded reservation stays funded after toggle.");
            wallet.Infinite = false; wallet.Grant(12); wallet.Grant(-10);
            check(wallet.Balance == 12 && !wallet.CanAfford(-1), "Rewards ignore negatives and invalid prices cannot create money.");
            wallet.Grant(long.MaxValue); wallet.Grant(1);
            check(wallet.Balance == long.MaxValue, "Currency cannot overflow.");

            string root = "Assets/A_Systems/HexTurretSystem/AllSOs/";
            var data = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<HexTurretProperty>(root + "HexTurretSOs/HexTurretPP_Attractor.asset"));
            var shapes = AssetDatabase.LoadAssetAtPath<HexTurretWaveDatabase>(root + "HexTurretWaveSOs/HexTurretWaveDB_main.asset");
            var building = AssetDatabase.LoadAssetAtPath<HexBuildableProperty>("Assets/A_Systems/HexBuildableSystem/AllSOs/HexBuildableSOs/HexBuildablePP_Attractor.asset");
            var settings = new HexWaveSettings { mass = 1, kOrigin = 20, kNeighbor = 35, cOrigin = 1.8f, cNeighbor = 0.6f,
                sleepHeight = 0.0005f, sleepVelocity = 0.0005f, sleepSteps = 12, minimumSubsteps = 1 };
            try
            {
                data.uses = 1; data.attractionSeconds = 1; data.sinkTransitionSeconds = 0.2f;
                Func<HexWaveWorld> create = () => new HexWaveWorld(c => c.DistanceTo(C(0, 0)) <= 12, null, HexSpellSceneSetup.ResolveProfile, null, k => data, shapes.GetByEnum);
                var world = create(); var control = create();
                check((bool)Call(world, "PlaceStructure", C(0, 0), building, 0), "Attractor placement.");
                Call(control, "PlaceStructure", C(0, 0), building, 0);
                world.Turrets.TryGet(C(0, 0), out var state);
                Call(world.Turrets, "Receive", state, 0, 10000d, 1f, settings);
                check(state.StoredEnergy == data.requiredEnergy, "Attractor uses capped Cannon charging.");
                world.Step(0.01f); world.Step(0.05f); world.Step(0.4f); control.Step(0.46f);
                check(state.EffectActive && state.UsesLeft == 0 && !state.IsBroken, "Final activation finishes before breaking.");
                check(!world.Turrets.Repair(state), "An ongoing final activation cannot be repaired early.");
                check(state.StoredEnergy == 0 && state.OutputCount == 1, "One activation empties storage and consumes one durability.");
                check(world.Attraction.Height(C(1, 0)) < 0 && !world.IsBlocked(C(1, 0)), "Funnel sinks open floor without blocking navigation.");
                check(world.Height(C(1, 0)) == 0 && world.Velocity(C(1, 0)) == 0 && world.DamageHeight(C(1, 0)) == 0 && world.Casts.Count == 0,
                    "Sink cannot create oscillator energy, damage or a wave.");
                var field = world.Attraction.Select(C(2, 0), 0);
                check(field != null && field.Routes[C(1, 0)] == 0 && !field.Routes.ContainsKey(C(0, 0)), "Enemies gather at reachable neighbors, not inside blocked tower.");
                Call(world, "TryEmitTurretWave", C(-2, 0), 0, 4d, 1f, shapes.GetByEnum(Key_HexTurretWavePP.Pulse), settings, 6);
                Call(control, "TryEmitTurretWave", C(-2, 0), 0, 4d, 1f, shapes.GetByEnum(Key_HexTurretWavePP.Pulse), settings, 6);
                world.Step(0.1f); control.Step(0.1f);
                foreach (var cell in field.Routes.Keys)
                {
                    check(Mathf.Abs(world.Height(cell) - control.Height(cell)) < 0.00001f, "Sink must leave ordinary wave propagation unchanged.");
                    check(Mathf.Abs(world.DamageHeight(cell) - control.DamageHeight(cell)) < 0.00001f, "Only physical waves contribute damage on sunk cells.");
                }
                world.ClearWaves(); world.Step(1.1f);
                check(state.IsBroken && !state.EffectActive && world.Attraction.Height(C(1, 0)) == 0, "Timed funnel restores and becomes broken.");
                check(world.Casts.Count == 0 && world.DamageHeight(C(1, 0)) == 0, "Restoring a sink cannot inject a wave.");
                check(world.Turrets.Repair(state) && state.StoredEnergy == 0 && state.UsesLeft == 1, "Attractor repair starts empty.");
                world.Step(1); check(state.OutputCount == 1, "Repair cannot start a free activation.");
                Call(world.Turrets, "Receive", state, 0, 10000d, 1f, settings);
                world.Step(0.01f); world.Step(0.05f); world.Step(0.3f);
                world.LowerTerrain(C(0, 0)); world.Step(0.3f);
                check(world.Attraction.Select(C(2, 0), 0) == null && world.Attraction.Height(C(1, 0)) == 0, "Demolition stops pull and restores sink.");

                var blocked = new HexWaveWorld(c => c.A != 1, null, HexSpellSceneSetup.ResolveProfile);
                var region = HexAttractionWorld.ResolveRegion(blocked, C(0, 0), 4);
                check(!region.ContainsKey(C(2, 0)) && region.ContainsKey(C(-2, 0)), "Attraction cannot cross a wall barrier.");
                foreach (var cell in region.Keys) check(cell.DistanceTo(C(0, 0)) <= 4 && !blocked.IsBlocked(cell), "Region respects radius and walls.");

                world = create();
                Call(world, "PlaceStructure", C(0, 0), building, 0); Call(world, "PlaceStructure", C(2, 0), building, 0);
                world.Turrets.TryGet(C(0, 0), out state); world.Turrets.TryGet(C(2, 0), out var second);
                Call(world.Attraction, "Activate", state); Call(world.Attraction, "Activate", second); world.Step(0.4f);
                float singleDepth = -data.sinkDepth * (1 - 1f / (data.attractionRadius + 1));
                check(Mathf.Abs(world.Attraction.Height(C(1, 0)) - singleDepth) < 0.00001f, "Overlapping sinks choose deepest, never sum.");
                var chosen = world.Attraction.Select(C(1, 0), 0);
                check(world.Attraction.Select(C(2, -1), chosen.Id).Id == chosen.Id, "Attraction owner remains stable while eligible.");
                world.Reset(); check(world.Attraction.Fields.Count == 0 && world.Attraction.Height(C(1, 0)) == 0, "Reset clears every attraction and offset.");
            }
            finally { UnityEngine.Object.DestroyImmediate(data); }
            return $"Economy/attraction verification passed: {checks} checks; reservations, unlocks, cheat toggles, overflow, timed activation, navigation, wave/damage isolation, repair, overlap and demolition.";
        }
    }
}
