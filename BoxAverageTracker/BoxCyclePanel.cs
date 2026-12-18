using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxAverageTracker
{
    // One name in a cycle panel (box spots, later powerups).
    public class CycleEntry
    {
        public string Name { get; set; }
        public Brush Color { get; set; }
        public double Opacity { get; set; }
    }

    // "Box cycle" panel (Black Ops 1). Reads where the box is from game
    // memory (read-only) and shows which spots can be next, using only what
    // the player can see: the box's current spot and the spots it has been to.
    public partial class MainWindow
    {
        private static readonly Brush CycleNextBrush = FrozenBrush(140, 255, 140);
        private static readonly Brush CycleUsedBrush = FrozenBrush(160, 160, 160);

        private static Brush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        // fonts (shared by the cycle panels)
        public static DependencyProperty CycleFontFamilyProperty = DependencyProperty.Register("CycleFontFamily", typeof(FontFamily), typeof(MainWindow), new PropertyMetadata(new FontFamily(), SaveApplicationConfig));
        public static DependencyProperty CycleForegroundProperty = DependencyProperty.Register("CycleForeground", typeof(Brush), typeof(MainWindow), new PropertyMetadata(Brushes.White, SaveApplicationConfig));
        public static DependencyProperty CycleSizeProperty = DependencyProperty.Register("CycleSize", typeof(float), typeof(MainWindow), new PropertyMetadata(25f, SaveApplicationConfig));
        public static DependencyProperty CycleFontWeightProperty = DependencyProperty.Register("CycleFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty CycleFontStyleProperty = DependencyProperty.Register("CycleFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        // data
        public static DependencyProperty ShowBoxCycleProperty = DependencyProperty.Register("ShowBoxCycle", typeof(bool), typeof(MainWindow), new PropertyMetadata(false, SaveApplicationConfig));
        public static DependencyProperty BoxCycleStatusProperty = DependencyProperty.Register("BoxCycleStatus", typeof(string), typeof(MainWindow), new PropertyMetadata("waiting for Black Ops 1"));
        public static DependencyProperty BoxCycleEntriesProperty = DependencyProperty.Register("BoxCycleEntries", typeof(ObservableCollection<CycleEntry>), typeof(MainWindow), new PropertyMetadata(new ObservableCollection<CycleEntry>()));

        public FontFamily CycleFontFamily
        {
            get => (FontFamily)GetValue(CycleFontFamilyProperty);
            set => SetValue(CycleFontFamilyProperty, value);
        }
        public Brush CycleForeground
        {
            get => (Brush)GetValue(CycleForegroundProperty);
            set => SetValue(CycleForegroundProperty, value);
        }
        public float CycleSize
        {
            get => (float)GetValue(CycleSizeProperty);
            set => SetValue(CycleSizeProperty, value);
        }
        public FontWeight CycleFontWeight
        {
            get => (FontWeight)GetValue(CycleFontWeightProperty);
            set => SetValue(CycleFontWeightProperty, value);
        }
        public FontStyle CycleFontStyle
        {
            get => (FontStyle)GetValue(CycleFontStyleProperty);
            set => SetValue(CycleFontStyleProperty, value);
        }

        public bool ShowBoxCycle
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(ShowBoxCycleProperty));
            set => Dispatcher.Invoke(() => SetValue(ShowBoxCycleProperty, value));
        }
        public string BoxCycleStatus
        {
            get => Dispatcher.Invoke(() => (string)GetValue(BoxCycleStatusProperty));
            set => Dispatcher.Invoke(() => SetValue(BoxCycleStatusProperty, value));
        }
        public ObservableCollection<CycleEntry> BoxCycleEntries
        {
            get => Dispatcher.Invoke(() => (ObservableCollection<CycleEntry>)GetValue(BoxCycleEntriesProperty));
            set => Dispatcher.Invoke(() => SetValue(BoxCycleEntriesProperty, value));
        }

        private void ToggleShowBoxCycle(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) ShowBoxCycle = menuItem.IsChecked;
        }

        private void SetCycleFont(object sender, RoutedEventArgs e)
        {
            var color = (CycleForeground as SolidColorBrush).Color;
            System.Drawing.FontStyle fontStyle = System.Drawing.FontStyle.Regular;
            if (CycleFontStyle == FontStyles.Italic) fontStyle = System.Drawing.FontStyle.Italic;
            if (CycleFontWeight == FontWeights.Bold) fontStyle |= System.Drawing.FontStyle.Bold;

            var fontDialog = new System.Windows.Forms.FontDialog()
            {
                AllowVerticalFonts = false,
                MinSize = 0,
                MaxSize = 0,
                Font = new System.Drawing.Font(CycleFontFamily.Source ?? "Segoe UI", CycleSize, fontStyle),
                Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
                ShowColor = true,
            };

            if (fontDialog.ShowDialog() != System.Windows.Forms.DialogResult.Cancel)
            {
                CycleFontFamily = new FontFamily(fontDialog.Font.FontFamily.Name);
                CycleForeground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(fontDialog.Color.R, fontDialog.Color.G, fontDialog.Color.B));
                CycleSize = fontDialog.Font.Size;
                CycleFontStyle = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Italic) ? FontStyles.Italic : FontStyles.Normal;
                CycleFontWeight = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Bold) ? FontWeights.Bold : FontWeights.Regular;
            }
        }

        // Called from LoadApplicationConfig / SaveApplicationConfig.
        private void LoadCycleConfig(string[] fileText, string fallbackFont, string fallbackColor, string fallbackSize)
        {
            CycleFontFamily = new FontFamily(GetConfigValue(fileText, "CycleFont", fallbackFont));
            CycleForeground = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(GetConfigValue(fileText, "CycleColor", fallbackColor)));
            CycleSize = float.Parse(GetConfigValue(fileText, "CycleSize", fallbackSize));
            CycleFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(GetConfigValue(fileText, "CycleStyle", "Normal"));
            CycleFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(GetConfigValue(fileText, "CycleWeight", "Normal"));
            ShowBoxCycle = bool.Parse(GetConfigValue(fileText, "ShowBoxCycle", "False"));
            ShowDropCycle = bool.Parse(GetConfigValue(fileText, "ShowDropCycle", "False"));
        }

        private void SaveCycleConfig(StringWriter toWrite)
        {
            toWrite.WriteLine("CycleFont=" + CycleFontFamily.Source);
            toWrite.WriteLine("CycleColor=" + (CycleForeground as SolidColorBrush).Color.ToString());
            toWrite.WriteLine("CycleSize=" + CycleSize);
            toWrite.WriteLine("CycleStyle=" + CycleFontStyle);
            toWrite.WriteLine("CycleWeight=" + CycleFontWeight);
            toWrite.WriteLine("ShowBoxCycle=" + ShowBoxCycle);
            toWrite.WriteLine("ShowDropCycle=" + ShowDropCycle);
        }

        // ------------------------------------------------------------------
        // Background reader
        // ------------------------------------------------------------------
        private readonly BoxCycleTracker m_BoxCycle = new BoxCycleTracker();
        private readonly T5NameCache m_CycleNames = new T5NameCache();
        private string m_CycleMapId = null;
        private int m_CycleLastTime = 0;
        private string m_BoxCycleShown = null;

        private void StartCycleWatcher()
        {
            new Thread(CycleWatcherLoop) { IsBackground = true }.Start();
        }

        private void CycleWatcherLoop()
        {
            while (true)
            {
                Thread.Sleep(100);
                try
                {
                    UpdateCycles();
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                }
            }
        }

        private void UpdateCycles()
        {
            bool wanted = ShowBoxCycle || ShowDropCycle || m_LinkMode == LinkMode.Host;
            if (!wanted || IsShowingHostData)
            {
                return;
            }

            var process = BoxTracker.m_BlackOpsProcess;
            if (process == null || process.HasExited || !(BoxTracker.currentGame is T5))
            {
                m_CycleMapId = null;
                ResetCycles("waiting for Black Ops 1");
                return;
            }

            var game = BoxTracker.currentGame;
            string mapId = game.MapId;
            int time = game.TimeCount;

            if (string.IsNullOrEmpty(mapId) || mapId == "frontend")
            {
                m_CycleMapId = null;
                ResetCycles("waiting for a map");
                return;
            }

            // New map, or the same map restarted (game time went back).
            if (mapId != m_CycleMapId || time < m_CycleLastTime)
            {
                m_CycleMapId = mapId;
                ResetCycles("looking for the box");

                // Watching from the start of the game means the cycles start
                // fresh; otherwise nothing is known about what came before.
                bool fromStart = time < GameStartWindow;
                m_BoxCycle.WatchedFromStart = fromStart;
                ResetDropCycle(mapId, fromStart);
            }
            m_CycleLastTime = time;

            var entities = T5Entities.ReadEntities();
            if (entities == null)
            {
                return;
            }

            m_BoxCycle.Update(entities, m_CycleNames, mapId);
            PublishBoxCycle();

            // The round only matters when a drop happens; read it a few times a second.
            if (++m_RoundReadTick >= 3)
            {
                m_RoundReadTick = 0;
                int round = T5Round.Read(m_CycleNames);
                if (round > 0) m_Round = round;
                NotePerkIcon(T5Round.PerkIconSeen, m_Round);
            }
            UpdateDropCycle(entities, mapId, m_Round);
        }

        private int m_Round = 0;
        private int m_RoundReadTick = 0;

        // Game time (as read by T5.TimeCount) below which the tracker counts
        // as having watched the game from its start.
        private const int GameStartWindow = 600;

        private void ResetCycles(string status)
        {
            m_Round = 0;
            m_BoxCycle.Reset();
            m_CycleNames.Clear();
            ClearDropCycleDisplay(status);
            m_BoxCycleShown = null;
            if (BoxCycleStatus != status || BoxCycleEntries.Count > 0)
            {
                BoxCycleStatus = status;
                BoxCycleEntries = new ObservableCollection<CycleEntry>();
            }
        }

        private void PublishBoxCycle()
        {
            string status;
            var entries = new List<CycleEntry>();

            if (!m_BoxCycle.HasSpots)
            {
                status = "no moving box on this map";
            }
            else
            {
                var view = m_BoxCycle.View(out string newCycle);
                string where = m_BoxCycle.FireSale ? "fire sale"
                    : m_BoxCycle.Moving ? "moving from " + m_BoxCycle.CurrentName
                    : m_BoxCycle.CurrentName != null ? "at " + m_BoxCycle.CurrentName
                    : "looking for the box";

                string cycleText = newCycle == "YES" ? "  (next move starts a new cycle)"
                    : newCycle == "MAYBE" ? "  (next move may start a new cycle)"
                    : "";
                status = where + cycleText;

                foreach (var kv in view)
                {
                    if (kv.Value == BoxCycleTracker.SpotState.Current) continue;
                    bool next = kv.Value == BoxCycleTracker.SpotState.CanBeNext;
                    entries.Add(new CycleEntry { Name = kv.Key, Color = next ? CycleNextBrush : CycleUsedBrush, Opacity = next ? 1.0 : 0.35 });
                }
            }

            // Only touch the window when something changed.
            string signature = status + "|" + string.Join(",", entries.Select(e => e.Name + (e.Opacity >= 1 ? "+" : "-")));
            if (signature == m_BoxCycleShown)
            {
                return;
            }
            m_BoxCycleShown = signature;

            BoxCycleStatus = status;
            BoxCycleEntries = new ObservableCollection<CycleEntry>(entries);
        }

        // ------------------------------------------------------------------
        // Link sharing (called from TrackerLink)
        // ------------------------------------------------------------------
        private void AddBoxCycleToSnapshot(Action<string, string> add)
        {
            add("box_cycle.status", (string)GetValue(BoxCycleStatusProperty));
            var entries = (ObservableCollection<CycleEntry>)GetValue(BoxCycleEntriesProperty);
            add("box_cycle.spots", string.Join(";", entries.Select(e => e.Name.Replace(";", " ").Replace(":", " ") + ":" + (e.Opacity >= 1 ? "next" : "used"))));
        }

        private void ApplyBoxCycleFromSnapshot(Dictionary<string, string> values)
        {
            if (!values.TryGetValue("box_cycle.status", out string status))
            {
                return;
            }

            var entries = new List<CycleEntry>();
            if (values.TryGetValue("box_cycle.spots", out string spots) && spots.Length > 0)
            {
                foreach (string part in spots.Split(';'))
                {
                    int colon = part.LastIndexOf(':');
                    if (colon <= 0) continue;
                    bool next = part.Substring(colon + 1) == "next";
                    entries.Add(new CycleEntry { Name = part.Substring(0, colon), Color = next ? CycleNextBrush : CycleUsedBrush, Opacity = next ? 1.0 : 0.35 });
                }
            }

            SetValue(BoxCycleStatusProperty, status);
            SetValue(BoxCycleEntriesProperty, new ObservableCollection<CycleEntry>(entries));
        }
    }
}
