using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;

namespace RecompLauncherLibrary
{
    /// <summary>Un recomp installé dans RecompLauncher (entrée de library.json → "installed").</summary>
    public class RecompGame
    {
        public string Id;
        public string Name;
        public string Repo;
        public string Version;
        public string InstallPath;
        public string Exe;
        public string Args;
        public long Size;
        public long PlayedSecs;
        public long LastPlayed;
        public long InstalledAt;
        public bool Local;

        public string ExePath
        {
            get
            {
                if (string.IsNullOrEmpty(InstallPath) || string.IsNullOrEmpty(Exe)) return null;
                return Path.Combine(InstallPath, Exe);
            }
        }

        public bool IsInstalled
        {
            get { return !string.IsNullOrEmpty(InstallPath) && Directory.Exists(InstallPath); }
        }
    }

    /// <summary>Infos de la fiche catalogue (cache\pc-catalog.json → "apps").</summary>
    public class RecompCatalogEntry
    {
        public string GameTitle;
        public string GameName; // champ "game" (ex. « God of War III Remastered », utilisé pour les raccourcis Steam)
        public string Blurb;
        public string Description;
        public string Needs;
        public string Author;
        public string Cover;
        public string Grid;
        public string Hero;
        public string Icon;
        public string Logo;
        public string IgdbId;
        public string License;
        public string Origin;
        public List<string> Features = new List<string>();
        public List<string> Tags = new List<string>();
        public List<string> Genres = new List<string>();
        public List<string> Modes = new List<string>();
        public List<string> OriginalPlatforms = new List<string>();
        public string OriginalDeveloper;
        public string OriginalPublisher;
        public string Series;
        public string Released;
        public int? Rating;
        public string IgdbUrl;
    }

