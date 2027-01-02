# pluginslop

FFXIV plugins. Paste this into `/xlsettings` > Experimental > Custom Plugin Repositories:

```
https://raw.githubusercontent.com/cawkman10/pluginslop/main/repo.json
```

Hit the +, save, then grab them from `/xlplugins`.

- **Go Home** (`/gohome`): hides people visiting from other worlds. **Under 0.01 ms a frame**, even with 99 of them around.
- **Selfie NoSlappy** (`/selfie`): just the phone from [Slappy & Grabby](https://github.com/CandyAppleUwU/SlappyGrabby). Turn Slappy off first. Unofficial, source and credits are in [SelfieNoSlappy](SelfieNoSlappy) (GPL-3.0).
- **Prim & Proper** (`/proper`): [Slappy & Grabby](https://github.com/CandyAppleUwU/SlappyGrabby) without the 18+ stuff, and with **71 to 93% less CPU time**. Still syncs with it. Turn Slappy off first. Unofficial, source and credits are in [PrimProper](PrimProper) (GPL-3.0).
- **FasterC+** (`/c+`): [Customize+](https://github.com/Aether-Tools/CustomizePlus) with the same features and **93 to 99% less CPU time**. Still syncs. Shows up as "Customize+" in the installer because Brio needs that name, pick the one by cawkman10. Delete the original first, your profiles stay. Unofficial, source, credits and licences are in [FasterCPlus](FasterCPlus).

## Performance

Plugins share your frame time with the game, so these try not to take much of it. Apparently that's a feature.

CPU time per frame, lower is better:

| | Original | Mine | Saved |
|---|---|---|---|
| **FasterC+**, 40 synced people around | 1.36 ms | 0.04 ms | **97%** |
| **FasterC+**, 40 synced people with heavy profiles | 2.42 ms | 0.15 ms | **94%** |
| **FasterC+**, town with 100 people | 0.14 ms | 0.002 ms | **99%** |
| **Prim & Proper**, doing nothing | 0.32 ms | 0.03 ms | **92%** |
| **Prim & Proper**, 8 pairs with props | 2.30 ms | 0.42 ms | **82%** |
| **Prim & Proper**, carried by a pair | 0.59 ms | 0.09 ms | **85%** |
| **Go Home**, hiding 99 visitors | | 0.008 ms | |

For scale, a whole frame at 144 fps is 6.9 ms. Customize+ could spend a fifth of that on 40 people's bone sliders.

Averages, timed outside the game on my PC, so yours will differ. FasterC+ is against Customize+ 2.2.1.3. Prim & Proper is against Slappy & Grabby 0.2.56, or 0.2.83 for carrying and the 71 to 93%. Some of its saving is just the 18+ stuff being gone.
