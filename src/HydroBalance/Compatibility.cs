using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;

namespace HydroBalance
{
    public sealed class Entry : KMod.UserMod2
    {
        public override void OnLoad(Harmony h)
        {
            try
            {
                Compatibility.Validate();
            }
            catch (Exception error)
            {
                Debug.LogWarning("[HydroBalance] Incompatible game interface, patches skipped. " + error.Message);
                return;
            }

            try
            {
                base.OnLoad(h);
            }
            catch (Exception error)
            {
                // A failed PatchAll may already have installed some of the hooks.
                Debug.LogWarning("[HydroBalance] Patch installation failed. " + error.Message);
                if (!string.IsNullOrEmpty(h.Id))
                    h.UnpatchAll(h.Id);
                return;
            }
            Debug.Log("[HydroBalance] experimental 0.1.2 ready");
        }
    }

    // Run only at load. This validates the managed view of the ABI, not native timing.
    internal static class Compatibility
    {
        const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        static void Require(bool condition, string member)
        {
            if (!condition)
                throw new InvalidOperationException("Unexpected signature or layout for " + member);
        }

        static void Method(Type type, string name, bool isStatic, Type result, params Type[] args)
        {
            // Harmony resolves our patches by name. Reject extra overloads too.
            var m = type.GetMethod(name, Declared);
            string key = type.Name + "." + name;
            Require(m != null && m.IsStatic == isStatic && m.ReturnType == result &&
                !m.ContainsGenericParameters && m.GetMethodBody() != null, key);
            var parameters = m.GetParameters();
            Require(parameters.Length == args.Length, key);
            for (int i = 0; i < args.Length; ++i)
                Require(parameters[i].ParameterType == args[i], key + " argument " + i);
        }

        static void Field(Type type, string name, Type expected, int offset = -1)
        {
            var f = type.GetField(name, Declared);
            Require(f != null && f.IsPublic && !f.IsStatic && f.FieldType == expected &&
                (offset < 0 || Marshal.OffsetOf(type, name).ToInt64() == offset), type.Name + "." + name);
        }

        static void Property(Type type, string name, Type expected, bool write = false, bool isStatic = false)
        {
            var p = type.GetProperty(name, Declared);
            Require(p != null && p.PropertyType == expected && p.GetGetMethod() != null &&
                p.GetGetMethod().IsStatic == isStatic && p.GetIndexParameters().Length == 0 &&
                (!write || p.GetSetMethod() != null), type.Name + "." + name);
        }

        static void Layout(Type type, int size)
        {
            Require(type.IsValueType && type.IsLayoutSequential && type.StructLayoutAttribute.Pack == 4 &&
                Marshal.SizeOf(type) == size, type.FullName);
        }

        static void Constant(Type type, string name, int expected)
        {
            var f = type.GetField(name, Declared);
            Require(f != null && f.IsLiteral && Convert.ToInt32(f.GetRawConstantValue()) == expected,
                type.Name + "." + name);
        }

        internal static void Validate()
        {
            Require(IntPtr.Size == 8, "64-bit simulation");
            Method(typeof(Storage), "AddLiquid", false, typeof(PrimaryElement), typeof(SimHashes),
                typeof(float), typeof(float), typeof(byte), typeof(int), typeof(bool), typeof(bool));
            Method(typeof(PlantElementAbsorbers), "Sim200ms", false, typeof(void), typeof(float));
            Method(typeof(PrimaryElement), "SetMass", false, typeof(void), typeof(float));
            Method(typeof(SimMessages), "SetElementChunkData", true, typeof(void),
                typeof(int), typeof(float), typeof(float));
            Method(typeof(Game), "UnsafeSim200ms", false, typeof(void), typeof(float));
            Method(typeof(Sim), "HandleMessage", true, typeof(IntPtr),
                typeof(SimMessageHashes), typeof(int), typeof(byte[]));
            Method(typeof(ConduitTemperatureManager), "Sim200ms", false, typeof(void), typeof(float));
            Method(typeof(Game), "OnDestroy", false, typeof(void));

            Method(typeof(Storage), "FindPrimaryElement", false, typeof(PrimaryElement), typeof(SimHashes));
            Method(typeof(Sim), "IsValidHandle", true, typeof(bool), typeof(int));
            Method(typeof(Sim), "GetHandleIndex", true, typeof(int), typeof(int));
            Field(typeof(Storage), "items", typeof(List<GameObject>));
            Field(typeof(Game), "conduitTemperatureManager", typeof(ConduitTemperatureManager));
            Field(typeof(PrimaryElement), "ElementID", typeof(SimHashes));
            Field(typeof(PrimaryElement), "sttOptimizationHook", typeof(SimTemperatureTransfer));
            Field(typeof(SimTemperatureTransfer), "deltaKJ", typeof(float));
            Field(typeof(Element), "specificHeatCapacity", typeof(float));
            Property(typeof(Game), "Instance", typeof(Game), isStatic: true);
            Property(typeof(PrimaryElement), "Mass", typeof(float));
            Property(typeof(PrimaryElement), "Temperature", typeof(float), write: true);
            Property(typeof(PrimaryElement), "Element", typeof(Element));
            Property(typeof(Pickupable), "storage", typeof(Storage));
            Property(typeof(SimTemperatureTransfer), "SimHandle", typeof(int));

            // Enum literals are inlined in the compiled mod.
            Constant(typeof(SimMessageHashes), "PrepareGameData", (int)SimMessageHashes.PrepareGameData);
            Constant(typeof(SimHashes), "Water", (int)SimHashes.Water);
            Constant(typeof(SimHashes), "Dirt", (int)SimHashes.Dirt);

            var frame = typeof(Sim.GameDataUpdate);
            var chunk = typeof(Sim.ElementChunkInfo);
            // Only the accessed prefix matters for this single frame pointer.
            // Unrelated fields appended to the end of the frame are harmless.
            Require(frame.IsLayoutSequential && frame.StructLayoutAttribute.Pack == 4 &&
                Marshal.SizeOf(frame) >= 328, frame.FullName);
            Field(frame, "numFramesProcessed", typeof(int), 0);
            Field(frame, "numElementChunkInfos", typeof(int), 316);
            Field(frame, "elementChunkInfos", chunk.MakePointerType(), 320);
            Layout(chunk, 8);
            Field(chunk, "temperature", typeof(float), 0);
            Field(chunk, "deltaKJ", typeof(float), 4);
            var message = typeof(SimMessages).GetNestedType("SetElementChunkDataMessage",
                BindingFlags.Public | BindingFlags.NonPublic);
            Require(message != null, "SimMessages.SetElementChunkDataMessage");
            Layout(message, 12);
            Field(message, "handle", typeof(int), 0);
            Field(message, "temperature", typeof(float), 4);
            Field(message, "heatCapacity", typeof(float), 8);
        }
    }
}
