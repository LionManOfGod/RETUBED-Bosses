# Bosses

A mod for the PC VR version of [RETUBED](https://github.com/TimBuckrue/RETUBED).
Five squads of rivals roam the facilities. Each member has their own face, voice, guns, nerves and goals.

[Support LionManOfGod on Ko-fi](https://ko-fi.com/lionmanofgod) · [Download](https://github.com/LionManOfGod/RETUBED-Bosses/releases/latest) · [More of my RETUBED mods](https://github.com/LionManOfGod?tab=repositories&q=RETUBED)

**Unofficial mod.** It does not include the game or its assets, and it does not use the internet.

**Do you have [Multiplayer by LionManOfGod](https://github.com/LionManOfGod/RETUBED-Coop)?** It already has the same bosses, under **Bosses** in the options. You do not need this mod beside it. With both installed, this one does nothing.

## Who is there

- **Timmies** (level 1) — Four beginners with cheap guns. Timmy 4 hears everything and panics.
- **Magpies** (level 2) — Two thieves who are after your loot, and mostly run away with it.
- **Wardens** (level 3) — Three calm professionals. Once they have seen you, they hunt you.
- **Breakers** (the Habs) — Three brutes. One leaves a live grenade behind, one throws them, and one has a big gun in each hand. They shoot even when a guard is in the way, and hunt civilians.
- **The Stalker and his crew** (level 5) — The Stalker searches for you, then follows you out of sight and knows for 30 seconds where you are. The Berserker wears the guide’s trousers, a helmet and a face shield. His chest is unarmored. He looks for you on his own and sends you flying with brass knuckles, for 20 damage a blow. With a straight way to you he plants his feet and charges at 10 m/s, for 30. He can hardly turn, so step aside and let him run into the wall. When a friend of his dies or he loses a third of his health, he may scream and fly at you head first in a straight line, or climb and dive at you from above where there is open air, for 50 damage. The Sniper stays far away. Watch for his laser.

At most two squads at a time investigate shots and alarms across the level. Other squads can still fight you on sight.

They are friends with each other and with the guards, and they are after you. The game's own enemies stay as they are.

## Settings

The **Bosses** page of the game's options has:

- **Bosses** — All of them on or off.
- **A chance for each level's squad** — 100% at first.
- **Additional squads** — How often others come along. At 100 the chance for each is 10% on level 1 and 30% on level 5. The Breakers never leave the Habs.

Changes count from the next level. The daily run never has them, so it stays the same for everybody.

## Install

1. In the RETUBED launcher, make sure BepInEx mods are turned on.
2. Download the zip from [Releases](https://github.com/LionManOfGod/RETUBED-Bosses/releases/latest). Do not extract it.
3. Close the game, add the zip through the launcher's mod list and press **Play**.

The download is large because of the recorded voices. To remove the mod, turn it off or delete it in the mod list.

Turn on **Check for updates automatically** in the launcher to get new versions there. They come from this GitHub page.

## Good to know

- Made for game build v200609.
- The squads come from the co-op mod. As a mod of its own this is new: it was tested on a desktop, not in a headset yet.

## Build from source

Place this folder at `ModDev/Bosses` inside a RETUBED installation with
BepInEx enabled, then run `./Build.ps1` in PowerShell 7. The files in `shared` come from the co-op mod.
The recordings are only in the release: copy its `Voices` folder beside `Bosses.dll`.

## License

The code is available under the [MIT License](LICENSE).
