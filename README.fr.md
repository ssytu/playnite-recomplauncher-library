# RecompLauncher → Playnite

*[English](README.md)*

Plugin de bibliothèque Playnite qui importe automatiquement les recomps installés dans
[RecompLauncher](https://github.com/elripalda/RecompLauncher).

## Captures d'écran

| | |
|---|---|
| ![God of War III Remastered (SpartanPort) dans la bibliothèque](docs/screenshots/home-god-of-war.webp) | ![Fiche de God of War III Remastered](docs/screenshots/details-god-of-war.webp) |
| ![Asura's Wrath (Vajra) dans la bibliothèque](docs/screenshots/home-asuras-wrath.webp) | ![Fiche d'Asura's Wrath](docs/screenshots/details-asuras-wrath.webp) |

*Recomps importés par ce plugin (SpartanPort et Vajra), affichés avec le thème plein écran [Selene](https://playnite.link/addons.html#Selene_a98e0027-fa6a-4f5e-a087-bad8d69f2443) de Matthew Silva. Titres originaux, logos et jaquettes officiels, métadonnées et captures IGDB sont remplis automatiquement.*

## Fonctionnement

| Source (RecompLauncher) | Utilisation |
|---|---|
| `%APPDATA%\com.recomplauncher.app\library.json` → `installed` | liste des recomps : id, nom, dossier, exe, version, temps de jeu, dernière partie |
| `%APPDATA%\com.recomplauncher.app\cache\pc-catalog.json` | métadonnées : jaquette, fond, icône, description, genres, série, développeurs, date, note, liens |
| `%APPDATA%\com.recomplauncher.app\covers\<id>-icon-*.png` | icône déjà téléchargée |
| `recomplauncher.exe --play <id>` | lancement (même mécanisme que les raccourcis Steam créés par RecompLauncher) |

Le plugin ne fait que **lire** ces fichiers ; il n'écrit jamais dans les données de RecompLauncher.

- **Import** : à chaque mise à jour de bibliothèque Playnite et au démarrage de Playnite.
- **Synchro automatique** : surveille `library.json` ; dès qu'un recomp est installé, mis à jour ou
  supprimé dans RecompLauncher, Playnite est mis à jour (nouveau jeu importé + notification, version
  et dossier actualisés, recomp supprimé → marqué « non installé »).
- **Lancement** : par défaut via RecompLauncher (réglages, arguments, effets d'écran, configuration
  initiale et temps de jeu gérés par lui) ; Playnite suit le temps de jeu en surveillant les processus
  du dossier du recomp. Option : lancer directement l'exe du recomp.
- **Installer / Désinstaller** depuis Playnite ouvre RecompLauncher et attend que l'opération y soit faite.
- Menus : *Extensions → RecompLauncher → Synchroniser maintenant / Ouvrir RecompLauncher*, et clic droit
  sur un jeu → *RecompLauncher → Ouvrir le dossier du recomp*.

- **Images officielles** : jaquette portrait (600×900), icône et logo (`ExtraMetadata\games\<id>\Logo.png`)
  du catalogue RecompLauncher, appliqués une fois puis à nouveau si le catalogue change.
- **Captures d'écran** : l'id IGDB du jeu original est transmis au thème Selene (`media-sources.json`),
  qui télécharge alors les captures du bon jeu.
- **Doublons** (ex. raccourci Steam « non-Steam » vers RecompLauncher) : fusionnés (fond, captures,
  temps de jeu…) puis supprimés et exclus des futurs imports.

## Réglages (Extensions → Bibliothèques → RecompLauncher)

- Lancer via RecompLauncher (oui par défaut)
- Synchronisation automatique (oui par défaut)
- Titre du jeu original (« God of War III Remastered ») au lieu du nom du recomp (« SpartanPort ») (oui par défaut ; appliqué aussi aux jeux déjà importés, sauf ceux renommés à la main)
- Fusion des doublons, images officielles (oui par défaut)
- Tag « Recomp »
- Chemin de `recomplauncher.exe` (détecté automatiquement via le protocole `recomplauncher://`)

## Compiler / installer

Aucun SDK requis : le script utilise le compilateur C# fourni avec Windows et les DLL de Playnite.

```powershell
.\build.ps1            # produit dist\RecompLauncherLibrary_<id>_<version>.pext (via Toolbox)
.\build.ps1 -Install   # + copie dans %APPDATA%\Playnite\Extensions (Playnite doit être fermé)
```

On peut aussi glisser le `.pext` de `dist\` dans la fenêtre de Playnite.

## Pourquoi pas un plugin `.rlplugin` (docs/PLUGINS.md) ?

Les plugins décrits dans `docs/PLUGINS.md` tournent **dans** RecompLauncher, dans un cadre isolé :
pas d'accès aux fichiers, réseau limité aux sites déclarés. Ils peuvent lire la bibliothèque
(`rl.library.list()`) mais ne peuvent rien transmettre à Playnite. L'intégration se fait donc côté
Playnite, en lisant les mêmes données que celles exposées par `rl.library.list()`
(`id`, `name`, `version`, `folder`, `repo`, `played_secs`, `last_played`) directement dans `library.json`.

L'interface du plugin est en anglais ou en français selon la langue de Playnite.

Plugin non officiel, sans lien avec RecompLauncher. Licence MIT.
