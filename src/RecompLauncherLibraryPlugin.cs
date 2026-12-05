using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;

namespace RecompLauncherLibrary
{
    public class RecompLauncherLibraryPlugin : LibraryPlugin
    {
        static readonly ILogger logger = LogManager.GetLogger();
        public const string PluginGuid = "6f3d2b8a-41c7-4e0b-9a52-7c1e5d93b0a4";
        public const string SourceName = "RecompLauncher";

        readonly RecompLauncherSettingsViewModel settingsVm;
        FileSystemWatcher watcher;
        Timer debounce;
        readonly object syncLock = new object();
        readonly object runLock = new object();
        readonly OfficialArt art;

        public RecompLauncherSettings Settings { get { return settingsVm.Settings; } }

        public override Guid Id { get { return Guid.Parse(PluginGuid); } }
        public override string Name { get { return "RecompLauncher"; } }

        public override string LibraryIcon
        {
            get { return Path.Combine(Path.GetDirectoryName(typeof(RecompLauncherLibraryPlugin).Assembly.Location), "icon.png"); }
        }

        public override LibraryClient Client { get { return new RecompLauncherClient(this); } }

        public RecompLauncherLibraryPlugin(IPlayniteAPI api) : base(api)
        {
            try { Loc.Init(api.ApplicationSettings.Language); } catch { Loc.Init(null); }
            settingsVm = new RecompLauncherSettingsViewModel(this);
            art = new OfficialArt(GetPluginUserDataPath());
            Properties = new LibraryPluginProperties { HasSettings = true, CanShutdownClient = false };
        }

        public string LauncherExe { get { return RecompLibraryReader.FindLauncherExe(Settings.LauncherPath); } }

        // ------------------------------------------------------------------ Import

        public override IEnumerable<GameMetadata> GetGames(LibraryGetGamesArgs args)
        {
            var catalog = SafeCatalog();
            return RecompLibraryReader.ReadInstalled().Select(g => BuildMetadata(g, catalog)).ToList();
        }

        Dictionary<string, RecompCatalogEntry> SafeCatalog()
        {
            try { return RecompLibraryReader.ReadCatalog(); }
            catch (Exception e)
            {
                logger.Warn(e, "RecompLauncher: catalog unreadable, importing without extended metadata.");
                return new Dictionary<string, RecompCatalogEntry>();
            }
        }

