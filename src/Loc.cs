using System;
using System.Collections.Generic;
using System.Globalization;

namespace RecompLauncherLibrary
{
    /// <summary>
    /// Minimal localization: English by default, French when Playnite's language is French.
    /// Add a language by adding a dictionary below (keys missing from it fall back to English).
    /// </summary>
    public static class Loc
    {
        static Dictionary<string, string> current;

        static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "SetLaunch", "Launch games through RecompLauncher (recommended: keeps RecompLauncher's settings, arguments, screen effects and playtime)" },
            { "SetAutoSync", "Sync automatically when RecompLauncher installs, updates or removes a recomp" },
            { "SetTitle", "Use the original game title (e.g. \"God of War III Remastered\") instead of the recomp name (e.g. \"SpartanPort\"). Also applied to already imported games, except those renamed manually" },
            { "SetMerge", "Merge duplicates from other libraries (e.g. Steam \"non-Steam\" shortcuts to RecompLauncher): artwork, logo and playtime are kept, then the duplicate is removed and excluded from future imports" },
            { "SetArt", "Use official artwork from the RecompLauncher catalog (portrait cover, icon, logo)" },
            { "SetTag", "Add a \"Recomp\" tag to imported games" },
            { "SetPath", "Path to recomplauncher.exe (empty = auto-detect):" },
            { "SetDetected", "Detected: {0}\nData read from: {1}" },
            { "NotFound", "not found" },
            { "ErrPath", "The recomplauncher.exe path does not exist." },

            { "MenuSync", "Sync recomps now" },
            { "MenuOpen", "Open RecompLauncher" },
            { "MenuFolder", "Open recomp folder" },

            { "PlayVia", "Play (via RecompLauncher)" },
            { "Play", "Play" },
            { "Install", "Install via RecompLauncher" },
            { "Uninstall", "Uninstall via RecompLauncher" },

            { "NotifAdded", "RecompLauncher: {0} recomp(s) added — {1}" },
            { "NotifMerged", "RecompLauncher: duplicate(s) merged and excluded from future imports — {0}" },
            { "SyncDone", "Sync finished: {0} recomp(s) in RecompLauncher, {1} updated, no new ones." },
            { "ErrNoLaunch", "Could not find RecompLauncher or the executable of \"{0}\"." },
            { "ErrNoLauncher", "recomplauncher.exe not found. Set its path in the plugin settings." },

            { "DescFeatures", "Features" },
            { "DescNeeds", "Requires: {0}" },
            { "DescBy", "Recomp by {0}" },
            { "DescOrigin", "Original version: {0}" },
            { "DescLicense", "License: {0}" },
        };

        static readonly Dictionary<string, string> Fr = new Dictionary<string, string>
        {
            { "SetLaunch", "Lancer les jeux via RecompLauncher (recommandé : garde réglages, arguments, effets d'écran et temps de jeu de RecompLauncher)" },
            { "SetAutoSync", "Synchroniser automatiquement quand RecompLauncher installe, met à jour ou supprime un recomp" },
            { "SetTitle", "Utiliser le titre du jeu original (ex. « God of War III Remastered ») plutôt que le nom du recomp (ex. « SpartanPort ») — s'applique aussi aux jeux déjà importés, sauf ceux renommés à la main" },
            { "SetMerge", "Fusionner les doublons d'autres bibliothèques (ex. raccourcis Steam « non-Steam » vers RecompLauncher) : images, logo et temps de jeu repris, puis doublon supprimé et exclu des futurs imports" },
            { "SetArt", "Utiliser les images officielles du catalogue RecompLauncher (jaquette portrait, icône, logo)" },
            { "SetTag", "Ajouter le tag « Recomp » aux jeux importés" },
            { "SetPath", "Chemin de recomplauncher.exe (vide = détection automatique) :" },
            { "SetDetected", "Détecté : {0}\nDonnées lues : {1}" },
            { "NotFound", "introuvable" },
            { "ErrPath", "Le chemin de recomplauncher.exe n'existe pas." },

            { "MenuSync", "Synchroniser les recomps maintenant" },
            { "MenuOpen", "Ouvrir RecompLauncher" },
            { "MenuFolder", "Ouvrir le dossier du recomp" },

            { "PlayVia", "Jouer (via RecompLauncher)" },
            { "Play", "Jouer" },
            { "Install", "Installer via RecompLauncher" },
            { "Uninstall", "Désinstaller via RecompLauncher" },

            { "NotifAdded", "RecompLauncher : {0} recomp(s) ajouté(s) — {1}" },
            { "NotifMerged", "RecompLauncher : doublon(s) fusionné(s) et exclu(s) des futurs imports — {0}" },
            { "SyncDone", "Synchronisation terminée : {0} recomp(s) dans RecompLauncher, {1} mis à jour, aucun nouveau." },
            { "ErrNoLaunch", "Impossible de trouver RecompLauncher ni l'exécutable de « {0} »." },
            { "ErrNoLauncher", "recomplauncher.exe introuvable. Indiquez son chemin dans les réglages du plugin." },

            { "DescFeatures", "Fonctionnalités" },
            { "DescNeeds", "Nécessite : {0}" },
            { "DescBy", "Recomp par {0}" },
            { "DescOrigin", "Version d'origine : {0}" },
            { "DescLicense", "Licence {0}" },
        };

        /// <summary>language: Playnite's language code (e.g. "fr_FR", "en_US"); null = Windows UI culture.</summary>
        public static void Init(string language)
        {
            var lang = string.IsNullOrEmpty(language) ? CultureInfo.CurrentUICulture.Name : language;
            current = lang.StartsWith("fr", StringComparison.OrdinalIgnoreCase) ? Fr : En;
        }

        public static string T(string key, params object[] args)
        {
            string s;
            if (current == null || !current.TryGetValue(key, out s))
                if (!En.TryGetValue(key, out s)) s = key;
            return args != null && args.Length > 0 ? string.Format(s, args) : s;
        }
    }
}
