# Prim & Proper

A safe-for-work fork of [Slappy & Grabby](https://github.com/CandyAppleUwU/SlappyGrabby) 0.2.93: games, phone, dangling, faces, hand signs, RP props,
statuses, holding hands and carrying (pairs only), holding and throwing your minion, and slapping and grabbing that stays off the chest and hips. It syncs with people who use the original, over the original's server.

Changed from the original between 31 December 2026 and 1 January 2027: the 18+ features, kissing, hugging, leashes and statistics were cut out (requests for
them are declined), hands on people were rewritten so they never go on the bust, pelvis or thighs, the windows were redrawn, settings are copied over from the original on the first start (and again with a button), and frame times and memory use were brought
down. This isn't the original authors' plugin: please don't ask them for help with it.

The prop models are downloaded from the original's releases the first time they're needed, as the original does.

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