        GameMetadata BuildMetadata(RecompGame g, Dictionary<string, RecompCatalogEntry> catalog)
        {
            RecompCatalogEntry c;
            catalog.TryGetValue(g.Id, out c);

            var meta = new GameMetadata
            {
                GameId = g.Id,
                Name = g.Name,
                Source = new MetadataNameProperty(SourceName),
                Platforms = new HashSet<MetadataProperty> { new MetadataSpecProperty("pc_windows") },
                InstallDirectory = g.InstallPath,
                IsInstalled = g.IsInstalled,
                Version = g.Version,
                Playtime = g.PlayedSecs > 0 ? (ulong)g.PlayedSecs : 0,
                Links = new List<Link>(),
                Tags = new HashSet<MetadataProperty>(),
            };
            if (g.Size > 0) meta.InstallSize = (ulong)g.Size;
            if (g.LastPlayed > 0) meta.LastActivity = FromUnix(g.LastPlayed);
            if (Settings.AddRecompTag) meta.Tags.Add(new MetadataNameProperty("Recomp"));
            if (!string.IsNullOrEmpty(g.Repo)) meta.Links.Add(new Link("GitHub", "https://github.com/" + g.Repo));

            // Icône : officielle du catalogue, sinon celle en cache chez RecompLauncher, sinon l'exe.
            var localIcon = RecompLibraryReader.FindLocalIcon(g.Id);
            if (c != null && !string.IsNullOrEmpty(c.Icon)) meta.Icon = new MetadataFile(c.Icon);
            else if (localIcon != null) meta.Icon = new MetadataFile(localIcon);
            else if (g.ExePath != null && File.Exists(g.ExePath)) meta.Icon = new MetadataFile(g.ExePath);

            if (c != null)
            {
                if (Settings.UseOriginalGameTitle && !string.IsNullOrWhiteSpace(c.GameTitle)) meta.Name = c.GameTitle;

                meta.Description = BuildDescription(g, c);
                var cover = !string.IsNullOrEmpty(c.Cover) ? c.Cover : c.Grid;
                if (!string.IsNullOrEmpty(cover)) meta.CoverImage = new MetadataFile(cover);
                if (!string.IsNullOrEmpty(c.Hero)) meta.BackgroundImage = new MetadataFile(c.Hero);

                if (c.Genres.Count > 0) meta.Genres = new HashSet<MetadataProperty>(c.Genres.Select(x => (MetadataProperty)new MetadataNameProperty(x)));
                if (c.Modes.Count > 0) meta.Features = new HashSet<MetadataProperty>(c.Modes.Select(x => (MetadataProperty)new MetadataNameProperty(x)));
                foreach (var t in c.Tags) meta.Tags.Add(new MetadataNameProperty(t));
                if (!string.IsNullOrWhiteSpace(c.Series)) meta.Series = new HashSet<MetadataProperty> { new MetadataNameProperty(c.Series) };

                var devs = new HashSet<MetadataProperty>();
                if (!string.IsNullOrWhiteSpace(c.Author)) devs.Add(new MetadataNameProperty(c.Author));
                if (!string.IsNullOrWhiteSpace(c.OriginalDeveloper))
                    foreach (var d in c.OriginalDeveloper.Split(',')) if (d.Trim().Length > 0) devs.Add(new MetadataNameProperty(d.Trim()));
                if (devs.Count > 0) meta.Developers = devs;
                if (!string.IsNullOrWhiteSpace(c.OriginalPublisher))
                    meta.Publishers = new HashSet<MetadataProperty> { new MetadataNameProperty(c.OriginalPublisher) };

                DateTime rel;
                if (!string.IsNullOrEmpty(c.Released) && DateTime.TryParse(c.Released, out rel)) meta.ReleaseDate = new ReleaseDate(rel);
                if (c.Rating.HasValue) meta.CriticScore = c.Rating.Value;
                if (!string.IsNullOrEmpty(c.IgdbUrl)) meta.Links.Add(new Link("IGDB", c.IgdbUrl));
            }
            return meta;
        }

        static string Html(string s) { return System.Net.WebUtility.HtmlEncode(s ?? ""); }

        static string BuildDescription(RecompGame g, RecompCatalogEntry c)
        {
            var sb = new System.Text.StringBuilder();
            if (!string.IsNullOrWhiteSpace(c.Blurb)) sb.Append("<p><b>").Append(Html(c.Blurb)).Append("</b></p>");
            if (!string.IsNullOrWhiteSpace(c.Description))
                foreach (var para in c.Description.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
                    sb.Append("<p>").Append(Html(para).Replace("\n", "<br>")).Append("</p>");
            if (c.Features.Count > 0)
            {
                sb.Append("<h3>").Append(Html(Loc.T("DescFeatures"))).Append("</h3><ul>");
                foreach (var f in c.Features) sb.Append("<li>").Append(Html(f)).Append("</li>");
                sb.Append("</ul>");
            }
            if (!string.IsNullOrWhiteSpace(c.Needs)) sb.Append("<p><i>").Append(Html(Loc.T("DescNeeds", c.Needs))).Append("</i></p>");
            var info = new List<string>();
            if (!string.IsNullOrEmpty(c.Author)) info.Add(Html(Loc.T("DescBy", c.Author)));
            if (c.OriginalPlatforms.Count > 0) info.Add(Html(Loc.T("DescOrigin", string.Join(", ", c.OriginalPlatforms))));
            if (!string.IsNullOrEmpty(c.License)) info.Add(Html(Loc.T("DescLicense", c.License)));
            if (info.Count > 0) sb.Append("<p><small>").Append(string.Join(" · ", info)).Append("</small></p>");
            return sb.ToString();
        }

        static DateTime FromUnix(long secs)
        {
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(secs).ToLocalTime();
        }

        // ------------------------------------------------------------------ Synchronisation automatique

        public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
        {
            ConfigureWatcher();
            // Rattrape ce qui a changé pendant que Playnite était fermé (même si « MAJ de la bibliothèque au démarrage » est désactivé).
            ScheduleSync(1500);
        }

        public override void OnApplicationStopped(OnApplicationStoppedEventArgs args)
        {
            StopWatcher();
        }

        public void OnSettingsChanged()
        {
            ConfigureWatcher();
            ScheduleSync(500); // applique tout de suite un changement de réglage de titre
        }

        void ConfigureWatcher()
        {
            StopWatcher();
            if (!Settings.AutoSync) return;
            var dir = RecompLibraryReader.DataDir;
            if (!Directory.Exists(dir))
            {
                logger.Info("RecompLauncher: data folder not found (" + dir + "), watcher disabled.");
                return;
            }
            watcher = new FileSystemWatcher(dir, "library.json")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                IncludeSubdirectories = false
            };
            FileSystemEventHandler h = (s, e) => ScheduleSync(2000);
            watcher.Changed += h;
            watcher.Created += h;
            watcher.Renamed += (s, e) => ScheduleSync(2000);
            watcher.EnableRaisingEvents = true;
        }

