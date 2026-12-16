# Verification on U60-766861

[中文](verification.zh-CN.md) · [Mechanism](technical-analysis.md) · [Baseline counts](baseline.csv) · [Follow-up data](verification.csv)

The in-game observations below were collected with HydroBalance 0.1.1 or without it. Version 0.1.2 was tested against the installed 766861 assemblies and offline replays. No later game build has been verified.

## Reproduction and controls

The issue reproduced with all mods disabled on Windows, Steam, 180 Hz display. A Thermo Aquatuner cooled aluminum radiant pipes and metal tiles near Sleet Wheat. With irrigation disconnected and drained, stored water mass fell while its temperature barely changed at 1× or 2×. Warm irrigation could raise it. At 3× it cooled visibly.

* A fixed water transfer between two reservoirs through an Aquatuner ended at the same temperature at each speed. Timing was only estimated visually.
* Removing the crop or stopping growth by changing dirt availability, gas pressure or temperature separately restored visible cooling at all speeds.
* Disabling Moono and using irrigation pipes made of Insulation did not eliminate the problem.

## Instrumented baseline

HydroTrace and Debug Buttons were loaded without HydroBalance. For each stable chunk, a window covers three consecutive synchronizations at the same speed, beginning with a positive request. A reversal requires a send, nonzero heat reported on the next return, a temperature difference above 0.00005 K and a third return exactly matching the sent value. These are overlapping observations, not independent trials.

| Water event | 1× then zero | 2× then zero | 3× then positive |
| --- | ---: | ---: | ---: |
| Disconnected, consumption | 125/125 | 208/208 | 0/92 |
| Connected, inflow | 111/111 | 41/41 | 0/172 |
| Connected, consumption without inflow | 446/446 | 160/160 | 0/687 |

One disconnected 3× window followed by a zero step also reverted. In 28 connected 2× windows without delivery or consumption, the third return retained the second temperature. In baseline.csv, cell 129846 is connected and 129863 disconnected. The next field describes the second request. The model_ok column counts predictions within 0.0005 K of the third return, starting from the last sent temperature or, if absent, the second return, then adding the third reported heat divided by the second heat capacity.

## Tests with both mods

Three captures contained 9,836 synchronizations and 696 positive steps. Median sampled frame time while running was about 5.55 ms. For each synchronization the final temperature is the last outgoing temperature, falling back to the raw return when there is no write.

| Capture | Irrigation | Steps | Water °C | Raw reversals → still reverted after writes |
| --- | --- | ---: | --- | ---: |
| 191813 | Connected | 63 | 41.303 → 32.180 | 63 → 0 |
| 191834 | Connected | 388 | 31.631 → 15.335 | 253 → 0 |
| 191955 | Disconnected | 245 | 3.409 → −7.692 | 156 → 0 |

Water and dirt each had 472 raw reversals followed by successful corrections. Follow-up windows can cross speed transitions. All 90 brief water temperature increases above 0.00005 K coincided with inflow at about 95°C. The last three positive steps after returning to 1× in the second run gained 0.04349 K overall.

The [audit](../tools/verify_live.py) checks mass before and after delivery and withdrawal. For each material 9,833 adjacent pairs were compared. The largest absolute mass residual was 4.7 × 10⁻⁹ kg for water and zero for dirt. Temperature residuals peaked at 0.0000268 K and 0.0000158 K respectively. The audit uses the same returned heat as the workaround. It cannot independently establish whole-system energy conservation, upstream supply, or equal cooling rates from identical starting states.

## Replay and limitations

The four numeric .rle fixtures contain a repeat count followed by requested seconds, initial kg, specific heat, returned K, next returned kJ, inflow kg, inflow K, withdrawn kg and next kg. They omit identifiers and full logs. A fixed heat sequence tests accounting only. Its final temperature is not a prediction. The four synthetic cases vary the number of zero steps over 300 positive steps with a temperature-dependent heat flow. The spread between final temperatures fell from 18.575 K to 0.0672 K. The replay checks absolute final energy residual ≤0.1 kJ and mass error ≤0.00001 kg using mock interfaces.

In a regular colony the Aquatuner previously reached about 98% uptime at 2× and about 31% at 3×. After the workaround the water stayed near 9°C even at 1×, with no obvious change during speed switches. This was visual. Post-fix uptime, large-colony performance, long-term behavior and interactions with other mods have not been benchmarked.
