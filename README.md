# RecompLauncher library for Playnite

*[Français](README.fr.md)*

A [Playnite](https://playnite.link) library plugin that imports the PC recompilations ("recomps") installed with
[RecompLauncher](https://github.com/elripalda/RecompLauncher) and keeps them in sync automatically.

> Unofficial plugin, not affiliated with RecompLauncher. It only **reads** RecompLauncher's data files and never writes to them.

## Screenshots

| | |
|---|---|
| ![God of War III Remastered (SpartanPort) in the library](docs/screenshots/home-god-of-war.webp) | ![God of War III Remastered details](docs/screenshots/details-god-of-war.webp) |
| ![Asura's Wrath (Vajra) in the library](docs/screenshots/home-asuras-wrath.webp) | ![Asura's Wrath details](docs/screenshots/details-asuras-wrath.webp) |

*Recomps imported by this plugin (SpartanPort and Vajra), shown with the [Selene](https://playnite.link/addons.html#Selene_a98e0027-fa6a-4f5e-a087-bad8d69f2443) fullscreen theme by Matthew Silva. Original titles, official logos and covers, metadata and IGDB screenshots are filled in automatically.*

## Features

- **Import** of every recomp installed in RecompLauncher, on library updates and at Playnite startup.
- **Automatic sync**: watches RecompLauncher's `library.json`; as soon as a recomp is installed, updated or removed,
  Playnite follows (new game imported with a notification, version and folder updated, removed recomps marked as not installed).
- **Original game titles** ("God of War III Remastered" instead of "SpartanPort"), also applied to already imported games
  unless you renamed them yourself.
- **Metadata** from the RecompLauncher catalog: description, features, genres, series, developers, publisher, release date, rating, GitHub/IGDB links.
- **Official artwork**: portrait cover, icon and logo (`ExtraMetadata\games\<id>\Logo.png`, used by themes).
- **Screenshots with the Selene theme**: the original game's IGDB id is passed to Selene so it downloads the right screenshots.
- **Duplicate merging**: games from other libraries that launch the same recomp (e.g. a Steam "non-Steam" shortcut created by
  RecompLauncher) are merged (artwork, playtime, favorites…), removed and excluded from future imports.
- **Launching** through RecompLauncher (`recomplauncher.exe --play <id>`, so its settings, arguments and screen effects apply)
  with playtime tracking, or directly through the recomp's executable.
- **Install / Uninstall** from Playnite opens RecompLauncher and waits for the operation to complete there.
- Menus: *Extensions → RecompLauncher → Sync recomps now / Open RecompLauncher*, and right-click a game → *RecompLauncher*.
- English and French UI (follows Playnite's language).

## Installation

Download the `.pext` file from the [Releases](../../releases) page and drag it onto the Playnite window
(or double-click it). Playnite asks for confirmation and restarts.

Requirements: Playnite 10 (SDK 6.x) and RecompLauncher installed on the same PC.

## Settings (Add-ons → Libraries → RecompLauncher)

| Setting | Default |
|---|---|
| Launch games through RecompLauncher | on |
| Sync automatically | on |
| Use the original game title | on |
| Merge duplicates from other libraries | on |
| Use official artwork | on |
| Add a "Recomp" tag | on |
| Path to `recomplauncher.exe` | auto-detected (`recomplauncher://` protocol, then default install folder) |

## How it works

| RecompLauncher file | Used for |
|---|---|
| `%APPDATA%\com.recomplauncher.app\library.json` (`installed`) | installed recomps: id, name, folder, exe, version, playtime, last played |
| `%APPDATA%\com.recomplauncher.app\cache\pc-catalog.json` | catalog metadata and artwork URLs |
| `%APPDATA%\com.recomplauncher.app\covers\<id>-icon-*.png` | cached icon |
| `recomplauncher.exe --play <id>` | launching (same mechanism as RecompLauncher's Steam shortcuts) |

These files are RecompLauncher's internal format, not a public API: a RecompLauncher update may require a plugin update.
The Selene integration writes only to Selene's `media-sources.json` and never overrides a source you picked yourself.

### Why not a RecompLauncher `.rlplugin`?

RecompLauncher plugins ([docs/PLUGINS.md](https://github.com/elripalda/RecompLauncher/blob/main/docs/PLUGINS.md)) run
sandboxed inside RecompLauncher, without file system access, so they cannot talk to Playnite. The integration therefore
lives on the Playnite side and reads the same data that `rl.library.list()` exposes.

## Building

No SDK required: the script uses the C# compiler that ships with Windows (.NET Framework 4.x) and the DLLs from your Playnite install.

```powershell
.\build.ps1            # -> dist\RecompLauncherLibrary_<id>_<version>.pext (packed with Playnite's Toolbox)
.\build.ps1 -Install   # also copies it into %APPDATA%\Playnite\Extensions (close Playnite first)
```

Use `-PlayniteDir` if Playnite is not installed in `%LOCALAPPDATA%\Playnite`.
`tools\make-icon.ps1` regenerates `icon.png`.

### Releasing a new version (maintainers)

1. Bump `Version` in `extension.yaml`.
2. `.\build.ps1`, then create a GitHub release `vX.Y.Z` with the `.pext` from `dist\`.
3. Add a new entry at the top of `Packages` in `installer.yaml` (version, date, package URL, changelog) and push.

Automatic updates inside Playnite only work once the add-on is listed in the official Playnite add-on database
(manifest ready in `addon-database/`). Until then, users update by installing the new `.pext` from the Releases page.

## Translations

Strings live in `src/Loc.cs` (one dictionary per language). Pull requests welcome.

## License

[MIT](LICENSE)