        void StopWatcher()
        {
            if (watcher != null)
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
                watcher = null;
            }
        }

        void ScheduleSync(int delayMs)
        {
            lock (syncLock)
            {
                if (debounce == null) debounce = new Timer(_ => RunSync(false), null, delayMs, Timeout.Infinite);
                else debounce.Change(delayMs, Timeout.Infinite);
            }
        }

        void RunSync(bool notify)
        {
            lock (runLock)
            {
                List<RecompGame> games;
                Dictionary<string, RecompCatalogEntry> catalog;
                Dictionary<string, List<ArtFile>> arts;
                try
                {
                    games = RecompLibraryReader.ReadInstalled();
                    catalog = SafeCatalog();
                    // Téléchargements hors du thread UI.
                    arts = Settings.OfficialArt ? art.Prepare(games, catalog) : new Dictionary<string, List<ArtFile>>();
                }
                catch (Exception e)
                {
                    logger.Error(e, "RecompLauncher: cannot read library.json.");
                    return;
                }

                try
                {
                    PlayniteApi.MainView.UIDispatcher.Invoke(new Action(() => ApplySync(games, catalog, arts, notify)));
                }
                catch (Exception e)
                {
                    logger.Error(e, "RecompLauncher: sync failed.");
                }
            }
        }

        string ExtraMetadataDir(Guid gameId)
        {
            return Path.Combine(PlayniteApi.Paths.ConfigurationPath, "ExtraMetadata", "games", gameId.ToString());
        }

