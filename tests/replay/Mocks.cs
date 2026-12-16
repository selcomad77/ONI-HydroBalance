// Stand-ins for the game APIs. Only compiled by test-balance.ps1.
namespace HarmonyLib
{
    class HarmonyPatch : Attribute
    {
        public HarmonyPatch()
        {
        }
        public HarmonyPatch(Type t, string m)
        {
        }
    }
    class HarmonyPrefix : Attribute
    {
    }
    class HarmonyPostfix : Attribute
    {
    }
    public class Harmony
    {
    }
}
namespace UnityEngine
{
    static class Debug
    {
        public static void Log(string s)
        {
        }
        public static void LogWarning(string s)
        {
        }
    }
}
namespace KMod
{
    public class UserMod2
    {
        public virtual void OnLoad(Harmony h)
        {
        }
    }
}
class KleiVersion
{
    public const uint ChangeList = 766861;
}
class HydroponicFarmConfig
{
    public const string ID = "HydroponicFarm";
}
class KPrefabID
{
    public KPrefabID PrefabTag => this; public string Name => HydroponicFarmConfig.ID;
}
class Storage
{
    public List<object> items = new List<object>();
    public PrimaryElement p;
    public T GetComponent<T>() where T : new() => new T();
    public PrimaryElement FindPrimaryElement(SimHashes e) => p;
}
enum SimHashes
{
    Water, Dirt
}
enum SimMessageHashes
{
    PrepareGameData
}
class Sim
{
    public unsafe struct GameDataUpdate
    {
        public int numFramesProcessed, numElementChunkInfos; public float* elementChunkInfos;
    }
    public static bool IsValidHandle(int h) => h >= 0;
    public static int GetHandleIndex(int h) => h;
}
class Pickupable
{
    public Storage storage;
}
class PlantElementAbsorbers
{
}
class ConduitTemperatureManager
{
}
class SimMessages
{
}
class Game
{
    public static Game Instance = new Game();
    public ConduitTemperatureManager conduitTemperatureManager = new ConduitTemperatureManager();
}
class PrimaryElement
{
    public int SimHandle = 1;
    public bool isActiveAndEnabled = true;
    public float deltaKJ, Mass, specificHeatCapacity, raw;
    public object gameObject => this;
    public PrimaryElement sttOptimizationHook => this;
    public PrimaryElement Element => this;
    public SimHashes ElementID;
    public Pickupable pick = new Pickupable();
    public T GetComponent<T>() where T : class => pick as T;
    public float? sent;
    public float Temperature
    {
        get => raw; set
        {
            raw = value;
            Send();
        }
    }
    public void Send()
    {
        sent = raw;
        HydroBalance.Balance.Message(1, raw, Mass * specificHeatCapacity);
    }
}
namespace HydroBalance
{
    internal static partial class Balance
    {
        internal static unsafe string Test(string path, bool patch)
        {
            Reset();
            var p = new PrimaryElement { ElementID = System.IO.Path.GetFileName(path).Contains("Dirt") ? SimHashes.Dirt : SimHashes.Water };
            var s = new Storage { p = p };
            p.pick.storage = s;
            s.items.Add(p);
            float native = 0, q = 0;
            double expected = 0, maxMass = 0;
            int steps = 0;
            float dummy = 0;
            var g = new Sim.GameDataUpdate { numFramesProcessed = 1, numElementChunkInfos = 2, elementChunkInfos = &dummy };
            var lines = new List<string>(System.IO.File.ReadAllLines(path));
            for (int j = 0; j < 4; j++)
                lines.Add("0 0 0 0 0 0 0 0 0");
            for (int i = 0; i < lines.Count; i++)
            {
                var a = Array.ConvertAll(lines[i].Split(' '), v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
                if (i == 0)
                {
                    native = a[3];
                    p.Mass = a[1];
                    p.specificHeatCapacity = a[2];
                    expected = native;
                }
                float cap = p.Mass * p.specificHeatCapacity;
                p.raw = native;
                p.deltaKJ = q;
                if (p.sent.HasValue)
                    native = p.sent.Value;
                p.sent = null;
                q = a[4];
                if (a[0] > 0 && !System.IO.Path.GetFileName(path).StartsWith("cut") && !System.IO.Path.GetFileName(path).StartsWith("pipe"))
                    q = 0.125f * (265 - native);
                native += q / cap;
                if (patch)
                {
                    Begin(a[0]);
                    Prepared(SimMessageHashes.PrepareGameData, (IntPtr)(&g));
                    if (a[0] > 0)
                        BeforeFlow(Game.Instance.conduitTemperatureManager);
                }
                if (a[0] > 0)
                    steps++;
                double pre = p.Mass;
                if (a[5] > 0)
                {
                    int state = 0;
                    if (patch)
                        Mix(s, SimHashes.Water, a[5], out state);
                    float mixed = (p.raw * p.Mass + a[5] * a[6]) / (p.Mass + a[5]);
                    p.Mass += a[5];
                    p.Send();
                    p.Send();
                    p.Temperature = mixed;
                    if (patch)
                        Mixed(state);
                }
                if (a[7] > 0)
                {
                    if (patch)
                    {
                        Enter();
                        Consume(p, p.Mass - a[7]);
                    }
                    p.Mass -= a[7];
                    p.Send();
                    p.Send();
                    if (patch)
                        Leave();
                }
                if (patch)
                    Finish();
                if (i < lines.Count - 4)
                    maxMass = Math.Max(maxMass, Math.Abs(p.Mass - a[8]));

                expected = (expected * pre + q / p.specificHeatCapacity + (double)a[5] * a[6]) / (pre + a[5]);
            }
            double err = (native - expected) * p.Mass * p.specificHeatCapacity;
            if (patch && (Math.Abs(err) > 0.1 || maxMass > 0.00001 || corrections == 0))
                throw new Exception(path + " error " + err + " mass " + maxMass);
            return $"{System.IO.Path.GetFileName(path)} patch={patch} steps={steps} final_K={native:F6} reference_K={expected:F6} residual_kJ={err:F6} max_mass_kg={maxMass:G5} corrections={corrections}";
        }
    }
    public static class Replay
    {
        public static string Run(string path, bool patch) => Balance.Test(path, patch);
    }
}
