# Changelog

## v0.1.2 – Experimental

* Replaced the exact build lock with preflight checks for method signatures, fields, properties, enum values and simulation layouts on 64-bit runtimes. Minimum build remains 766861.
* A mismatch skips Harmony installation and logs a warning. A later build can still change behavior without changing these interfaces.
* Heat reconciliation and HydroTrace are unchanged. The in-game results in docs describe the 0.1.1 tests.

## v0.1.1 – Experimental

* HydroBalance 0.1.1 reconciles delayed water and dirt heat exchange in Hydroponic Farms on U60-766861.
* HydroTrace 0.1.0 records selected farms independently. It is optional.
* Includes local build scripts, eight offline replay cases and measurements from Windows sandbox tests.
* Open questions include performance in large colonies, updates to the simulation interface and stability across chunk replacement or save reload.