        /// <summary>Applique jaquette portrait, icône et logo officiels (une fois par image ; réappliqué si le catalogue change).</summary>
        int ApplyOfficialArt(List<Game> ours, Dictionary<string, List<ArtFile>> arts)
        {
            var db = PlayniteApi.Database;
            int count = 0;
            foreach (var game in ours)
            {
                List<ArtFile> list;
                if (!arts.TryGetValue(game.GameId, out list)) continue;
                bool changed = false;
                foreach (var a in list)
                {
                    try
                    {
                        if (a.Kind == "logo")
                        {
                            var logo = Path.Combine(ExtraMetadataDir(game.Id), "Logo.png");
                            if (art.IsApplied(game.Id, a) && File.Exists(logo)) continue;
                            Directory.CreateDirectory(Path.GetDirectoryName(logo));
                            File.Copy(a.LocalPath, logo, true);
                        }
                        else
                        {
                            var current = a.Kind == "cover" ? game.CoverImage : game.Icon;
                            if (art.IsApplied(game.Id, a) && !string.IsNullOrEmpty(current)) continue;
                            var added = db.AddFile(a.LocalPath, game.Id);
                            if (string.IsNullOrEmpty(added)) continue;
                            if (a.Kind == "cover") game.CoverImage = added; else game.Icon = added;
                            changed = true;
                            if (!string.IsNullOrEmpty(current) && current != added && !current.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                            {
                                try { db.RemoveFile(current); } catch { }
                            }
                        }
                        art.MarkApplied(game.Id, a);
                        count++;
                    }
                    catch (Exception e)
                    {
                        logger.Warn(e, "RecompLauncher: official '" + a.Kind + "' artwork not applied to " + game.Name);
                    }
                }
                if (changed) db.Games.Update(game);
            }
            art.Save();
            return count;
        }

        void ApplySync(List<RecompGame> games, Dictionary<string, RecompCatalogEntry> catalog, Dictionary<string, List<ArtFile>> arts, bool notify)
        {
            var db = PlayniteApi.Database;
            var mine = db.Games.Where(x => x.PluginId == Id).ToList();
            var byId = mine.GroupBy(x => x.GameId).ToDictionary(x => x.Key, x => x.First());
            var ids = new HashSet<string>(games.Select(x => x.Id));
            var added = new List<string>();
            var merged = new List<string>();
            int updated = 0;

            using (db.BufferedUpdate())
            {
                foreach (var g in games)
                {
                    Game existing;
                    if (byId.TryGetValue(g.Id, out existing))
                    {
                        bool changed = false;
                        if (existing.IsInstalled != g.IsInstalled) { existing.IsInstalled = g.IsInstalled; changed = true; }
                        if (!string.Equals(existing.InstallDirectory, g.InstallPath, StringComparison.OrdinalIgnoreCase)) { existing.InstallDirectory = g.InstallPath; changed = true; }
                        if (!string.Equals(existing.Version, g.Version)) { existing.Version = g.Version; changed = true; }

                        // Titre : bascule entre nom du recomp et titre original selon le réglage,
                        // sans toucher aux jeux renommés à la main.
                        RecompCatalogEntry c;
                        if (catalog.TryGetValue(g.Id, out c) && !string.IsNullOrWhiteSpace(c.GameTitle))
                        {
                            var from = Settings.UseOriginalGameTitle ? g.Name : c.GameTitle;
                            var to = Settings.UseOriginalGameTitle ? c.GameTitle : g.Name;
                            if (existing.Name == from && from != to) { existing.Name = to; changed = true; }
                        }
                        if (changed) { db.Games.Update(existing); updated++; }
                    }
                    else
                    {
                        if (PlayniteApi.ApplicationSettings.GetGameExcludedFromImport(g.Id, Id)) continue;
                        var imported = db.ImportGame(BuildMetadata(g, catalog), this);
                        if (imported != null) added.Add(imported.Name);
                    }
                }

                // Doublons venant d'autres bibliothèques (ex. raccourci Steam « non-Steam » créé par RecompLauncher).
                if (Settings.MergeDuplicates)
                {
                    var ours = db.Games.Where(x => x.PluginId == Id).ToList();
                    foreach (var g in games)
                    {
                        var target = ours.FirstOrDefault(x => x.GameId == g.Id);
                        if (target == null) continue;
                        RecompCatalogEntry c;
                        catalog.TryGetValue(g.Id, out c);
                        foreach (var dup in FindDuplicates(g, c, games))
                        {
                            MergeInto(target, dup, c);
                            merged.Add(dup.Name);
                        }
                    }
                }

                var current = db.Games.Where(x => x.PluginId == Id).ToList();

                // Images officielles (jaquette portrait, icône, logo).
                if (Settings.OfficialArt) updated += ApplyOfficialArt(current, arts) > 0 ? 1 : 0;

                // Captures d'écran : donne à Selene l'id IGDB exact du jeu original.
                var igdb = new Dictionary<Guid, string>();
                foreach (var game in current)
                {
                    RecompCatalogEntry c;
                    if (catalog.TryGetValue(game.GameId, out c) && !string.IsNullOrEmpty(c.IgdbId)) igdb[game.Id] = c.IgdbId;
                }
                SeleneHints.Apply(Path.Combine(PlayniteApi.Paths.ConfigurationPath, "ExtensionsData"), igdb);

                // Recomps supprimés dans RecompLauncher : marqués comme non installés (l'historique Playnite est conservé).
                foreach (var game in mine)
                {
                    if (!ids.Contains(game.GameId) && game.IsInstalled)
                    {
                        game.IsInstalled = false;
                        db.Games.Update(game);
                        updated++;
                    }
                }
            }

            if (added.Count > 0)
            {
                PlayniteApi.Notifications.Add(new NotificationMessage(
                    "recomplauncher-import-" + DateTime.Now.Ticks,
                    Loc.T("NotifAdded", added.Count, string.Join(", ", added)),
                    NotificationType.Info));
            }
            if (merged.Count > 0)
            {
                PlayniteApi.Notifications.Add(new NotificationMessage(
                    "recomplauncher-merge-" + DateTime.Now.Ticks,
                    Loc.T("NotifMerged", string.Join(", ", merged)),
                    NotificationType.Info));
            }
            if (added.Count == 0 && merged.Count == 0 && notify)
            {
                PlayniteApi.Dialogs.ShowMessage(Loc.T("SyncDone", games.Count, updated), "RecompLauncher");
            }
            logger.Info("RecompLauncher sync: " + added.Count + " added, " + updated + " updated, " + merged.Count + " duplicate(s) merged.");
        }

        // ------------------------------------------------------------------ Doublons

        static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var ch in s.ToLowerInvariant()) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        static bool SamePath(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try
            {
                return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        /// <summary>
        /// Jeux d'autres bibliothèques qui lancent ce recomp :
        /// - une action « recomplauncher.exe --play &lt;id&gt; », ou l'exe / le dossier du recomp ;
        /// - ou un raccourci vers RecompLauncher (dossier ou exe du lanceur) dont le nom correspond au recomp ou au jeu original.
        /// </summary>
        List<Game> FindDuplicates(RecompGame g, RecompCatalogEntry c, List<RecompGame> all)
        {
            var result = new List<Game>();
            var launcher = LauncherExe;
            var launcherDir = launcher != null ? Path.GetDirectoryName(launcher) : null;
            var names = new HashSet<string> { Norm(g.Name) };
            if (c != null) { names.Add(Norm(c.GameTitle)); names.Add(Norm(c.GameName)); }
            names.Remove("");
            var playArg = new System.Text.RegularExpressions.Regex(@"--play\s+""?([^""\s]+)""?");

            foreach (var game in PlayniteApi.Database.Games.Where(x => x.PluginId != Id).ToList())
            {
                bool pointsToThisRecomp = false;
                bool pointsToLauncher = SamePath(game.InstallDirectory, launcherDir);
                bool playsOtherRecomp = false;

                if (SamePath(game.InstallDirectory, g.InstallPath)) pointsToThisRecomp = true;
                if (game.GameActions != null)
                {
                    foreach (var a in game.GameActions)
                    {
                        if (a == null) continue;
                        if (SamePath(a.Path, g.ExePath)) pointsToThisRecomp = true;
                        if (SamePath(a.Path, launcher) || (a.Path ?? "").EndsWith("recomplauncher.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            pointsToLauncher = true;
                            var m = playArg.Match(a.Arguments ?? "");
                            if (m.Success)
                            {
                                if (m.Groups[1].Value == g.Id) pointsToThisRecomp = true;
                                else if (all.Any(r => r.Id == m.Groups[1].Value)) playsOtherRecomp = true;
                            }
                        }
                    }
                }

                if (playsOtherRecomp) continue;
                if (pointsToThisRecomp || (pointsToLauncher && names.Contains(Norm(game.Name))))
                {
                    result.Add(game);
                }
            }
            return result;
        }

        /// <summary>Reprend les images, le temps de jeu et les statuts du doublon, puis le supprime et l'exclut de son import.</summary>
        void MergeInto(Game target, Game dup, RecompCatalogEntry c)
        {
            var db = PlayniteApi.Database;
            logger.Info("RecompLauncher: merging duplicate '" + dup.Name + "' (" + dup.PluginId + "/" + dup.GameId + ") into '" + target.Name + "'.");

            // Jaquette, icône et logo : les images officielles priment (si l'option est active et qu'elles existent).
            bool official = Settings.OfficialArt && c != null;
            if (!official || string.IsNullOrEmpty(c.Cover))
            {
                var cover = CopyDbFile(dup.CoverImage, target.Id);
                if (cover != null) target.CoverImage = cover;
            }
            // Fond : repris du doublon (les fichiers sont copiés avant sa suppression).
            var bg = CopyDbFile(dup.BackgroundImage, target.Id);
            if (bg != null) target.BackgroundImage = bg;
            bool skipLogo = official && !string.IsNullOrEmpty(c.Logo);

            // Captures, fond « héros » et vignettes déjà récupérés par Selene pour le doublon.
            try
            {
                var selene = Path.Combine(PlayniteApi.Paths.ConfigurationPath, "ExtensionsData", SeleneHints.SeleneId, "Media");
                var shotsFrom = Path.Combine(selene, "Screenshots-v2", dup.Id.ToString());
                var shotsTo = Path.Combine(selene, "Screenshots-v2", target.Id.ToString());
                if (File.Exists(Path.Combine(shotsFrom, "done.txt")) && !File.Exists(Path.Combine(shotsTo, "done.txt")))
                {
                    if (Directory.Exists(shotsTo)) Directory.Delete(shotsTo, true);
                    Directory.CreateDirectory(shotsTo);
                    foreach (var f in Directory.GetFiles(shotsFrom)) File.Copy(f, Path.Combine(shotsTo, Path.GetFileName(f)));
                }
                foreach (var sub in new[] { "Hero", "Square" })
                {
                    var d = Path.Combine(selene, sub);
                    if (!Directory.Exists(d)) continue;
                    foreach (var f in Directory.GetFiles(d, dup.Id + ".*"))
                    {
                        var to = Path.Combine(d, target.Id + Path.GetExtension(f));
                        if (!File.Exists(to)) File.Copy(f, to);
                    }
                }
            }
            catch (Exception e) { logger.Warn(e, "RecompLauncher: could not copy Selene media."); }

            // Logo & co (ExtraMetadata utilisé par les thèmes) : copiés s'ils manquent chez nous.
            try
            {
                var extraRoot = Path.Combine(PlayniteApi.Paths.ConfigurationPath, "ExtraMetadata", "games");
                var src = Path.Combine(extraRoot, dup.Id.ToString());
                var dst = Path.Combine(extraRoot, target.Id.ToString());
                if (Directory.Exists(src))
                {
                    foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                    {
                        var to = Path.Combine(dst, file.Substring(src.Length).TrimStart('\\'));
                        if (File.Exists(to)) continue;
                        if (skipLogo && Path.GetFileNameWithoutExtension(file).Equals("Logo", StringComparison.OrdinalIgnoreCase)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(to));
                        File.Copy(file, to);
                    }
                }
            }
            catch (Exception e) { logger.Warn(e, "RecompLauncher: could not copy extra metadata."); }

            // Temps de jeu, nombre de parties, dernière activité, favoris…
            target.Playtime += dup.Playtime;
            target.PlayCount += dup.PlayCount;
            if (dup.LastActivity.HasValue && (!target.LastActivity.HasValue || dup.LastActivity > target.LastActivity))
                target.LastActivity = dup.LastActivity;
            if (dup.Favorite) target.Favorite = true;
            if (dup.UserScore.HasValue && !target.UserScore.HasValue) target.UserScore = dup.UserScore;
            if (string.IsNullOrEmpty(target.Notes) && !string.IsNullOrEmpty(dup.Notes)) target.Notes = dup.Notes;
            if (dup.CategoryIds != null && dup.CategoryIds.Count > 0)
            {
                if (target.CategoryIds == null) target.CategoryIds = new List<Guid>();
                foreach (var id in dup.CategoryIds) if (!target.CategoryIds.Contains(id)) target.CategoryIds.Add(id);
            }
            db.Games.Update(target);

            // Exclusion : l'autre bibliothèque ne le réimportera plus.
            if (dup.PluginId != Guid.Empty && !string.IsNullOrEmpty(dup.GameId))
            {
                var lib = PlayniteApi.Addons.Plugins.OfType<LibraryPlugin>().FirstOrDefault(p => p.Id == dup.PluginId);
                var exclusion = new Playnite.ImportExclusionItem(dup.GameId, dup.Name, dup.PluginId, lib != null ? lib.Name : "");
                if (!db.ImportExclusions.Any(x => x.GameId == dup.GameId && x.LibraryId == dup.PluginId)) db.ImportExclusions.Add(exclusion);
            }
            db.Games.Remove(dup);
        }

        string CopyDbFile(string dbPath, Guid targetId)
        {
            if (string.IsNullOrEmpty(dbPath)) return null;
            try
            {
                if (dbPath.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null;
                var full = PlayniteApi.Database.GetFullFilePath(dbPath);
                if (!File.Exists(full)) return null;
                return PlayniteApi.Database.AddFile(full, targetId);
            }
            catch (Exception e)
            {
                logger.Warn(e, "RecompLauncher: could not copy image " + dbPath);
                return null;
            }
        }

        // ------------------------------------------------------------------ Lancement / installation

        public override IEnumerable<PlayController> GetPlayActions(GetPlayActionsArgs args)
        {
            if (args.Game.PluginId != Id) yield break;
            var game = FindRecomp(args.Game.GameId);
            var installDir = game != null ? game.InstallPath : args.Game.InstallDirectory;
            var launcher = LauncherExe;

            if (Settings.LaunchThroughRecompLauncher && launcher != null)
            {
                yield return new AutomaticPlayController(args.Game)
                {
                    Name = Loc.T("PlayVia"),
                    Type = AutomaticPlayActionType.File,
                    Path = launcher,
                    Arguments = "--play \"" + args.Game.GameId + "\"",
                    WorkingDir = Path.GetDirectoryName(launcher),
                    // Le jeu est lancé par RecompLauncher : on suit les processus qui tournent depuis le dossier du recomp.
                    TrackingMode = TrackingMode.Directory,
                    TrackingPath = installDir,
                    InitialTrackingDelay = 2
                };
            }
            else if (game != null && game.ExePath != null)
            {
                yield return new AutomaticPlayController(args.Game)
                {
                    Name = Loc.T("Play"),
                    Type = AutomaticPlayActionType.File,
                    Path = game.ExePath,
                    Arguments = game.Args ?? "",
                    WorkingDir = Path.GetDirectoryName(game.ExePath),
                    TrackingMode = TrackingMode.Default
                };
            }
            else
            {
                PlayniteApi.Dialogs.ShowErrorMessage(Loc.T("ErrNoLaunch", args.Game.Name), "RecompLauncher");
            }
        }

        public override IEnumerable<InstallController> GetInstallActions(GetInstallActionsArgs args)
        {
            if (args.Game.PluginId != Id) yield break;
            yield return new RecompInstallController(args.Game, this);
        }

        public override IEnumerable<UninstallController> GetUninstallActions(GetUninstallActionsArgs args)
        {
            if (args.Game.PluginId != Id) yield break;
            yield return new RecompUninstallController(args.Game, this);
        }

        public RecompGame FindRecomp(string id)
        {
            try { return RecompLibraryReader.ReadInstalled().FirstOrDefault(x => x.Id == id); }
            catch (Exception e) { logger.Error(e, "RecompLauncher: cannot read library.json."); return null; }
        }

        public void OpenLauncher()
        {
            var exe = LauncherExe;
            if (exe == null)
            {
                PlayniteApi.Dialogs.ShowErrorMessage(Loc.T("ErrNoLauncher"), "RecompLauncher");
                return;
            }
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true });
        }

        // ------------------------------------------------------------------ Menus

        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs args)
        {
            yield return new MainMenuItem
            {
                MenuSection = "@RecompLauncher",
                Description = Loc.T("MenuSync"),
                Action = a => Task.Run(() => RunSync(true))
            };
            yield return new MainMenuItem
            {
                MenuSection = "@RecompLauncher",
                Description = Loc.T("MenuOpen"),
                Action = a => OpenLauncher()
            };
        }

        public override IEnumerable<GameMenuItem> GetGameMenuItems(GetGameMenuItemsArgs args)
        {
            if (args.Games.Count != 1 || args.Games[0].PluginId != Id) yield break;
            var game = args.Games[0];
            yield return new GameMenuItem
            {
                MenuSection = "RecompLauncher",
                Description = Loc.T("MenuOpen"),
                Action = a => OpenLauncher()
            };
            yield return new GameMenuItem
            {
                MenuSection = "RecompLauncher",
                Description = Loc.T("MenuFolder"),
                Action = a =>
                {
                    if (!string.IsNullOrEmpty(game.InstallDirectory) && Directory.Exists(game.InstallDirectory))
                        Process.Start(new ProcessStartInfo(game.InstallDirectory) { UseShellExecute = true });
                }
            };
        }

        // ------------------------------------------------------------------ Réglages

        public override ISettings GetSettings(bool firstRunSettings) { return settingsVm; }
        public override UserControl GetSettingsView(bool firstRunSettings) { return new RecompLauncherSettingsView(settingsVm); }

        public override void Dispose()
        {
            StopWatcher();
            if (debounce != null) debounce.Dispose();
            base.Dispose();
        }
    }