    /// <summary>Lit les fichiers de données de RecompLauncher (lecture seule).</summary>
    public static class RecompLibraryReader
    {
        public static string DataDir
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "com.recomplauncher.app");
            }
        }

        public static string LibraryFile { get { return Path.Combine(DataDir, "library.json"); } }
        public static string CatalogFile { get { return Path.Combine(DataDir, "cache", "pc-catalog.json"); } }
        public static string CoversDir { get { return Path.Combine(DataDir, "covers"); } }

        /// <summary>Chemin de recomplauncher.exe : réglage, puis protocole recomplauncher://, puis emplacement par défaut.</summary>
        public static string FindLauncherExe(string overridePath)
        {
            if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath)) return overridePath;

            try
            {
                using (var key = Registry.ClassesRoot.OpenSubKey(@"recomplauncher\shell\open\command"))
                {
                    if (key != null)
                    {
                        var cmd = key.GetValue("") as string;
                        if (!string.IsNullOrEmpty(cmd))
                        {
                            string exe;
                            cmd = cmd.Trim();
                            if (cmd.StartsWith("\""))
                            {
                                var end = cmd.IndexOf('"', 1);
                                exe = end > 0 ? cmd.Substring(1, end - 1) : cmd.Trim('"');
                            }
                            else
                            {
                                var sp = cmd.IndexOf(' ');
                                exe = sp > 0 ? cmd.Substring(0, sp) : cmd;
                            }
                            if (File.Exists(exe)) return exe;
                        }
                    }
                }
            }
            catch { }

            var def = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RecompLauncher", "recomplauncher.exe");
            return File.Exists(def) ? def : null;
        }

        static string ReadAllTextShared(string path)
        {
            // RecompLauncher peut être en train d'écrire le fichier : on réessaie quelques fois.
            Exception last = null;
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var sr = new StreamReader(fs))
                    {
                        return sr.ReadToEnd();
                    }
                }
                catch (IOException e)
                {
                    last = e;
                    Thread.Sleep(300);
                }
            }
            throw last;
        }

        static string Str(JToken t, string name)
        {
            if (t == null) return null;
            var v = t[name];
            if (v == null || v.Type == JTokenType.Null) return null;
            if (v.Type == JTokenType.String) return (string)v;
            if (v.Type == JTokenType.Integer || v.Type == JTokenType.Float || v.Type == JTokenType.Boolean) return v.ToString();
            return null;
        }

        static long Long(JToken t, string name)
        {
            if (t == null) return 0;
            var v = t[name];
            if (v == null) return 0;
            try { return v.Value<long>(); } catch { return 0; }
        }

        static List<string> StrList(JToken t, string name)
        {
            var list = new List<string>();
            if (t == null) return list;
            var arr = t[name] as JArray;
            if (arr == null) return list;
            foreach (var a in arr)
            {
                if (a.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)a)) list.Add(((string)a).Trim());
            }
            return list;
        }

        public static List<RecompGame> ReadInstalled()
        {
            var result = new List<RecompGame>();
            if (!File.Exists(LibraryFile)) return result;

            var root = JObject.Parse(ReadAllTextShared(LibraryFile));
            var installed = root["installed"] as JObject;
            if (installed == null) return result;

            foreach (var prop in installed.Properties())
            {
                var g = prop.Value as JObject;
                if (g == null) continue;
                var id = Str(g, "id") ?? prop.Name;
                result.Add(new RecompGame
                {
                    Id = id,
                    Name = Str(g, "name") ?? id,
                    Repo = Str(g, "repo"),
                    Version = Str(g, "version") ?? Str(g, "tag"),
                    InstallPath = Str(g, "path"),
                    Exe = Str(g, "exe"),
                    Args = Str(g, "args"),
                    Size = Long(g, "size"),
                    PlayedSecs = Long(g, "played_secs"),
                    LastPlayed = Long(g, "last_played"),
                    InstalledAt = Long(g, "installed_at"),
                    Local = g["local"] != null && g["local"].Type == JTokenType.Boolean && (bool)g["local"]
                });
            }
            return result;
        }

        static Dictionary<string, RecompCatalogEntry> catalogCache;
        static DateTime catalogStamp;
        static readonly object catalogLock = new object();

        /// <summary>Catalogue indexé par id de recomp (mis en cache tant que le fichier ne change pas).</summary>
        public static Dictionary<string, RecompCatalogEntry> ReadCatalog()
        {
            lock (catalogLock)
            {
                var empty = new Dictionary<string, RecompCatalogEntry>(StringComparer.OrdinalIgnoreCase);
                if (!File.Exists(CatalogFile)) return empty;
                var stamp = File.GetLastWriteTimeUtc(CatalogFile);
                if (catalogCache != null && stamp == catalogStamp) return catalogCache;

                var dict = empty;
                var root = JObject.Parse(ReadAllTextShared(CatalogFile));
                var apps = root["apps"] as JArray;
                if (apps != null)
                {
                    foreach (var a in apps)
                    {
                        var id = Str(a, "id");
                        if (string.IsNullOrEmpty(id) || dict.ContainsKey(id)) continue;
                        var about = a["about"];
                        int rating;
                        var e = new RecompCatalogEntry
                        {
                            GameTitle = Str(about, "name") ?? Str(a, "game"),
                            GameName = Str(a, "game"),
                            Blurb = Str(a, "blurb"),
                            Description = Str(a, "description"),
                            Needs = Str(a, "needs"),
                            Author = Str(a, "author"),
                            Cover = Str(a, "cover"),
                            Grid = Str(a, "grid"),
                            Hero = Str(a, "hero"),
                            Icon = Str(a, "icon"),
                            Logo = Str(a, "logo"),
                            IgdbId = Str(about, "igdb"),
                            License = Str(a, "license"),
                            Origin = Str(a, "origin"),
                            Features = StrList(a, "features"),
                            Tags = StrList(a, "tags"),
                            Genres = StrList(about, "genres"),
                            Modes = StrList(about, "modes"),
                            OriginalPlatforms = StrList(about, "platforms"),
                            OriginalDeveloper = Str(about, "developer"),
                            OriginalPublisher = Str(about, "publisher"),
                            Series = Str(about, "series"),
                            Released = Str(about, "released"),
                            IgdbUrl = Str(about, "url"),
                        };
                        if (int.TryParse(Str(about, "rating") ?? "", out rating)) e.Rating = rating;
                        dict[id] = e;
                    }
                }
                catalogCache = dict;
                catalogStamp = stamp;
                return dict;
            }
        }

        /// <summary>Icône déjà téléchargée par RecompLauncher (covers\&lt;id&gt;-icon-*.png|ico).</summary>
        public static string FindLocalIcon(string id)
        {
            try
            {
                if (!Directory.Exists(CoversDir)) return null;
                var files = Directory.GetFiles(CoversDir, id + "-icon*");
                var pick = files.FirstOrDefault(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        ?? files.FirstOrDefault(f => f.EndsWith(".ico", StringComparison.OrdinalIgnoreCase));
                return pick;
            }
            catch { return null; }
        }
    }
}
