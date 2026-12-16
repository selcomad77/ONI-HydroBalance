using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace HydroBalance
{
    public sealed class Entry : KMod.UserMod2
    {
        public override void OnLoad(Harmony h)
        {
            // A compile-time reference to the const would silently defeat the build check.
            var field = typeof(KleiVersion).GetField("ChangeList");
            if (field == null || !field.IsLiteral || Convert.ToUInt32(field.GetRawConstantValue()) != 766861u)
            {
                Debug.LogWarning("[HydroBalance] unsupported build, patches skipped");
                return;
            }
            base.OnLoad(h);
            Debug.Log("[HydroBalance] experimental 0.1.1 ready");
        }
    }

    [HarmonyPatch]
    internal static class Balance
    {
        struct Pending
        {
            public PrimaryElement p;
            public Storage farm;
            public float mixedMass, finalMass, sent;
        }
        static Dictionary<int, Pending> pending = new Dictionary<int, Pending>();
        static Dictionary<int, Pending> batch = new Dictionary<int, Pending>();
        static bool absorbing, positive, valid, resolved;
        static int input = -1, count;
        static long corrections;

        static bool Farm(Storage s) =>
            s != null && s.GetComponent<KPrefabID>()?.PrefabTag.Name == HydroponicFarmConfig.ID;

        // Start before AddLiquid / plant consumption. Withdrawal at the mixed
        // temperature does not change T, so the divisor is the pre-withdrawal mass.
        static int Track(PrimaryElement p, Storage s, float add)
        {
            if (p == null || p.Mass <= 0 || p.sttOptimizationHook == null || !Farm(s))
                return -1;
            int h = p.sttOptimizationHook.SimHandle;
            if (!Sim.IsValidHandle(h))
                return -1;
            Pending op;
            if (!pending.TryGetValue(h, out op))
                op = new Pending { p = p, farm = s, mixedMass = p.Mass };
            op.mixedMass += add;
            pending[h] = op;
            return h;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Storage), "AddLiquid")]
        static void Mix(Storage __instance, SimHashes __0, float __1, out int __state)
        {
            __state = input;
            input = -1;
            if (positive && resolved && __0 == SimHashes.Water && __1 > 0 && Farm(__instance))
                input = Track(__instance.FindPrimaryElement(__0), __instance, __1);
        }
        [HarmonyPostfix, HarmonyPatch(typeof(Storage), "AddLiquid")]
        static void Mixed(int __state)
        {
            input = __state;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(PlantElementAbsorbers), "Sim200ms")]
        static void Enter()
        {
            absorbing = true;
        }
        [HarmonyPostfix, HarmonyPatch(typeof(PlantElementAbsorbers), "Sim200ms")]
        static void Leave()
        {
            absorbing = false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(PrimaryElement), "SetMass")]
        static void Consume(PrimaryElement __instance, float __0)
        {
            if (!absorbing || !positive || !resolved || __0 >= __instance.Mass)
                return;
            if (__instance.ElementID != SimHashes.Water && __instance.ElementID != SimHashes.Dirt)
                return;
            var pick = __instance.GetComponent<Pickupable>();
            if (pick != null)
                Track(__instance, pick.storage, 0);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(SimMessages), "SetElementChunkData")]
        static void Message(int __0, float __1, float __2)
        {
            Pending op;
            if (pending.Count == 0 || !pending.TryGetValue(__0, out op))
                return;
            // Unrelated explicit writes, disabled chunks and depletion take precedence.
            if ((!absorbing && input != __0) || __2 <= 0 || op.p == null || op.p.Mass <= 0)
            {
                pending.Remove(__0);
                return;
            }
            op.finalMass = op.p.Mass;
            op.sent = __1;
            pending[__0] = op;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Game), "UnsafeSim200ms")]
        static void Begin(float __0)
        {
            positive = __0 > 0;
            valid = resolved = absorbing = false;
            input = -1;
        }
        [HarmonyPostfix, HarmonyPatch(typeof(Sim), "HandleMessage")]
        static unsafe void Prepared(SimMessageHashes __0, IntPtr __result)
        {
            if (__0 != SimMessageHashes.PrepareGameData)
                return;
            var g = (Sim.GameDataUpdate*)__result.ToPointer();
            valid = g != null && g->numFramesProcessed == 1 && g->elementChunkInfos != null;
            count = valid ? g->numElementChunkInfos : 0;
        }

        // Game.StepTheSim has installed the new pointers by this point.
        // Run before this step's liquid delivery and withdrawal.
        [HarmonyPrefix, HarmonyPatch(typeof(ConduitTemperatureManager), "Sim200ms")]
        static void BeforeFlow(ConduitTemperatureManager __instance)
        {
            if (positive && !resolved && ReferenceEquals(Game.Instance.conduitTemperatureManager, __instance))
                Resolve();
        }
        [HarmonyPostfix, HarmonyPatch(typeof(Game), "UnsafeSim200ms")]
        static void Finish()
        {
            if (!positive)
                Resolve();
            else if (!resolved)
                pending.Clear();
            positive = resolved = valid = false;
        }

        internal static float Correct(float sent, float q, float mass, float shc)
        {
            return (float)(sent + (double)q / (mass * (double)shc));
        }

        static void Resolve()
        {
            resolved = true;
            if (!valid)
            {
                pending.Clear();
                return;
            }
            if (pending.Count == 0)
                return;
            var t = batch;
            batch = pending;
            pending = t;
            foreach (var pair in batch)
            {
                int h = pair.Key;
                var op = pair.Value;
                var p = op.p;
                if (p == null || op.farm == null || op.finalMass <= 0 || p.Mass != op.finalMass ||
                    op.mixedMass <= 0 || op.sent <= 0 || !op.farm.items.Contains(p.gameObject) ||
                    p.sttOptimizationHook == null || !p.sttOptimizationHook.isActiveAndEnabled ||
                    p.sttOptimizationHook.SimHandle != h || Sim.GetHandleIndex(h) >= count)
                    continue;
                // The getter refreshes deltaKJ from the just-returned native buffer.
                float raw = p.Temperature;
                float q = p.sttOptimizationHook.deltaKJ;
                float desired = Correct(op.sent, q, op.mixedMass, p.Element.specificHeatCapacity);
                if (!(desired > 0 && desired < 10000) || (desired == raw && desired == op.sent))
                    continue;
                // Use the game's normal setter. The previous absolute message is
                // still in flight even when raw already equals desired.
                p.Temperature = desired;
                if (++corrections == 1)
                    Debug.Log("[HydroBalance] first reconciliation " + p.ElementID);
                if (positive || desired != op.sent)
                {
                    op.sent = desired;
                    op.mixedMass = p.Mass;
                    pending[h] = op;
                }
            }
            batch.Clear();
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Game), "OnDestroy")]
        static void Reset()
        {
            pending.Clear();
            batch.Clear();
            input = -1;
            positive = valid = resolved = absorbing = false;
            corrections = 0;
        }
    }
}
