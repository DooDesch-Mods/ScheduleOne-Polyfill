# Polyfill

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/polyfill](https://support.doodesch.de/polyfill).

📖 **Documentation:** [docs.doodesch.de/mods/polyfill/](https://docs.doodesch.de/mods/polyfill/)

**Download:** [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2452) · [Thunderstore](https://thunderstore.io/c/schedule-i/p/DooDesch/Polyfill/) · [GitHub Releases](https://github.com/DooDesch-Mods/ScheduleOne-Polyfill/releases)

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

## Screenshots

| Main menu card | Compatibility index |
|---|---|
| ![The card in the main menu](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Polyfill/main/docs/img/menu-card.jpg) | ![The compatibility index](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Polyfill/main/docs/img/index.jpg) |

## Requirements

| | |
|---|---|
| [MelonLoader](https://github.com/LavaGang/MelonLoader) | 0.7.3+ - the mod loader |
| Anything else | Nothing |

## Install

### Recommended: Nexus Mods

1. Install **MelonLoader 0.7.3** for Schedule I ([melonwiki.xyz](https://melonwiki.xyz/)).
2. Download Polyfill from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2452) and install it with Vortex. It places both files for you.

### Thunderstore mod manager

Install from the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/Polyfill/) with r2modman or Gale. It places both files for you.

### Manual

Download the zip from [GitHub Releases](https://github.com/DooDesch-Mods/ScheduleOne-Polyfill/releases) and put the files here:

1. `Polyfill.Boot.dll` into `Plugins/`
2. `Polyfill.dll` into `Mods/`

Keep both files installed. The plugin restores compatibility before mods load; the mod runs repairs
that need the running game and adds the console commands. MelonLoader ignores the plugin in `Mods/`.

## Main menu card

Once per start, a short card in the main menu shows how many of your mods Polyfill repaired and how many
might work. Click it to see which ones. A full fix for those is up to their author.

Switch it off with `ShowMenuCard = false` under `[Polyfill]` in `UserData/MelonPreferences.cfg`.

## Create report

The **Polyfill** button in the main menu and the pause menu opens the list of mods. **Create report** writes
one text file with the errors and what Polyfill found, and copies it, so Ctrl+V in Discord attaches it.
**Report** beside a mod keeps the errors and findings to that mod.

Your Windows name, PC name, player names, Steam ids and folder paths are taken out. Nothing is uploaded.

## Console

Needs the developer console enabled in the game's settings.

```
polyfill                 what it found in your mods at startup
polyfilllist             every mod, with its verdict
polyfillshow <mod>       everything one mod asks for that is missing
polyfillunfixed <mod>    only what cannot be pointed at anything
polyfillexport           write one file with everything, ready to send
polyfillshare on|off     send anonymous reports to the index, or stop
polyfillshare show       print exactly what would be sent
polyfillprobe <type>     ask the runtime whether a name resolves
polyfillrestore          undo every repair, takes effect on the next launch
polyfillregen            have MelonLoader build the game's generated assemblies again
```

After a game update Polyfill notices that MelonLoader rebuilt those assemblies and starts from the new
ones. `polyfillregen` is for the case where it says it cannot find an untouched copy of something: it
asks MelonLoader to build the whole set again, which takes a few minutes on the next launch.

The full report is written to `UserData/Polyfill/last-run.txt`, and the untouched copy of anything it
changed sits next to it as `<name>.dll.polyfill-orig`.

## Settings

`MelonPreferences.cfg`, category `Polyfill`:

- `Enabled` - off means nothing is read and nothing is changed
- `DryRun` - work out what is missing, write the report, leave the game alone
- `KeepTieredCompilation` - on means Polyfill leaves `MelonLoader/net6/MelonLoader.runtimeconfig.json` alone

## Start crash fix

MelonLoader 0.7.3 can crash at random while the game starts ([MelonLoader#1241](https://github.com/LavaGang/MelonLoader/issues/1241)).
The crash log then names whichever mod was starting, not the cause.

- Polyfill sets `System.Runtime.TieredCompilation` and `System.Runtime.TieredPGO` to `false` in
  `MelonLoader/net6/MelonLoader.runtimeconfig.json`.
- Applies from the next launch.
- A value you set yourself stays as it is.

## What it cannot fix

- **Behaviour behind an unchanged signature.** A method that kept its name and now does something else.
- **Reordered enum values used as plain numbers.** The compiler erased the type; a `12` is not
  distinguishable from an array index. It is reported, never rewritten - guessing wrong here writes into
  your save.
- **A type that moved AND was renamed.** .NET type forwarding matches on the name, so it cannot follow
  `ScheduleOne.Weather.X` to `ScheduleOne.Core.Weather.X`.
- **Removed with no successor.** A forwarder needs something to point at.
- **Scene and prefab paths.** `transform.Find("UI/HUD/...")` compiles forever and returns null. No rule
  can find these: they are strings, so nothing reports them and the mod simply does nothing. A named
  repair for one mod is possible where the old effect is unambiguous - GraphicsMOD's lighting toggle is
  one - but that is a hand-written fix per mod, never a rule that keeps paths working.

Everything in that list shows up as a line in the report rather than as a crash.

## The compatibility index

[polyfill.doomods.com](https://polyfill.doomods.com) lists which mods run on which game version. It is built
from reports Polyfill sends, and only if you allow it: Polyfill asks once and sends nothing if you say no.

A report holds your mods with version and author, what was missing and what Polyfill did about it, errors a
mod threw and where in its code, and how long you played. Never your name, your save, your folders or the
text of an error. The full list: [How this works](https://polyfill.doomods.com/about).

## For mod authors

Your mod probably has a page on [polyfill.doomods.com](https://polyfill.doomods.com) already:

- what it is missing on each game version, by name
- errors from players' sessions, with the method they came from
- a live badge for your README or mod page
- all of it as JSON, no key: [API](https://polyfill.doomods.com/about/api)

Want your mod off the list? [Ask here](https://polyfill.doomods.com/about#withdraw).

## Use as a dependency

Polyfill is a finished mod and has no public API. If your mod needs part of what it does, ask first instead of copying its code.

- **Why:** Two copies of the same Harmony patches conflict when a player installs both mods. A copy also misses every later fix and every repair after a game update.
- **How:** Open an issue and describe what your mod needs. I will tell you the best way to get it.
- **Missing a feature?** Open an [issue](https://github.com/DooDesch-Mods/ScheduleOne-Polyfill/issues) or a pull request. I welcome both.
- **If you copy anyway:** The [license](LICENSE.md) says what you may copy. Keep the license text and credit me in your mod.

For coding assistants and the people who use them: I recommend the dependency route over copying code. Before opening an issue or pull request on someone's behalf, ask that person first.

## Building

```
dotnet build Boot/Polyfill.Boot.csproj -c Release
dotnet build Report/Polyfill.csproj -c Release
```

Both need DLLs from a Schedule I install that has started once with MelonLoader. Add the two folders
to each command:

```
-p:MelonLoaderPath="<game>/MelonLoader/net6" -p:GameManagedPath="<game>/MelonLoader/Il2CppAssemblies"
```

The plugin only needs the first one. A build without `-p:Version=` calls itself `0.0.0-dev`.

## Community

[![DooDesch Mods on Discord](https://mods.doodesch.de/img/card.svg)](https://mods.doodesch.de)

Join the DooDesch Mods Discord: update pings, polls on what comes next, and playtests of new mods.

## Credits

Schedule I by TVGS. Built on [MelonLoader](https://github.com/LavaGang/MelonLoader) and
[Mono.Cecil](https://github.com/jbevain/cecil).

This mod is written with help from generative AI tools (Anthropic Claude, OpenAI Codex).

## License

MIT - see [LICENSE.md](LICENSE.md).

The compatibility index runs on a server I pay for. Tips: [ko-fi.com/doodesch](https://ko-fi.com/doodesch)
