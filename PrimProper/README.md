# Prim & Proper

A safe-for-work fork of [Slappy & Grabby](https://github.com/CandyAppleUwU/SlappyGrabby) 0.2.93: games, phone, dangling, faces, hand signs, RP props,
statuses, holding hands and carrying (pairs only), holding and throwing your minion, and slapping and grabbing that stays off the chest and hips. It syncs with people who use the original, over the original's server.

Changed from the original between 31 December 2026 and 1 January 2027: the 18+ features, kissing, hugging, leashes and statistics were cut out (requests for
them are declined), hands on people were rewritten so they never go on the bust, pelvis or thighs, the windows were redrawn, settings are copied over from the original on the first start (and again with a button), and frame times and memory use were brought
down. This isn't the original authors' plugin: please don't ask them for help with it.

The prop models are downloaded from the original's releases the first time they're needed, as the original does.

## Performance

**71 to 93% less CPU time than Slappy & Grabby 0.2.83**, depending on the scene. Average per frame:

| | Slappy & Grabby | Prim & Proper | Saved |
|---|---|---|---|
| Doing nothing | 0.32 ms | 0.03 ms | 92% |
| 8 pairs nearby, idle | 0.51 ms | 0.04 ms | 92% |
| 8 pairs with signs and faces | 1.29 ms | 0.19 ms | 85% |
| 8 pairs on phones | 1.30 ms | 0.22 ms | 83% |
| 8 pairs with props | 2.30 ms | 0.42 ms | 82% |
| Carried by a pair | 0.59 ms | 0.09 ms | 85% |
| 4 pairs holding hands, walking | 1.23 ms | 0.31 ms | 75% |

It also doesn't leave 4.5 MB behind every time it's reloaded. Call it tidiness.

Timed outside the game on one PC. Carrying and holding hands are against 0.2.83, the other rows against 0.2.56. When idle, about two thirds of the saving is the cut features. With 8 pairs and props out, most of it is the rewrite: poses are worked out about 30 times a second and carried smoothly in between, idle parts sleep, and still windows aren't redrawn every frame.

## Build

.NET 10 SDK and an installed XIVLauncher / Dalamud:

    cd source
    dotnet build PrimProper.csproj -c Release -p:Platform=x64

## Credits and licence

- Slappy & Grabby by CandyApple, AdysonLN and link-0402. GPL-3.0, and so is this (`LICENSE`).
- `Ape/`: [APE](https://github.com/link-0402/AnatomyPhysicsPosingEngine) by link-0402. GPL-3.0.
- `Aftertouch/`: [Aftertouch](https://github.com/AdysonLN/Aftertouch) by AdysonLN. GPL-3.0.
- Shutter sound: "Camera Shutter, Fast, A.wav" (https://freesound.org/people/InspectorJ/sounds/360329/) by InspectorJ (www.jshaw.co.uk) of
  Freesound.org, CC BY 4.0. Trimmed, made mono, and its volume changed.
