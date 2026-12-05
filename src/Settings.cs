using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Playnite.SDK;
using Playnite.SDK.Data;

namespace RecompLauncherLibrary
{
    public class RecompLauncherSettings
    {
        /// <summary>true : lance via « recomplauncher.exe --play &lt;id&gt; » (réglages, effets, arguments et temps de jeu gérés par RecompLauncher). false : lance directement l'exe du recomp.</summary>
        public bool LaunchThroughRecompLauncher = true;

        /// <summary>Nom du jeu original (« God of War III Remastered ») au lieu du nom du recomp (« SpartanPort »). Appliqué aussi aux jeux existants à chaque synchro (sauf noms modifiés à la main).</summary>
        public bool UseOriginalGameTitle = true;

        /// <summary>Surveille library.json et synchronise Playnite dès qu'un recomp est installé, mis à jour ou supprimé.</summary>
        public bool AutoSync = true;

        /// <summary>Fusionne puis exclut les doublons venant d'autres bibliothèques (ex. raccourci Steam non-Steam vers RecompLauncher).</summary>
        public bool MergeDuplicates = true;

        /// <summary>Jaquette portrait, icône et logo officiels du catalogue RecompLauncher, + id IGDB transmis à Selene pour les captures.</summary>
        public bool OfficialArt = true;

        /// <summary>Ajoute le tag « Recomp » aux jeux importés.</summary>
        public bool AddRecompTag = true;

        /// <summary>Chemin de recomplauncher.exe (vide = détection automatique).</summary>
        public string LauncherPath = "";
    }

    public class RecompLauncherSettingsViewModel : ISettings
    {
        readonly RecompLauncherLibraryPlugin plugin;
        RecompLauncherSettings backup;
        public RecompLauncherSettings Settings;

        public RecompLauncherSettingsViewModel(RecompLauncherLibraryPlugin plugin)
        {
            this.plugin = plugin;
            Settings = plugin.LoadPluginSettings<RecompLauncherSettings>() ?? new RecompLauncherSettings();
        }

        public void BeginEdit() { backup = Serialization.GetClone(Settings); }
        public void CancelEdit() { Settings = backup; }
        public void EndEdit()
        {
            plugin.SavePluginSettings(Settings);
            plugin.OnSettingsChanged();
        }

        public bool VerifySettings(out List<string> errors)
        {
            errors = new List<string>();
            if (!string.IsNullOrWhiteSpace(Settings.LauncherPath) && !System.IO.File.Exists(Settings.LauncherPath))
            {
                errors.Add(Loc.T("ErrPath"));
            }
            return errors.Count == 0;
        }
    }

    /// <summary>Vue des réglages construite en code (pas de XAML à compiler).</summary>
    public class RecompLauncherSettingsView : UserControl
    {
        public RecompLauncherSettingsView(RecompLauncherSettingsViewModel vm)
        {
            var panel = new StackPanel { Margin = new Thickness(20) };

            panel.Children.Add(Check(Loc.T("SetLaunch"),
                vm.Settings.LaunchThroughRecompLauncher, v => vm.Settings.LaunchThroughRecompLauncher = v));
            panel.Children.Add(Check(Loc.T("SetAutoSync"),
                vm.Settings.AutoSync, v => vm.Settings.AutoSync = v));
            panel.Children.Add(Check(Loc.T("SetTitle"),
                vm.Settings.UseOriginalGameTitle, v => vm.Settings.UseOriginalGameTitle = v));
            panel.Children.Add(Check(Loc.T("SetMerge"),
                vm.Settings.MergeDuplicates, v => vm.Settings.MergeDuplicates = v));
            panel.Children.Add(Check(Loc.T("SetArt"),
                vm.Settings.OfficialArt, v => vm.Settings.OfficialArt = v));
            panel.Children.Add(Check(Loc.T("SetTag"),
                vm.Settings.AddRecompTag, v => vm.Settings.AddRecompTag = v));

            panel.Children.Add(new TextBlock { Text = Loc.T("SetPath"), Margin = new Thickness(0, 15, 0, 5) });
            var box = new TextBox { Text = vm.Settings.LauncherPath ?? "" };
            box.TextChanged += (s, e) => vm.Settings.LauncherPath = box.Text;
            panel.Children.Add(box);

            var detected = RecompLibraryReader.FindLauncherExe(null);
            panel.Children.Add(new TextBlock
            {
                Text = Loc.T("SetDetected", detected ?? Loc.T("NotFound"), RecompLibraryReader.LibraryFile),
                Margin = new Thickness(0, 10, 0, 0),
                Opacity = 0.7,
                TextWrapping = TextWrapping.Wrap
            });

            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }

        static CheckBox Check(string text, bool value, System.Action<bool> set)
        {
            var cb = new CheckBox
            {
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                IsChecked = value,
                Margin = new Thickness(0, 0, 0, 10)
            };
            cb.Checked += (s, e) => set(true);
            cb.Unchecked += (s, e) => set(false);
            return cb;
        }
    }
}
