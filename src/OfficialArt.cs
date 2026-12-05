using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Playnite.SDK;

namespace RecompLauncherLibrary
{
    /// <summary>Une image officielle du catalogue RecompLauncher, téléchargée en local.</summary>
    public class ArtFile
    {
        public string Kind;      // cover | icon | logo
        public string Url;
        public string LocalPath;
    }

    /// <summary>
    /// Images officielles (catalogue RecompLauncher / recompstore) : jaquette portrait, icône, logo.
    /// Téléchargées hors du thread UI, puis appliquées aux jeux. Un fichier d'état évite de les réappliquer à chaque synchro.
    /// </summary>
    public class OfficialArt
    {
        static readonly ILogger logger = LogManager.GetLogger();
        readonly string artDir;
        readonly string stateFile;
        Dictionary<string, string> state;

        public OfficialArt(string pluginDataDir)
        {
            artDir = Path.Combine(pluginDataDir, "art");
            stateFile = Path.Combine(pluginDataDir, "art-state.json");
        }

        static string Hash(string s)
        {
            using (var sha = SHA1.Create())
            {
                var b = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                return BitConverter.ToString(b, 0, 6).Replace("-", "").ToLowerInvariant();
            }
        }

        /// <summary>Télécharge (si besoin) les images officielles de chaque recomp. À appeler hors du thread UI.</summary>
        public Dictionary<string, List<ArtFile>> Prepare(IEnumerable<RecompGame> games, Dictionary<string, RecompCatalogEntry> catalog)
        {
            var result = new Dictionary<string, List<ArtFile>>();
            try { Directory.CreateDirectory(artDir); } catch { return result; }
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }

            foreach (var g in games)
            {
                RecompCatalogEntry c;
                if (!catalog.TryGetValue(g.Id, out c)) continue;
                var list = new List<ArtFile>();
                Add(list, g.Id, "cover", !string.IsNullOrEmpty(c.Cover) ? c.Cover : null); // 600×900, portrait
                Add(list, g.Id, "icon", c.Icon);
                Add(list, g.Id, "logo", c.Logo);
                if (list.Count > 0) result[g.Id] = list;
            }
            return result;
        }

        void Add(List<ArtFile> list, string id, string kind, string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            var ext = ".png";
            try { ext = Path.GetExtension(new Uri(url).AbsolutePath); if (string.IsNullOrEmpty(ext)) ext = ".png"; } catch { }
            var local = Path.Combine(artDir, id + "-" + kind + "-" + Hash(url) + ext);
            if (!File.Exists(local))
            {
                var tmp = local + ".part";
                try
                {
                    using (var wc = new WebClient())
                    {
                        wc.Headers[HttpRequestHeader.UserAgent] = "Playnite-RecompLauncherLibrary";
                        wc.DownloadFile(url, tmp);
                    }
                    if (new FileInfo(tmp).Length == 0) throw new IOException("empty file");
                    File.Move(tmp, local);
                }
                catch (Exception e)
                {
                    logger.Warn(e, "RecompLauncher: download failed for " + url);
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                    return;
                }
            }
            list.Add(new ArtFile { Kind = kind, Url = url, LocalPath = local });
        }

        Dictionary<string, string> State
        {
            get
            {
                if (state != null) return state;
                try
                {
                    state = File.Exists(stateFile)
                        ? JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(stateFile))
                        : null;
                }
                catch { state = null; }
                if (state == null) state = new Dictionary<string, string>();
                return state;
            }
        }

        public bool IsApplied(Guid gameId, ArtFile art)
        {
            string url;
            return State.TryGetValue(gameId + "|" + art.Kind, out url) && url == art.Url;
        }

        public void MarkApplied(Guid gameId, ArtFile art)
        {
            State[gameId + "|" + art.Kind] = art.Url;
        }

        public void Save()
        {
            try { File.WriteAllText(stateFile, JsonConvert.SerializeObject(State, Formatting.Indented)); }
            catch (Exception e) { logger.Warn(e, "RecompLauncher: could not save " + stateFile); }
        }
    }

    /// <summary>
    /// Indique au thème Selene l'identifiant IGDB exact de chaque recomp (fichier media-sources.json de SeleneCore),
    /// pour qu'il récupère les captures d'écran du bon jeu. Ne remplace jamais un choix fait par l'utilisateur.
    /// </summary>
    public static class SeleneHints
    {
        static readonly ILogger logger = LogManager.GetLogger();
        public const string SeleneId = "cd424c29-97f4-4dd0-aa66-4d8e01cc8724";

        public static void Apply(string extensionsDataDir, Dictionary<Guid, string> igdbIds)
        {
            var dir = Path.Combine(extensionsDataDir, SeleneId);
            if (!Directory.Exists(dir) || igdbIds.Count == 0) return;
            var file = Path.Combine(dir, "media-sources.json");
            try
            {
                var root = File.Exists(file) ? JObject.Parse(File.ReadAllText(file)) : new JObject();
                var changed = new List<Guid>();
                foreach (var kv in igdbIds)
                {
                    var key = kv.Key.ToString();
                    var entry = root[key] as JObject;
                    if (entry == null)
                    {
                        root[key] = new JObject { { "Source", "igdb" }, { "SteamId", null }, { "IgdbId", kv.Value } };
                        changed.Add(kv.Key);
                    }
                    else
                    {
                        // Choix existant : on ne complète que s'il vise IGDB (ou automatique) sans id.
                        var src = (string)entry["Source"];
                        var cur = entry["IgdbId"];
                        var steam = entry["SteamId"];
                        bool noIgdb = cur == null || cur.Type == JTokenType.Null || string.IsNullOrEmpty((string)cur);
                        bool noSteam = steam == null || steam.Type == JTokenType.Null || string.IsNullOrEmpty((string)steam);
                        if (noIgdb && noSteam && (src == null || src == "igdb" || src == "auto" || src == ""))
                        {
                            entry["Source"] = "igdb";
                            entry["IgdbId"] = kv.Value;
                            changed.Add(kv.Key);
                        }
                    }
                }
                if (changed.Count == 0) return;
                File.WriteAllText(file, root.ToString(Formatting.None));

                // Efface les « rien trouvé » mis en cache pour que Selene réessaie avec le bon id.
                foreach (var id in changed)
                {
                    var shots = Path.Combine(dir, "Media", "Screenshots-v2", id.ToString());
                    var none = Path.Combine(shots, "none.txt");
                    if (File.Exists(none)) File.Delete(none);
                }
                logger.Info("RecompLauncher: IGDB id passed to Selene for " + changed.Count + " game(s).");
            }
            catch (Exception e)
            {
                logger.Warn(e, "RecompLauncher: could not update " + file);
            }
        }
    }
}
