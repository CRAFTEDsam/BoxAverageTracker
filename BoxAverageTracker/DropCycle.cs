using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxAverageTracker
{
    // One powerup in the drop cycle panel.
    public class DropCycleEntry
    {
        public string Name { get; set; }
        public Brush Color { get; set; }
        public double Opacity { get; set; }
    }

    // Drop Cycle panel.
    //
    // Reads the live status file written by scripts/t5/cycle_tracker.gsc
    // (Plutonium T5). That script only publishes what a player can work out
    // on their own: drops they saw, visible conditions (power, Quick Revive in
    // solo, box moved, fire sale active, Death Machine active, someone down)
    // and the game's documented drop rules. It never exposes the game's hidden
    // cycle order, so this panel shows no information the player could not
    // track by hand.
    public partial class MainWindow
    {
        private const string DropCycleFileName = "cycle_tracker_live.txt";

        // Display order and readable names for the powerups.
        private static readonly string[] DropCycleOrder =
        {
            "insta_kill", "double_points", "full_ammo", "nuke",
            "carpenter", "fire_sale", "minigun", "all_revive"
        };

        private static readonly Dictionary<string, string> DropCycleNames = new Dictionary<string, string>
        {
            { "insta_kill", "Insta-Kill" },
            { "double_points", "Double Points" },
            { "full_ammo", "Max Ammo" },
            { "nuke", "Nuke" },
            { "carpenter", "Carpenter" },
            { "fire_sale", "Fire Sale" },
            { "minigun", "Death Machine" },
            { "all_revive", "Revive All" },
        };

        private static readonly Brush DropNextBrush = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromRgb(140, 255, 140)));
        private static readonly Brush DropLaterBrush = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 155, 50)));
        private static readonly Brush DropUsedBrush = Freeze(new SolidColorBrush(System.Windows.Media.Color.FromRgb(160, 160, 160)));

        private static Brush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }

        // "Drop cycle : ..." fonts
        public static DependencyProperty DropCycleFontFamilyProperty = DependencyProperty.Register("DropCycleFontFamily", typeof(FontFamily), typeof(MainWindow), new PropertyMetadata(new FontFamily(), SaveApplicationConfig));
        public static DependencyProperty DropCycleForegroundProperty = DependencyProperty.Register("DropCycleForeground", typeof(Brush), typeof(MainWindow), new PropertyMetadata(Brushes.White, SaveApplicationConfig));
        public static DependencyProperty DropCycleSizeProperty = DependencyProperty.Register("DropCycleSize", typeof(float), typeof(MainWindow), new PropertyMetadata(25f, SaveApplicationConfig));
        public static DependencyProperty DropCycleFontWeightProperty = DependencyProperty.Register("DropCycleFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty DropCycleFontStyleProperty = DependencyProperty.Register("DropCycleFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        // data
        public static DependencyProperty ShowDropCycleProperty = DependencyProperty.Register("ShowDropCycle", typeof(bool), typeof(MainWindow), new PropertyMetadata(false, SaveApplicationConfig));
        public static DependencyProperty DropCycleStatusProperty = DependencyProperty.Register("DropCycleStatus", typeof(string), typeof(MainWindow), new PropertyMetadata("waiting for cycle_tracker.gsc"));
        public static DependencyProperty DropCycleRoundDropsProperty = DependencyProperty.Register("DropCycleRoundDrops", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
        public static DependencyProperty DropCycleEntriesProperty = DependencyProperty.Register("DropCycleEntries", typeof(ObservableCollection<DropCycleEntry>), typeof(MainWindow), new PropertyMetadata(new ObservableCollection<DropCycleEntry>()));

        public FontFamily DropCycleFontFamily
        {
            get => (FontFamily)GetValue(DropCycleFontFamilyProperty);
            set => SetValue(DropCycleFontFamilyProperty, value);
        }
        public Brush DropCycleForeground
        {
            get => (Brush)GetValue(DropCycleForegroundProperty);
            set => SetValue(DropCycleForegroundProperty, value);
        }
        public FontWeight DropCycleFontWeight
        {
            get => (FontWeight)GetValue(DropCycleFontWeightProperty);
            set => SetValue(DropCycleFontWeightProperty, value);
        }
        public FontStyle DropCycleFontStyle
        {
            get => (FontStyle)GetValue(DropCycleFontStyleProperty);
            set => SetValue(DropCycleFontStyleProperty, value);
        }
        public float DropCycleSize
        {
            get => (float)GetValue(DropCycleSizeProperty);
            set => SetValue(DropCycleSizeProperty, value);
        }

        public bool ShowDropCycle
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(ShowDropCycleProperty));
            set => Dispatcher.Invoke(() => SetValue(ShowDropCycleProperty, value));
        }
        public string DropCycleStatus
        {
            get => Dispatcher.Invoke(() => (string)GetValue(DropCycleStatusProperty));
            set => Dispatcher.Invoke(() => SetValue(DropCycleStatusProperty, value));
        }
        public string DropCycleRoundDrops
        {
            get => Dispatcher.Invoke(() => (string)GetValue(DropCycleRoundDropsProperty));
            set => Dispatcher.Invoke(() => SetValue(DropCycleRoundDropsProperty, value));
        }
        public ObservableCollection<DropCycleEntry> DropCycleEntries
        {
            get => Dispatcher.Invoke(() => (ObservableCollection<DropCycleEntry>)GetValue(DropCycleEntriesProperty));
            set => Dispatcher.Invoke(() => SetValue(DropCycleEntriesProperty, value));
        }

        // Where Plutonium T5 keeps GSC fs_* files. Can be overridden with
        // "DropCycleFile=" in ApplicationConfig.txt.
        private string m_DropCycleFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Plutonium", "storage", "t5", "scriptdata", DropCycleFileName);

        private DateTime m_DropCycleLastWrite = DateTime.MinValue;
        private bool m_DropCycleShowingGame = false;

        private void SetDropCycleFont(object sender, RoutedEventArgs e)
        {
            var color = (DropCycleForeground as SolidColorBrush).Color;
            System.Drawing.FontStyle fontStyle = System.Drawing.FontStyle.Regular;

            if (DropCycleFontStyle == FontStyles.Italic) fontStyle = System.Drawing.FontStyle.Italic;
            if (DropCycleFontWeight == FontWeights.Bold) fontStyle |= System.Drawing.FontStyle.Bold;

            var fontDialog = new System.Windows.Forms.FontDialog()
            {
                AllowVerticalFonts = false,
                MinSize = 0,
                MaxSize = 0,
                Font = new System.Drawing.Font(DropCycleFontFamily.Source, DropCycleSize, fontStyle),
                Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
                ShowColor = true,
            };

            if (fontDialog.ShowDialog() != System.Windows.Forms.DialogResult.Cancel)
            {
                DropCycleFontFamily = new FontFamily(fontDialog.Font.FontFamily.Name);
                DropCycleForeground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(fontDialog.Color.R, fontDialog.Color.G, fontDialog.Color.B));
                DropCycleSize = fontDialog.Font.Size;
                DropCycleFontStyle = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Italic) ? FontStyles.Italic : FontStyles.Normal;
                DropCycleFontWeight = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Bold) ? FontWeights.Bold : FontWeights.Regular;
            }
        }

        private void ToggleShowDropCycle(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) ShowDropCycle = menuItem.IsChecked;
        }

        // Called from LoadApplicationConfig.
        private void LoadDropCycleConfig(string[] fileText, string fallbackFont, string fallbackColor, string fallbackSize)
        {
            DropCycleFontFamily = new FontFamily(GetConfigValue(fileText, "DropCycleFont", fallbackFont));
            DropCycleForeground = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(GetConfigValue(fileText, "DropCycleColor", fallbackColor)));
            DropCycleSize = float.Parse(GetConfigValue(fileText, "DropCycleSize", fallbackSize));
            DropCycleFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(GetConfigValue(fileText, "DropCycleStyle", "Normal"));
            DropCycleFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(GetConfigValue(fileText, "DropCycleWeight", "Normal"));
            ShowDropCycle = bool.Parse(GetConfigValue(fileText, "ShowDropCycle", "False"));

            string customPath = GetConfigValue(fileText, "DropCycleFile", "");
            if (!string.IsNullOrWhiteSpace(customPath))
            {
                m_DropCycleFilePath = customPath;
            }
        }

        // Called from SaveApplicationConfig.
        private void SaveDropCycleConfig(StringWriter toWrite)
        {
            toWrite.WriteLine("DropCycleFont=" + DropCycleFontFamily.Source);
            toWrite.WriteLine("DropCycleColor=" + (DropCycleForeground as SolidColorBrush).Color.ToString());
            toWrite.WriteLine("DropCycleSize=" + DropCycleSize);
            toWrite.WriteLine("DropCycleStyle=" + DropCycleFontStyle);
            toWrite.WriteLine("DropCycleWeight=" + DropCycleFontWeight);
            toWrite.WriteLine("ShowDropCycle=" + ShowDropCycle);
            toWrite.WriteLine("DropCycleFile=" + m_DropCycleFilePath);
        }

        // Started from MainWindow_Loaded. Polls the status file a few times a
        // second; reading a small text file is cheap and needs no game access.
        private void StartDropCycleWatcher()
        {
            Task.Run(() =>
            {
                while (true)
                {
                    try
                    {
                        UpdateDropCycle();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(ex);
                    }
                    Thread.Sleep(250);
                }
            });
        }

        private void UpdateDropCycle()
        {
            var process = BoxTracker.m_BlackOpsProcess;
            bool gameRunning = process != null && !process.HasExited;

            if (!gameRunning || !File.Exists(m_DropCycleFilePath))
            {
                m_DropCycleLastWrite = DateTime.MinValue;
                ShowDropCycleWaiting();
                return;
            }

            DateTime lastWrite = File.GetLastWriteTime(m_DropCycleFilePath);

            // A file from before this game process started belongs to an
            // older session.
            DateTime processStart;
            try { processStart = process.StartTime; }
            catch { processStart = DateTime.MinValue; }

            if (lastWrite < processStart)
            {
                ShowDropCycleWaiting();
                return;
            }

            if (lastWrite == m_DropCycleLastWrite)
            {
                return;
            }

            Dictionary<string, string> values = ReadDropCycleFile();
            if (values == null)
            {
                return; // file was being written, try again next tick
            }

            m_DropCycleLastWrite = lastWrite;

            if (!values.TryGetValue("state", out string state) || state != "live")
            {
                ShowDropCycleWaiting();
                return;
            }

            values.TryGetValue("new_cycle_next", out string newCycle);
            switch (newCycle)
            {
                case "YES": DropCycleStatus = "next drop starts a new cycle"; break;
                case "MAYBE": DropCycleStatus = "next drop may start a new cycle"; break;
                default: DropCycleStatus = "next drop is from this cycle"; break;
            }

            values.TryGetValue("round_drops", out string roundDrops);
            DropCycleRoundDrops = (roundDrops ?? "0") + " / 4";

            var entries = new List<DropCycleEntry>();
            foreach (string key in DropCycleOrder.Concat(values.Keys
                .Where(k => k.StartsWith("drop."))
                .Select(k => k.Substring(5))
                .Where(k => !DropCycleOrder.Contains(k))))
            {
                if (!values.TryGetValue("drop." + key, out string dropState))
                {
                    continue;
                }

                string name = DropCycleNames.TryGetValue(key, out string pretty) ? pretty : key;
                switch (dropState)
                {
                    case "next":
                        entries.Add(new DropCycleEntry { Name = name, Color = DropNextBrush, Opacity = 1.0 });
                        break;
                    case "later":
                        entries.Add(new DropCycleEntry { Name = name, Color = DropLaterBrush, Opacity = 1.0 });
                        break;
                    default:
                        entries.Add(new DropCycleEntry { Name = name, Color = DropUsedBrush, Opacity = 0.35 });
                        break;
                }
            }

            DropCycleEntries = new ObservableCollection<DropCycleEntry>(entries);
            m_DropCycleShowingGame = true;
        }

        private void ShowDropCycleWaiting()
        {
            if (!m_DropCycleShowingGame && DropCycleEntries.Count == 0)
            {
                return;
            }

            m_DropCycleShowingGame = false;
            DropCycleStatus = "waiting for cycle_tracker.gsc";
            DropCycleRoundDrops = "";
            DropCycleEntries = new ObservableCollection<DropCycleEntry>();
        }

        // Returns null if the file could not be read right now.
        private Dictionary<string, string> ReadDropCycleFile()
        {
            try
            {
                using (var stream = new FileStream(m_DropCycleFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    var values = new Dictionary<string, string>();
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }

                    // The game writes "state" first; an empty read means we
                    // caught it mid-write.
                    return values.ContainsKey("state") ? values : null;
                }
            }
            catch (IOException)
            {
                return null;
            }
        }
    }
}
