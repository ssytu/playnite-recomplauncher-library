# Publier une nouvelle version (aide-mémoire)

1. Monter `Version` dans `extension.yaml` (ex. `1.0.1`).
2. Lancer `.\build.ps1`, puis créer une release GitHub `v1.0.1` avec le `.pext` de `dist\`.
3. Ajouter une entrée **en haut** de `Packages` dans `installer.yaml` (version, date, URL du `.pext`, changelog), puis pousser.
4. Vérifier : `& "$env:LOCALAPPDATA\Playnite\Toolbox.exe" verify addon "addon-database\ssytu_RecompLauncherLibrary.yaml"`

Les mises à jour automatiques dans Playnite ne marchent qu'une fois le plugin listé dans la base officielle
(manifeste prêt dans `addon-database/`). D'ici là, les utilisateurs installent le nouveau `.pext` depuis la page Releases.
