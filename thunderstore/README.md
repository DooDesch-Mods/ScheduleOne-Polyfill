# Polyfill

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/polyfill](https://support.doodesch.de/polyfill).

📖 **Documentation:** [docs.doodesch.de/mods/polyfill/](https://docs.doodesch.de/mods/polyfill/)

> 🕕 **Updates on Thunderstore:** To avoid flooding Thunderstore with small releases, I upload there at most once a day, so it can be a bit behind. If you want the newest version right away, get it from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2452) or [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-Polyfill/releases/latest).

**Your old mods stopped working after a Schedule I update? Polyfill gets a lot of them running again.**

![Version](https://img.shields.io/github/v/release/DooDesch-Mods/ScheduleOne-Polyfill?label=version&color=blue)
![Game](https://img.shields.io/badge/game-Schedule%20I-purple)
![MelonLoader](https://img.shields.io/badge/MelonLoader-0.7.3+-green)
[![Discord](https://mods.doodesch.de/img/badge.svg)](https://mods.doodesch.de) [![Polyfill](https://polyfill.doomods.com/badge/polyfill.svg)](https://polyfill.doomods.com/mod/polyfill)

[![MLVScan Polyfill.Boot.dll](https://mlvscan.com/attestations/att_uJcot8moh2eThVVT9Dl9syXV/badge.svg)](https://mlvscan.com/attestations/att_uJcot8moh2eThVVT9Dl9syXV) [![MLVScan Polyfill.dll](https://mlvscan.com/attestations/att_7YF294lR94aMm845HX-pIY_Q/badge.svg)](https://mlvscan.com/attestations/att_7YF294lR94aMm845HX-pIY_Q)

![Polyfill](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Polyfill/main/docs/img/header.jpg)

> ### Do your mods still work?
>
> Look them up: **[polyfill.doomods.com](https://polyfill.doomods.com)**
>
> Over 1,300 mods. Pick your game version and see if a mod runs, which version to use and what players
> wrote about it.
>
> Still broken? Drop your `Latest.log` on the mod's page there.

The game gets an update. Mods made before it stop working. Polyfill patches the game so they run again.

It patches the game, not your mods. Your own files are never changed, and `polyfillrestore` takes the
patch back out.

It cannot save every mod. The index tells you which ones.

![The card in the main menu](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Polyfill/main/docs/img/menu-card.jpg)

The main menu card shows how many mods I repaired. Switch it off with `ShowMenuCard = false` under `[Polyfill]` in `UserData/MelonPreferences.cfg`.

## Requirements

[MelonLoader](https://github.com/LavaGang/MelonLoader) 0.7.3 or newer. Nothing else.

## Install

1. `Polyfill.Boot.dll` into the `Plugins` folder
2. `Polyfill.dll` into the `Mods` folder

Two files, two folders. The first one has to be in `Plugins` or nothing happens.

## Console

Switch the developer console on in the game's settings.

| | |
|---|---|
| `polyfill` | what it did |
| `polyfillshare on` / `off` | send reports to the index, or stop |
| `polyfillrestore` | take the patch back out |

## Good to know

- Made for Schedule I 0.4.6 to 0.4.9
- Asks once if it may send anonymous reports: your mods, what broke, how long you played. Never your name,
  your save or your folders
- Only changes things on your own PC. Your save is untouched
- In multiplayer, everyone using the old mod needs it too
- To remove it: `polyfillrestore`, restart, delete the two files

## For mod authors

Your mod probably has a page on [polyfill.doomods.com](https://polyfill.doomods.com) already:

- what it is missing on each game version, by name
- errors from players' sessions, with the method they came from
- a live badge for your README or mod page
- all of it as JSON, no key: [API](https://polyfill.doomods.com/about/api)

Want your mod off the list? [Ask here](https://polyfill.doomods.com/about#withdraw).

Schedule I by TVGS. Built on [MelonLoader](https://github.com/LavaGang/MelonLoader) and
[Mono.Cecil](https://github.com/jbevain/cecil). MIT licence.

## Community

[![DooDesch Mods on Discord](https://mods.doodesch.de/img/card.svg)](https://mods.doodesch.de)

Join the DooDesch Mods Discord: update pings, polls on what comes next, and playtests of new mods.

This mod is written with help from generative AI tools (Anthropic Claude, OpenAI Codex).

If you have fun with it, a like on the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/Polyfill/) really helps other people find it (thumbs up next to Download, you need to be logged in) - ty either way, and lemme know if anything breaks or you've got ideas

The compatibility index runs on a server I pay for. Tips: [ko-fi.com/doodesch](https://ko-fi.com/doodesch)
