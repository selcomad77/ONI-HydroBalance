using System;
using System.IO;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace HydroTrace
{
    public sealed class Entry : KMod.UserMod2
    {
        public override void OnLoad(Harmony h)
        {
            base.OnLoad(h);
            Debug.Log("[HydroTrace] ready");
        }
    }

    [HarmonyPatch]
    internal static class Trace
    {
        static Storage farm;
        static KSelectable selection;
        static StreamWriter file;
        static int seq, sync, tick, cell, rows;
        static float dt;
        static bool absorbing, failed;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(float x) => x.ToString("G9", Inv);
        static void Close()
        {
            farm = null;
            var w = file;
            file = null;
            if (w != null)
                w.Dispose();
        }
        static void Fail(Exception e)
        {
            failed = true;
            try
            {
                Close();
            }
            catch { }
            Debug.LogWarning("[HydroTrace] disabled: " + e);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Game), "SimEveryTick")]
        static void Select()
        {
            if (failed)
                return;
            try
            {
                var next = SelectTool.Instance == null ? null : SelectTool.Instance.selected;
                if (ReferenceEquals(next, selection) && (file == null || farm != null))
                    return;
                Close();
                selection = next;
                if (next == null || next.GetComponent<KPrefabID>()?.PrefabTag.Name != HydroponicFarmConfig.ID)
                    return;
                farm = next.GetComponent<Storage>();
                if (farm == null)
                    return;
                cell = Grid.PosToCell(farm);
                var dir = Path.Combine(Application.persistentDataPath, "HydroTrace");
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", Inv) + "-" + cell + ".csv");
                file = new StreamWriter(path, false);
                file.WriteLine("seq,frame,time_s,speed,scale,real_dt,sync,tick,dt,event,absorbing,cell,item,element,handle,kg,shc,internal_K,returned_K,deltaKJ,cell_K,processed,msg_K,msg_C,in_kg,in_K");
                seq = sync = tick = rows = 0;
                Debug.Log("[HydroTrace] " + path);
            }
            catch (Exception e) { Fail(e); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Game), "OnDestroy")]
        static void Stop()
        {
            try
            {
                Close();
                selection = null;
            }
            catch (Exception e) { Fail(e); }
        }

        static void Row(string action, PrimaryElement p = null, string raw = ",,,", string msg = ",", string input = ",")
        {
            if (file == null)
                return;
            var clock = GameClock.Instance;
            var speed = SpeedControlScreen.Instance;
            string item = p == null ? ",,,,," : string.Join(",", p.GetInstanceID().ToString(), p.ElementID.ToString(),
                (p.sttOptimizationHook == null ? -1 : p.sttOptimizationHook.SimHandle).ToString(),
                F(p.Mass), F(p.Element.specificHeatCapacity), F(p.InternalTemperature));
            file.WriteLine(string.Join(",", (++seq).ToString(), Time.frameCount.ToString(),
                clock == null ? "" : clock.GetTimeAsDouble().ToString("G17", Inv),
                speed == null ? "" : speed.GetSpeed().ToString(), F(Time.timeScale), F(Time.unscaledDeltaTime),
                sync.ToString(), tick.ToString(), F(dt), action, absorbing ? "1" : "0", cell.ToString(), item, raw, msg, input));
            if (++rows % 256 == 0)
                file.Flush();
            if (rows >= 250000)
                Close();
        }

        static bool Wanted(PrimaryElement p) => p != null && (p.ElementID == SimHashes.Water || p.ElementID == SimHashes.Dirt);
        static bool Tracked(PrimaryElement p) => farm != null && Wanted(p) && farm.items.Contains(p.gameObject);

        [HarmonyPrefix, HarmonyPatch(typeof(Game), "UnsafeSim200ms")]
        static void Begin(float __0)
        {
            if (file == null)
                return;
            try
            {
                dt = __0;
                sync++;
                if (dt > 0)
                    tick++;
                Row("begin");
            }
            catch (Exception e) { Fail(e); }
        }
        [HarmonyPostfix, HarmonyPatch(typeof(Game), "UnsafeSim200ms")]
        static void End()
        {
            if (file == null)
                return;
            try
            {
                Row("end");
                dt = -1;
            }
            catch (Exception e) { Fail(e); }
        }

        // Read only the freshly returned buffer, never retain the pointer across syncs.
        [HarmonyPostfix, HarmonyPatch(typeof(Sim), "HandleMessage")]
        static unsafe void Returned(SimMessageHashes __0, IntPtr __result)
        {
            if (file == null || __0 != SimMessageHashes.PrepareGameData || __result == IntPtr.Zero)
                return;
            try
            {
                var g = (Sim.GameDataUpdate*)__result.ToPointer();
                string tail = "," + (Grid.IsValidCell(cell) && g->temperature != null ? F(g->temperature[cell]) : "") + "," + g->numFramesProcessed;
                Row("ready", raw: "," + tail);
                foreach (var go in farm.items)
                {
                    if (go == null)
                        continue;
                    var p = go.GetComponent<PrimaryElement>();
                    if (!Wanted(p) || p.sttOptimizationHook == null)
                        continue;
                    int h = p.sttOptimizationHook.SimHandle, i = Sim.GetHandleIndex(h);
                    if (!Sim.IsValidHandle(h) || g->elementChunkInfos == null || i < 0 || i >= g->numElementChunkInfos)
                        continue;
                    var c = g->elementChunkInfos[i];
                    Row("return", p, F(c.temperature) + "," + F(c.deltaKJ) + tail);
                }
            }
            catch (Exception e) { Fail(e); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(PlantElementAbsorbers), "Sim200ms")]
        static void Before()
        {
            absorbing = true;
            if (file != null)
                try
                {
                    Row("absorb.begin");
                }
                catch (Exception e) { Fail(e); }
        }
        [HarmonyPostfix, HarmonyPatch(typeof(PlantElementAbsorbers), "Sim200ms")]
        static void After()
        {
            absorbing = false;
            if (file != null)
                try
                {
                    Row("absorb.end");
                }
                catch (Exception e) { Fail(e); }
        }
        [HarmonyPrefix, HarmonyPatch(typeof(Storage), "AddLiquid")]
        static void Inflow(Storage __instance, SimHashes __0, float __1, float __2)
        {
            if (file == null || !ReferenceEquals(__instance, farm) || __0 != SimHashes.Water)
                return;
            try
            {
                Row("in", farm.FindPrimaryElement(__0), input: F(__1) + "," + F(__2));
            }
            catch (Exception e) { Fail(e); }
        }
        [HarmonyPrefix, HarmonyPatch(typeof(PrimaryElement), "SetMass")]
        static void Mass(PrimaryElement __instance)
        {
            if (file == null)
                return;
            try
            {
                if (Tracked(__instance))
                    Row("mass.before", __instance);
            }
            catch (Exception e) { Fail(e); }
        }
        [HarmonyPrefix, HarmonyPatch(typeof(SimTemperatureTransfer), "OnDataChanged")]
        static void Change(PrimaryElement __0)
        {
            if (file == null)
                return;
            try
            {
                if (Tracked(__0))
                    Row("changed", __0);
            }
            catch (Exception e) { Fail(e); }
        }
        [HarmonyPrefix, HarmonyPatch(typeof(SimTemperatureTransfer), "OnSetTemperature")]
        static void Set(PrimaryElement __0, float __1)
        {
            if (file == null)
                return;
            try
            {
                if (Tracked(__0))
                    Row("set", __0, msg: F(__1) + ",");
            }
            catch (Exception e) { Fail(e); }
        }
        [HarmonyPrefix, HarmonyPatch(typeof(SimMessages), "SetElementChunkData")]
        static void Send(int __0, float __1, float __2)
        {
            if (file == null || !Sim.IsValidHandle(__0))
                return;
            try
            {
                foreach (var go in farm.items)
                {
                    if (go == null)
                        continue;
                    var p = go.GetComponent<PrimaryElement>();
                    if (Wanted(p) && p.sttOptimizationHook != null && p.sttOptimizationHook.SimHandle == __0)
                    {
                        Row("send", p, msg: F(__1) + "," + F(__2));
                        break;
                    }
                }
            }
            catch (Exception e) { Fail(e); }
        }
    }
}
