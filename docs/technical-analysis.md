# Why stored water can lose a cooling step

[中文](technical-analysis.zh-CN.md) · [Experiments and data](verification.md)

## Observable sequence

On U60-766861 the tile and its stored items have distinct temperatures. When growing Sleet Wheat consumes water or dirt, PlantElementAbsorbers.Sim200ms decreases PrimaryElement.Mass. Both the units change and the outer mass setter can notify SimTemperatureTransfer.OnDataChanged. For a registered chunk the handler sends the temperature it can currently read together with the new heat capacity via SimMessages.SetElementChunkData.

The returned temperature is a snapshot. The simulation can finish another heat exchange before applying the absolute temperature in the message. Sending the same message twice does not imply two withdrawals. Even one stale absolute value can overwrite a newer result.

| Sync | Requested time | Stored water | Event |
| --- | --- | --- | --- |
| 295 | 0.2 s | 294.455170 K | Mass fell from 4.69333363 to 4.68666697 kg. Both messages sent the old temperature. |
| 296 | 0 s | 294.245331 K | Returned heat transfer was −4.11674213 kJ. |
| 297 | 0 s | 294.455170 K | The temperature reverted. Reported heat transfer was zero. |

[Eight rows of the underlying trace](water-trace.csv). The tile was 262.800995 K at both 296 and 297. The request and the result in a row can refer to different work.

## Why speed matters

Game.SimEveryTick accumulates scaled time in 1/60 s substeps. Every twelve substeps it requests a 0.2 s update. When there is less than one substep available on entry, it requests a zero-duration update. A frame that advances substeps without reaching the twelfth can skip both requests.

A zero-duration request can process messages and refresh the returned data without another ordinary heat-exchange pass. This makes a rollback easy to see. Consecutive positive requests can still start from an older temperature, so visible cooling at 3× alone does not establish correctness.

At a constant 180 FPS the [timing model](../tools/schedule.py) predicts frequent zero-duration requests at 1× and 2× and none at 3×. Variable frame times, pauses and logging change this distribution. Monitor refresh rate alone does not determine the sequence.

## Startup checks in 0.1.2

[Compatibility.cs](../src/HydroBalance/Compatibility.cs) checks the eight patch targets before installing Harmony hooks. It also checks the members used to read and write temperature, the enum constants compiled into the mod and the 64-bit managed layouts used at the simulation boundary. The checked frame prefix ends at byte 328. An appended frame field is allowed, but the 8-byte chunk stride and the 12-byte update message must match. This avoids a build-number lock without claiming support for untested scheduling changes.

## Workaround

[Balance.cs](../src/HydroBalance/Balance.cs) tracks existing water and dirt chunks by simulation handle. It records the last absolute temperature sent during a tracked operation. If water arrives, the game mixes it before consumption. In the next synchronization the mod reads the signed heat Q from the returned chunk and computes

    T_target = T_sent + Q / (M × c)

Here M is the old mass plus inflow before withdrawal in kg, c is specific heat in kJ/(kg·K), and Q is in kJ. This models exchange before mixing, followed by removal at the mixed temperature. Taking some material out at that same temperature reduces its total energy without changing the temperature of what remains.

On a positive step the correction runs before conduit temperature processing and delivery. On a zero step it runs at the end of the synchronization. It uses the regular temperature setter and tracks outstanding corrective messages. It does not change the plant consumption rate or the simulation time step.

The mod discards pending work on invalid results, unexpected batch sizes, depletion, changed handles, mass mismatches and several other invalidation paths. A new unregistered chunk, save/load boundary, simultaneous writes from another mod or an altered engine pipeline can fall outside the model. Repeated positive steps may generate additional writes. CPU cost at large scale remains unmeasured.

## What a game-side fix could investigate

A capacity-only update could preserve the simulation’s current temperature during a withdrawal. Incoming liquid still requires an ordered mixing operation. Both cases need testing with and without intervening zero-duration synchronizations. The evidence here covers Hydroponic Farms. Other storage types have not been established to share the bug.