    public class RecompLauncherClient : LibraryClient
    {
        readonly RecompLauncherLibraryPlugin plugin;
        public RecompLauncherClient(RecompLauncherLibraryPlugin plugin) { this.plugin = plugin; }
        public override string Icon { get { return plugin.LibraryIcon; } }
        public override bool IsInstalled { get { return plugin.LauncherExe != null; } }
        public override void Open() { plugin.OpenLauncher(); }
    }

    /// <summary>« Installer » : ouvre RecompLauncher et attend que le recomp y soit installé.</summary>
    public class RecompInstallController : InstallController
    {
        readonly RecompLauncherLibraryPlugin plugin;
        readonly CancellationTokenSource cts = new CancellationTokenSource();

        public RecompInstallController(Game game, RecompLauncherLibraryPlugin plugin) : base(game)
        {
            this.plugin = plugin;
            Name = Loc.T("Install");
        }

        public override void Install(InstallActionArgs args)
        {
            plugin.OpenLauncher();
            var id = Game.GameId;
            Task.Run(async () =>
            {
                while (!cts.IsCancellationRequested)
                {
                    await Task.Delay(3000);
                    var g = plugin.FindRecomp(id);
                    if (g != null && g.IsInstalled && g.ExePath != null && File.Exists(g.ExePath))
                    {
                        InvokeOnInstalled(new GameInstalledEventArgs(new GameInstallationData { InstallDirectory = g.InstallPath }));
                        return;
                    }
                }
            });
        }

        public override void Dispose() { cts.Cancel(); }
    }

    /// <summary>« Désinstaller » : ouvre RecompLauncher (c'est lui qui supprime) et attend la disparition du recomp.</summary>
    public class RecompUninstallController : UninstallController
    {
        readonly RecompLauncherLibraryPlugin plugin;
        readonly CancellationTokenSource cts = new CancellationTokenSource();

        public RecompUninstallController(Game game, RecompLauncherLibraryPlugin plugin) : base(game)
        {
            this.plugin = plugin;
            Name = Loc.T("Uninstall");
        }

        public override void Uninstall(UninstallActionArgs args)
        {
            plugin.OpenLauncher();
            var id = Game.GameId;
            Task.Run(async () =>
            {
                while (!cts.IsCancellationRequested)
                {
                    await Task.Delay(3000);
                    var g = plugin.FindRecomp(id);
                    if (g == null || !g.IsInstalled)
                    {
                        InvokeOnUninstalled();
                        return;
                    }
                }
            });
        }

        public override void Dispose() { cts.Cancel(); }
    }
}
