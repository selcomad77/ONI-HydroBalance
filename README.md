# ONI-HydroBalance

[简体中文](README.zh-CN.md) · [Technical analysis](docs/technical-analysis.md) · [Experiments](docs/verification.md)

Two independent mods for **Oxygen Not Included**. Tested on Windows, U60-766861. In a growing Sleet Wheat farm, stored water could stop cooling at 1× and 2×, then cool visibly at 3×. The same water sometimes lost a temperature change one synchronization after the simulation reported it.

| Mod | Purpose | When to enable |
| --- | --- | --- |
| [HydroBalance 0.1.2](src/HydroBalance/Balance.cs) | Reconciles delayed heat exchange for water and dirt in Hydroponic Farms | Experimental workaround on a copy of a save |
| [HydroTrace 0.1.0](src/HydroTrace/Trace.cs) | Logs a selected farm’s mass, temperature, heat transfer and message order | Short diagnostic runs only |

[Subscribe on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3857382229) · [Report a problem](https://github.com/selcomad77/ONI-HydroBalance/issues)

**HydroBalance is experimental.** Build 766861 is the minimum. Later builds can load if the required methods, fields and simulation layouts pass startup checks. A failed check skips patching and logs the reason in Player.log. These checks cannot detect every change in simulation timing or an official fix. If behavior changes after an update, disable the mod and report the game build, active mods and reproduction steps. Do not enable both a Workshop and a local copy.

**HydroTrace is separate and optional.** It reads native data through unsafe pointers and has no upper build guard. Use it only on the tested build. This is an independent community project.

## Build and install

Use PowerShell 7.2+ and a .NET SDK with Roslyn (tested with SDK 11). Find the game’s local installation in Steam. The build reads your own managed assemblies, including Harmony, and writes to dist. No game files are distributed.

~~~powershell
./build.ps1 -Managed 'C:\path\to\OxygenNotIncluded\OxygenNotIncluded_Data\Managed'
~~~

Alternatively set ONI_MANAGED to that directory. Copy the desired folder from dist into the following location under your Windows Documents folder. Each mod folder should directly contain its DLL, mod.yaml and mod_info.yaml.

~~~text
Klei/OxygenNotIncluded/mods/local/
  HydroBalance/
  HydroTrace/
~~~

Enable the desired mod in the game and restart. Check Player.log for the mod name and ready message. For normal testing enable only HydroBalance. To stop using a mod, disable it and restart. Keep an untouched save for comparison. Disabling the mod cannot reverse changes already saved in the colony.

## Reproduce and inspect

1. Grow Sleet Wheat in a cooled Hydroponic Farm. Fill it with warmer water, disconnect irrigation and drain the inlet while the plant keeps growing.
2. With HydroTrace alone, select the **farm tile** and switch between 1×, 2× and 3×. Record equal simulation intervals. Deselect to close the CSV. Reload the same initial save and repeat with both mods. Repeat with irrigation connected.
3. Find the CSV under %USERPROFILE%/AppData/LocalLow/Klei/Oxygen Not Included/HydroTrace. Files stop at 250,000 rows. Logging adds overhead. Avoid using it for performance comparisons.

~~~powershell
python tools/analyze.py path/to/trace.csv
python tools/verify_live.py path/to/trace.csv
~~~

The first command summarizes raw returns. A raw reversal can still appear with the workaround. The second checks the temperature after writes and creates verification.csv in the current directory. Run it from a writable directory without that filename. It expects a continuous capture of one stable water and one stable dirt chunk with one frame processed per sync. See [measurement limits](docs/verification.md).

After building, run the compatibility tests in a fresh PowerShell process with the same Managed path. They load the compiled guard against the installed game assemblies and exercise nine mismatches.

~~~powershell
./tests/compatibility.ps1 -Managed 'C:\path\to\OxygenNotIncluded\OxygenNotIncluded_Data\Managed'
~~~

## Offline tests

Python 3.10+ with the standard library and PowerShell 7 are sufficient. Run from the project root in a fresh shell.

~~~powershell
python tests/test_trace.py
python tests/fixtures.py
./tests/replay.ps1
python tools/schedule.py
~~~

The replay runs the correction logic against stand-ins for game APIs. It checks mass and local energy accounting. In-game validation remains necessary for Harmony hooks, native scheduling, performance and whole-colony effects.

[Changes](CHANGELOG.md) · [MIT license](LICENSE) for the original project code and documentation. Oxygen Not Included and its assets belong to their respective owners.
