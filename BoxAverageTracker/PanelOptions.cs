using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;

namespace BoxAverageTracker
{
    // Options for the cycle panels (each feature can be turned off from the
    // right-click menu), auto-fitting the window to what is shown, and the
    // weapons chosen for each map (saved when changed from the defaults).
    public partial class MainWindow
    {
        private static DependencyProperty SavedOption(string name, bool value) =>
            DependencyProperty.Register(name, typeof(bool), typeof(MainWindow), new PropertyMetadata(value, OptionChanged));

        public static DependencyProperty AutoFitHeightProperty = SavedOption("AutoFitHeight", true);
        public static DependencyProperty OptBoxLocksProperty = SavedOption("OptBoxLocks", true);
        public static DependencyProperty OptSpecialProperty = SavedOption("OptSpecial", true);
        public static DependencyProperty OptMoonRoundProperty = SavedOption("OptMoonRound", true);
        public static DependencyProperty OptLegendProperty = SavedOption("OptLegend", true);
        public static DependencyProperty OptCheckUpdatesProperty = SavedOption("OptCheckUpdates", true); // UpdateCheck.cs
        public static DependencyProperty OptAlwaysOnTopProperty = SavedOption("OptAlwaysOnTop", true);
        // Call of the Dead: ask "George's or cycle?" for a Death Machine when
        // every player has every perk (only for games where George drops a
        // Death Machine; most play with his Wunderwaffe). Off by default.
        public static DependencyProperty OptAskGeorgeDmProperty = SavedOption("OptAskGeorgeDm", false);
        private volatile bool m_AskGeorgeDm;
        // Evelyn's original layout (her fonts per stat) instead of the panel design.
        public static DependencyProperty ClassicLayoutProperty = SavedOption("ClassicLayout", false);

        // Width the cycle sections wrap at (grows with the cycle font).
        public static DependencyProperty CyclePanelWidthProperty = DependencyProperty.Register("CyclePanelWidth", typeof(double), typeof(MainWindow), new PropertyMetadata(450.0));

        private static readonly (DependencyProperty Prop, string Key)[] PanelOptions =
        {
            (AutoFitHeightProperty, "AutoFitHeight"),
            (OptBoxLocksProperty, "OptBoxLocks"),
            (OptSpecialProperty, "OptSpecial"),
            (OptMoonRoundProperty, "OptMoonRound"),
            (OptLegendProperty, "OptLegend"),
            (OptCheckUpdatesProperty, "OptCheckUpdates"),
            (OptAlwaysOnTopProperty, "OptAlwaysOnTop"),
            (OptAskGeorgeDmProperty, "OptAskGeorgeDm"),
            (ClassicLayoutProperty, "ClassicLayout"),
            (OptDropHistoryProperty, "OptDropHistory"),
            (OptBoxHistoryProperty, "OptBoxHistory"),
        };

        private static void OptionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            SaveApplicationConfig(d, e);
            if (d is MainWindow w)
            {
                if (e.Property == AutoFitHeightProperty) w.ApplyLayoutWidth();
                if (e.Property == AutoFitHeightProperty && (bool)e.NewValue) w.FitWindowHeight();
                if (e.Property == ClassicLayoutProperty) w.ApplyLayoutWidth();
                if (e.Property == OptAlwaysOnTopProperty) w.Topmost = (bool)e.NewValue;
                if (e.Property == OptAskGeorgeDmProperty) w.m_AskGeorgeDm = (bool)e.NewValue;
            }
        }

        public bool AutoFitHeight
        {
            get => (bool)GetValue(AutoFitHeightProperty);
            set => SetValue(AutoFitHeightProperty, value);
        }

        private void LoadPanelOptions(string[] fileText)
        {
            foreach (var (prop, key) in PanelOptions)
            {
                string fallback = prop == ClassicLayoutProperty || prop == OptAskGeorgeDmProperty ? "False" : "True";
                if (bool.TryParse(GetConfigValue(fileText, key, fallback), out bool value)) SetValue(prop, value);
            }
        }

        private void SavePanelOptions(StringWriter toWrite)
        {
            foreach (var (prop, key) in PanelOptions)
            {
                toWrite.WriteLine(key + "=" + (bool)GetValue(prop));
            }
        }

        // ------------------------------------------------------------------
        // Auto-fit: the window's width sets the scale (everything sits in a
        // Viewbox); the height follows the sections that are showing.
        // ------------------------------------------------------------------
        // Default size: legible in the panel style; the height then fits the
        // sections showing. The window still resizes from its edges: dragging
        // the height turns auto-fit off (back on from the menu).
        public const int DefaultWindowWidth = 440;
        public const int DefaultWindowHeight = 800;

        private bool m_Fitting;
        private int m_FittedHeight = -1;

