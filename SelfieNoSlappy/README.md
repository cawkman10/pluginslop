# Selfie NoSlappy

The selfie phone from [Slappy & Grabby](https://github.com/CandyAppleUwU/SlappyGrabby) 0.2.56 on its own, without the rest of that plugin.
It has no server, sync or pairing code.

Changed from the original on 31 December 2026: everything but the phone was cut out, unused code removed, and a small main class
(`PhonePlugin.cs`), settings (`Settings.cs`, `SettingsPage.cs`), model loading (`HeldModels.cs`) and free-hand signs (`FreeHandSign.cs`) written to stand
in for the parts the phone used to share. This isn't the original authors' plugin: please don't ask them for help with it.

## Build

.NET 10 SDK and an installed XIVLauncher / Dalamud:

    dotnet build -c Release -p:Platform=x64

## Credits and licence

- Slappy & Grabby by CandyApple, AdysonLN and link-0402. GPL-3.0, and so is this (`LICENSE`).
- `Ape/`: the parts used of APE (Anatomy, Physics & Posing Engine), from the same project. GPL-3.0.
- Shutter sound: "Camera Shutter, Fast, A.wav" (https://freesound.org/people/InspectorJ/sounds/360329/) by InspectorJ (www.jshaw.co.uk) of
  Freesound.org, CC BY 4.0. Trimmed, made mono, and its volume changed.
