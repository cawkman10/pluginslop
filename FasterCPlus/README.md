# FasterC+
An unofficial version of [Customize+](https://github.com/Aether-Tools/CustomizePlus) 2.2.1.3 that does the same thing in a small part of the time. Please don't ask the Customize+ team for help with it.

* Uses the same settings, profiles and templates folder as Customize+, in the same format.
* Answers other plugins under the same names (`CustomizePlus.*`, API 6.4). The internal name has to stay `CustomizePlus`, sync plugins look for it.
* Only one of the two can be active at a time, and both install into the same folder. Delete Customize+ in the plugin installer first, settings and profiles stay.
* It is listed as "Customize+" in the plugin installer, because Brio looks for exactly that name.

## Performance
**93 to 99% less CPU time than Customize+ 2.2.1.3.** Average per frame:

| | Customize+ | FasterC+ | Saved |
|---|---|---|---|
| Alone | 0.038 ms | 0.001 ms | 97% |
| Town with 100 people | 0.139 ms | 0.002 ms | 99% |
| 40 synced people | 1.362 ms | 0.039 ms | 97% |
| 40 synced people, heavy profiles | 2.417 ms | 0.152 ms | 94% |
| Same, with moved root positions | 2.606 ms | 0.184 ms | 93% |

The bones end up in the same place. It just doesn't look up everybody's profile again every frame to check if it's still the same one. It was.

Timed outside the game on one PC, so yours will differ.

## Changes
What was changed (the original is licensed under Apache 2.0, see LICENSE.md):
* `CustomizePlus/Armatures`: edited bones are collected once per armature (`Runtime/BonePlan.cs`) and written directly into the pose (`Runtime/PoseWriter.cs`). Everybody is only looked at again after objects, profiles or templates changed, or four times a second to be safe.
* `CustomizePlus/Profiles/ProfileManager.Lookup.cs`: profiles are found by name instead of by looking through all of them.
* `HookingService`: the movement hook is only active while somebody has a changed root position.
* `submodules/Penumbra.GameData`: `ActorObjectManager` and `ActorData` create names and additional lists only when they are needed.
* `PopupSystem`: no empty window while there is no popup.

Building: `dotnet build CustomizePlus/CustomizePlus.csproj -c Release`. Everything needed is in here.

Libraries in `submodules`, all unchanged except for Penumbra.GameData:
* [Penumbra.GameData](https://github.com/Ottermandias/Penumbra.GameData) by Ottermandias, part of [Penumbra](https://github.com/xivdev/Penumbra) (AGPL-3.0)
* [Penumbra.Api](https://github.com/Ottermandias/Penumbra.Api) and [Penumbra.String](https://github.com/Ottermandias/Penumbra.String) by Ottermandias (MIT)
* [Luna](https://github.com/Ottermandias/Luna) (AGPL-3.0) and [ImSharp](https://github.com/Ottermandias/ImSharp) (MIT) by Ottermandias
* [ECommonsLite](https://github.com/Aether-Tools/ECommonsLite) by Aether Tools, based on NightmareXIV's ECommons (MIT)

The original readme follows.

---

# Customize+
Customize+ is a Dalamud plugin designed to give you better control over your Final Fantasy XIV character appearance. Namely it allows you to apply character bone manipulations during gameplay.

### <center>[FAQ](https://github.com/Aether-Tools/CustomizePlus/blob/main/docs/FAQ.md) | [Support Discord](https://discord.gg/KvGJCCnG8t) | [Contributing](https://github.com/Aether-Tools/CustomizePlus/blob/main/docs/CONTRIBUTING.md) | [Changelog for external tool developers](https://github.com/Aether-Tools/CustomizePlus/blob/main/docs/DEVELOPER_CHANGELOG.md)</center>

## I need help with using Customize+!
Please check FAQ and, if needed, ask your question in support discord server run by our community: [Aetherworks](https://discord.gg/KvGJCCnG8t).

**Do not ask for help or support in issues section on GitHub.**

**Consult with community support team over at Discord before creating an issue in this repository.**

**Before reporting bug or leaving a suggestion in this GitHub you need to **carefully** read [issue creation guidelines](https://github.com/Aether-Tools/CustomizePlus/issues/11).**

## Installing
**Do not use repo.json from this repository**

Add [Aether Tools](https://github.com/Aether-Tools/DalamudPlugins) or [Sea of Stars](https://github.com/Ottermandias/SeaOfStars) dalamud repository by following instructions on the respective pages. 

Then search for Customize+ in the plugin manager.

## Development team
* [Risa](https://github.com/RisaDev/) - Customize+ 2.0 Author and Lead Developer.

## Acknowledgements
* User interface and general plugin architecture is heavily based on the code written as a part of [Glamourer](https://github.com/Ottermandias/Glamourer) project and supporting libraries. Original code is licensed under Apache License 2.0.
* Some of the game object interaction code is copied from [Penumbra](https://github.com/xivdev/Penumbra) and [Glamourer](https://github.com/Ottermandias/Glamourer) projects in order to make Customize+ not rely on Penumbra being installed.
* GitHub workflows have been taken from [Glamourer](https://github.com/Ottermandias/Glamourer) project.
* Customize+ is using code from [ECommons](https://github.com/NightmareXIV/ECommons) library for IPC functionality.
* Some of the bone manipulation code was taken from [Ktisis](https://github.com/ktisis-tools/Ktisis).
* Thanks to [Dalamud](https://github.com/goatcorp/Dalamud) team for making plugins possible at all.
* Special thanks goes to Yuki, Phenrei, Stoia, dendr01d and others for developing and maintaining original (1.0) version of Customize+.
* Thank you to everyone who contributed new features and bug fixes through pull requests.

## License
All files in this repository are licensed under the license listed in LICENSE.md file unless stated otherwise. By contributing the code into this repository you agreeing with licensing submitted code under this license.

*Customize+ includes code previously licensed to it by its contributors under MIT license. The text of the MIT license can be found [here](https://opensource.org/license/mit/). This code has been relicensed under license listed in LICENSE.md file.*

##### Final Fantasy XIV © SQUARE ENIX CO., LTD. All Rights Reserved. Customize+ and its developers are not affiliated with SQUARE ENIX CO., LTD. in any way.