        private void HookAutoFit()
        {
            MinWidth = 200;
            MinHeight = 80;
            ListMaps.SizeChanged += (s, e) => FitWindowHeight();
            SizeChanged += (s, e) =>
            {
                if (e.HeightChanged && AutoFitHeight && m_FittedHeight > 0
                    && Math.Abs(ActualHeight - m_FittedHeight) > 2
                    && System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
                {
                    AutoFitHeight = false; // the player is sizing it by hand
                }
                if (e.WidthChanged) FitWindowHeight();
                if (Flow != null) Flow.TargetSize = new Size(ActualWidth, ActualHeight);
            };

            // The design is laid out at a fixed size (384 wide inside its
            // padding); the window's width zooms it.
            SetValue(CyclePanelWidthProperty, 384.0);
            ApplyLayoutWidth();
        }

        // The panel design is laid out in 384-wide columns (440 with the
        // padding): one column while the height fits itself, and when the
        // window is sized by hand as many columns as suit its shape (up to
        // one per section: a short wide window is a one-row banner). The
        // classic layout takes the width its text needs, as before.
        private void ApplyLayoutWidth()
        {
            if (ListMaps == null || Flow == null) return;
            ListMaps.Width = double.NaN;
            bool classic = (bool)GetValue(ClassicLayoutProperty);
            Flow.ColumnWidth = classic ? double.NaN : 384.0;
            Flow.MaxColumns = classic || AutoFitHeight ? 1 : 6;
            Flow.TargetSize = new Size(Math.Max(1, ActualWidth), Math.Max(1, ActualHeight));
        }

        private void FitWindowHeight()
        {
            if (!AutoFitHeight || m_Fitting) return;
            double naturalWidth = ListMaps.ActualWidth, naturalHeight = ListMaps.ActualHeight;
            if (naturalWidth < 1 || naturalHeight < 1 || ActualWidth < 20) return;

            const double margin = 0;
            double scale = (ActualWidth - margin) / naturalWidth;
            int height = (int)Math.Ceiling(naturalHeight * scale + margin);
            if (Math.Abs(TotalHeight - height) <= 1) return;

            m_Fitting = true;
            m_FittedHeight = height;
            TotalHeight = height;
            m_Fitting = false;
        }

        private void ResetWindowSizeClick(object sender, RoutedEventArgs e)
        {
            TotalWidth = DefaultWindowWidth;
            TotalHeight = DefaultWindowHeight;
            AutoFitHeight = true;
            Dispatcher.BeginInvoke(new Action(FitWindowHeight), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        // ------------------------------------------------------------------
        // Weapons per map: what is counted, displayed and traded is saved
        // for each map once changed, and used instead of the defaults.
        // File: MapWeapons.txt, one line per map and list:
        //   <map>\t<display|notcount|traded>\t<weapon>;<weapon>...
        // ------------------------------------------------------------------
        private const string MapWeaponsFile = "MapWeapons.txt";
        private MapData m_CurrentMapData;

        private static string MapWeaponsPath => Path.Combine(Directory.GetCurrentDirectory(), MapWeaponsFile);

        private static Dictionary<string, Dictionary<string, List<string>>> ReadMapWeapons()
        {
            var all = new Dictionary<string, Dictionary<string, List<string>>>();
            try
            {
                if (!File.Exists(MapWeaponsPath)) return all;
                foreach (string line in File.ReadAllLines(MapWeaponsPath))
                {
                    var parts = line.Split('\t');
                    if (parts.Length < 2) continue;
                    if (!all.TryGetValue(parts[0], out var lists)) all[parts[0]] = lists = new Dictionary<string, List<string>>();
                    lists[parts[1]] = parts.Length > 2 && parts[2].Length > 0 ? parts[2].Split(';').ToList() : new List<string>();
                }
            }
            catch (Exception) { }
            return all;
        }

        private static void WriteMapWeapons(Dictionary<string, Dictionary<string, List<string>>> all)
        {
            try
            {
                var lines = all.SelectMany(map => map.Value.Select(list => map.Key + "\t" + list.Key + "\t" + string.Join(";", list.Value)));
                File.WriteAllLines(MapWeaponsPath, lines);
            }
            catch (Exception) { }
        }

        // Called when the map changes, after the defaults are set.
        private void ApplySavedWeapons(string map)
        {
            m_WeaponsToNotCount = new List<string>();
            if (string.IsNullOrEmpty(map) || !ReadMapWeapons().TryGetValue(map, out var lists)) return;
            if (lists.TryGetValue("display", out var display)) m_WeaponsToDisplay = new List<string>(display);
            if (lists.TryGetValue("notcount", out var notCount)) m_WeaponsToNotCount = new List<string>(notCount);
            if (lists.TryGetValue("traded", out var traded)) m_WeaponsBeingTraded = new List<string>(traded);
        }

        // Called after the weapons windows: keep this map's choices.
        private void SaveWeaponsForMap()
        {
            if (string.IsNullOrEmpty(SelectedMap)) return;
            var all = ReadMapWeapons();
            all[SelectedMap] = new Dictionary<string, List<string>>
            {
                { "display", new List<string>(m_WeaponsToDisplay) },
                { "notcount", new List<string>(m_WeaponsToNotCount) },
                { "traded", new List<string>(m_WeaponsBeingTraded) },
            };
            WriteMapWeapons(all);
        }

        private void ResetMapWeaponsClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(SelectedMap)) return;
            var all = ReadMapWeapons();
            all.Remove(SelectedMap);
            WriteMapWeapons(all);

            m_WeaponsToNotCount = new List<string>();
            m_WeaponsToDisplay = new List<string>();
            m_WeaponsBeingTraded = new List<string>();
            if (m_CurrentMapData != null && m_CurrentMapData.MapName == SelectedMap)
            {
                m_WeaponsBeingTraded = new List<string>(m_CurrentMapData.WeaponsBeingTraded);
                if (AutoDisplay) m_WeaponsToDisplay = new List<string>(m_CurrentMapData.AutoDisplayWeapons);
            }
            RefreshWeaponAverages();
        }
    }
}
