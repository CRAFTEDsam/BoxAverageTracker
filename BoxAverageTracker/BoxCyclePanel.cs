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
    // One chip in a cycle panel (box spots, PaP spots, powerups).
    // Kind: next (green), later (orange), used (red, struck through),
    // locked (purple: a Moon box spot locked by a summon), maybe (light purple).
    public class CycleEntry
    {
        public string Name { get; set; }
        public string Kind { get; set; } = "next";
        public Brush Color { get; set; }
        public Brush Background { get; set; }
        public TextDecorationCollection Decorations { get; set; }
        public double Opacity { get; set; } = 1.0;
        // Drop chips: clicking one marks that drop as seen (too far to count).
        public string Key { get; set; }
        public bool Clickable { get; set; }
        // Drop chips are drawn as a coloured icon (our own drawings, not
        // the game's artwork); the chip's tint and outline give its state,
        // and the name shows on hover.
        public ImageSource Icon { get; set; }
        public bool HasIcon => Icon != null;
        public bool IsUsed => Kind == "used";
        public double IconOpacity => IsUsed ? 0.45 : 1.0;
        public string Tip => Clickable ? Name + "\nClick: missed drop\nDouble-click: not from the cycle" : null;

        public class IconLayer
        {
            public readonly string Data, Fill, Stroke; public readonly double Width;
            public IconLayer(string data, string fill, string stroke, double width) { Data = data; Fill = fill; Stroke = stroke; Width = width; }
        }

        private static readonly Dictionary<string, ImageSource> s_IconImages = new Dictionary<string, ImageSource>();

        // The icon for a powerup, or null (shown as its name).
        public static ImageSource DropIcon(string powerup)
        {
            if (powerup == null || !DropIcons.TryGetValue(powerup, out var layers)) return null;
            if (s_IconImages.TryGetValue(powerup, out var done)) return done;
            var group = new DrawingGroup();
            // Fix the drawing to its 24 x 24 box.
            group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24))));
            foreach (var l in layers)
            {
                Brush fill = l.Fill != null ? (Brush)new BrushConverter().ConvertFrom(l.Fill) : null;
                Pen pen = null;
                if (l.Stroke != null)
                {
                    pen = new Pen((Brush)new BrushConverter().ConvertFrom(l.Stroke), l.Width)
                    { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                }
                group.Children.Add(new GeometryDrawing(fill, pen, Geometry.Parse(l.Data)));
            }
            var image = new DrawingImage(group);
            image.Freeze();
            s_IconImages[powerup] = image;
            return image;
        }

        // 24 x 24 drawings, by powerup: layers bottom to top.
        public static readonly Dictionary<string, IconLayer[]> DropIcons = new Dictionary<string, IconLayer[]>
        {
            { "full_ammo", new[] {
                new IconLayer("M3,11 H21 V21 Q21,22 20,22 H4 Q3,22 3,21 Z", "#6E7B3A", null, 0),
                new IconLayer("M3,11 H21 V13.5 H3 Z", "#55602B", null, 0),
                new IconLayer("M9,16 H15 V18 H9 Z", "#3E4720", null, 0),
                new IconLayer("M5,10 V5.5 Q5,3 6.5,2 Q8,3 8,5.5 V10 Z", "#E2B04A", null, 0),
                new IconLayer("M10.5,10 V5.5 Q10.5,3 12,2 Q13.5,3 13.5,5.5 V10 Z", "#E2B04A", null, 0),
                new IconLayer("M16,10 V5.5 Q16,3 17.5,2 Q19,3 19,5.5 V10 Z", "#E2B04A", null, 0),
                new IconLayer("M5,5.5 Q5,3 6.5,2 Q8,3 8,5.5 Z M10.5,5.5 Q10.5,3 12,2 Q13.5,3 13.5,5.5 Z M16,5.5 Q16,3 17.5,2 Q19,3 19,5.5 Z", "#B8733A", null, 0),
            } },
            { "insta_kill", new[] {
                new IconLayer("M12,2 A8,8 0 0 1 20,10 V14 L16,16 V21 H8 V16 L4,14 V10 A8,8 0 0 1 12,2 Z", "#EDE6D3", null, 0),
                new IconLayer("M6.5,10.5 a2.2,2.2 0 1 0 4.4,0 a2.2,2.2 0 1 0 -4.4,0 Z M13.1,10.5 a2.2,2.2 0 1 0 4.4,0 a2.2,2.2 0 1 0 -4.4,0 Z", "#1B1D1E", null, 0),
                new IconLayer("M7.6,10.5 a1.1,1.1 0 1 0 2.2,0 a1.1,1.1 0 1 0 -2.2,0 Z M14.2,10.5 a1.1,1.1 0 1 0 2.2,0 a1.1,1.1 0 1 0 -2.2,0 Z", "#E5483D", null, 0),
                new IconLayer("M12,13.5 L10.8,15.8 H13.2 Z M10,18 H11 V21 H10 Z M13,18 H14 V21 H13 Z", "#1B1D1E", null, 0),
            } },
            { "double_points", new[] {
                new IconLayer("M3,10 L10,20 M10,10 L3,20", null, "#F2C14E", 2.8),
                new IconLayer("M12.5,9 Q12.5,4 16.5,4 Q20.5,4 20.5,8 Q20.5,11 13,20 H21", null, "#F2C14E", 2.8),
            } },
            { "nuke", new[] {
                new IconLayer("M2.5,14.5 a7.5,7.5 0 1 0 15,0 a7.5,7.5 0 1 0 -15,0 Z", "#4A535A", null, 0),
                new IconLayer("M5.5,12 a3,3 0 0 1 4,-3", null, "#6C7780", 1.6),
                new IconLayer("M12.5,6.2 L15.3,3.4 L18.6,6.7 L15.8,9.5 Z", "#59626A", null, 0),
                new IconLayer("M17,4.5 Q18.5,2.5 20,3", null, "#C9A27A", 1.4),
                new IconLayer("M18.2,2.6 a2.4,2.4 0 1 0 4.8,0 a2.4,2.4 0 1 0 -4.8,0 Z", "#FF8A3D", null, 0),
                new IconLayer("M19.6,2.6 a1,1 0 1 0 2,0 a1,1 0 1 0 -2,0 Z", "#FFE07A", null, 0),
            } },
            { "carpenter", new[] {
                new IconLayer("M9,8 H12.5 V21.5 Q12.5,22.5 11.5,22.5 H10 Q9,22.5 9,21.5 Z", "#A0703F", null, 0),
                new IconLayer("M3,3 H17 Q21,3 21,7 V9 H17 V8 H3 Z", "#AEB6BD", null, 0),
                new IconLayer("M3,6.5 H17 V8 H3 Z", "#7F878E", null, 0),
            } },
            { "fire_sale", new[] {
                new IconLayer("F0 M2,12.5 L12.5,2 H22 V11.5 L11.5,22 Z M15.5,6.5 a2,2 0 1 0 4,0 a2,2 0 1 0 -4,0 Z", "#E0483D", null, 0),
                new IconLayer("M7.5,14.5 L14.5,7.5", null, "#FFD9D4", 1.6),
                new IconLayer("M9,9.5 a1.3,1.3 0 1 0 2.6,0 a1.3,1.3 0 1 0 -2.6,0 Z M10.5,12.5 a1.3,1.3 0 1 0 2.6,0 a1.3,1.3 0 1 0 -2.6,0 Z", "#FFD9D4", null, 0),
            } },
            { "minigun", new[] {
                new IconLayer("M1.5,7.5 H15 V9.5 H1.5 Z M1.5,11 H15 V13 H1.5 Z M1.5,14.5 H15 V16.5 H1.5 Z", "#9AA3AB", null, 0),
                new IconLayer("M11,6.5 H13 V17.5 H11 Z", "#6A737B", null, 0),
                new IconLayer("M15,6 H21.5 V18 H15 Z", "#4E565D", null, 0),
                new IconLayer("M17.5,18 H21 V22.5 H17.5 Z", "#7A5A3A", null, 0),
                new IconLayer("M16.5,8 H20 V10 H16.5 Z", "#D9A441", null, 0),
            } },
        };

        public static CycleEntry Chip(string name, string kind)
        {
            var e = new CycleEntry { Name = name, Kind = kind };
            switch (kind)
            {
                case "later": e.Color = MainWindow.ChipLaterText; e.Background = MainWindow.ChipLaterBack; break;
                case "used": e.Color = MainWindow.ChipUsedText; e.Background = MainWindow.ChipUsedBack; e.Decorations = TextDecorations.Strikethrough; break;
                case "locked": e.Color = MainWindow.ChipLockedText; e.Background = MainWindow.ChipLockedBack; break;
                case "maybe": e.Color = MainWindow.ChipMaybeText; e.Background = MainWindow.ChipMaybeBack; break;
                case "current": e.Color = MainWindow.ChipCurrentText; e.Background = MainWindow.ChipCurrentBack; break;
                default: e.Kind = "next"; e.Color = MainWindow.ChipNextText; e.Background = MainWindow.ChipNextBack; break;
            }
            return e;
        }
    }

    // "Box cycle" panel (Black Ops 1). Reads where the box is from game
    // memory (read-only) and shows which spots can be next, using only what
    // the player can see: the box's current spot and the spots it has been to.
    public partial class MainWindow
    {
        private static readonly Brush CycleNextBrush = FrozenBrush(123, 224, 138);
        private static readonly Brush CycleUsedBrush = FrozenBrush(240, 138, 138);

        // Chip colours (design option A).
        public static readonly Brush ChipNextText = FrozenBrush(123, 224, 138), ChipNextBack = FrozenBrush(18, 48, 26);
        public static readonly Brush ChipLaterText = FrozenBrush(242, 163, 58), ChipLaterBack = FrozenBrush(58, 40, 16);
        public static readonly Brush ChipUsedText = FrozenBrush(240, 138, 138), ChipUsedBack = FrozenBrush(58, 21, 23);
        public static readonly Brush ChipLockedText = FrozenBrush(197, 155, 255), ChipLockedBack = FrozenBrush(42, 26, 63);
        public static readonly Brush ChipMaybeText = FrozenBrush(214, 190, 255), ChipMaybeBack = FrozenBrush(32, 24, 46);
        public static readonly Brush ChipCurrentText = FrozenBrush(232, 236, 235), ChipCurrentBack = FrozenBrush(44, 50, 53);

        private static Brush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        // fonts (shared by the cycle panels)
        public static DependencyProperty CycleFontFamilyProperty = DependencyProperty.Register("CycleFontFamily", typeof(FontFamily), typeof(MainWindow), new PropertyMetadata(new FontFamily("Inter, Segoe UI"), SaveApplicationConfig));
        public static DependencyProperty CycleForegroundProperty = DependencyProperty.Register("CycleForeground", typeof(Brush), typeof(MainWindow), new PropertyMetadata(FrozenBrush(232, 236, 235), SaveApplicationConfig));
        public static DependencyProperty CycleSizeProperty = DependencyProperty.Register("CycleSize", typeof(float), typeof(MainWindow), new PropertyMetadata(25f, SaveApplicationConfig));
        public static DependencyProperty CycleFontWeightProperty = DependencyProperty.Register("CycleFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty CycleFontStyleProperty = DependencyProperty.Register("CycleFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        // data
        public static DependencyProperty ShowBoxCycleProperty = DependencyProperty.Register("ShowBoxCycle", typeof(bool), typeof(MainWindow), new PropertyMetadata(true, SaveApplicationConfig));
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
            // Configs from before the panel design (CyclePanelsVersion < 3) get
            // the design's font and colour once; after that the player's choice.
            int.TryParse(GetConfigValue(fileText, "CyclePanelsVersion", "1"), out int panelsVersion);
            bool designDefaults = panelsVersion < 3;
            CycleFontFamily = new FontFamily(designDefaults ? "Inter, Segoe UI" : GetConfigValue(fileText, "CycleFont", "Inter, Segoe UI"));
            CycleForeground = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(designDefaults ? "#FFE8ECEB" : GetConfigValue(fileText, "CycleColor", "#FFE8ECEB")));
            CycleSize = float.Parse(GetConfigValue(fileText, "CycleSize", fallbackSize));
            CycleFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(GetConfigValue(fileText, "CycleStyle", "Normal"));
            CycleFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(GetConfigValue(fileText, "CycleWeight", "Normal"));
            // The panels are on by default; configs from before the new panels
            // (no CyclePanelsVersion) get them turned on once.
            bool newPanels = panelsVersion < 2;
            ShowBoxCycle = newPanels || bool.Parse(GetConfigValue(fileText, "ShowBoxCycle", "True"));
            ShowDropCycle = newPanels || bool.Parse(GetConfigValue(fileText, "ShowDropCycle", "True"));
            LoadPanelOptions(fileText);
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
            toWrite.WriteLine("CyclePanelsVersion=3");
            SavePanelOptions(toWrite);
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
            HookAutoFit();
            new Thread(CycleWatcherLoop) { IsBackground = true }.Start();
        }

        private void CycleWatcherLoop()
        {
            // Powerups are looked for every 25 ms: one picked up the moment it
            // spawns (inside a player) is only there for a server frame or two.
            // Everything else updates every 100 ms.
            int tick = 0;
            while (true)
            {
                Thread.Sleep(25);
                try
                {
                    bool full = ++tick >= 4;
                    if (full) tick = 0;
                    if (full) UpdateCycles();
                    else ScanDropsOnly();
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                }
            }
        }

        // Quick pass between full updates: read the entities and look for new
        // or picked-up powerups only (the screen updates on the next full pass).
        private void ScanDropsOnly()
        {
            if (m_CycleMapId == null || IsShowingHostData || !(ShowDropCycle || m_LinkMode == LinkMode.Host)) return;
            var process = BoxTracker.m_BlackOpsProcess;
            if (process == null || process.HasExited || !(BoxTracker.currentGame is T5)) return;
            if (BoxTracker.currentGame.MapId != m_CycleMapId) return;

            var entities = T5Entities.ReadEntities();
            if (entities == null) return;
            lock (m_DropsLock)
            {
                m_Drops.Scan(entities, m_CycleNames, m_CycleMapId, m_BoxCycle, m_Round);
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

            // The round: read a few times a second.
            if (++m_RoundReadTick >= 3)
            {
                m_RoundReadTick = 0;
                int round = T5Round.Read(m_CycleNames);
                if (round > 0) m_Round = round;
                NotePerkIcon(T5Round.PerkIconSeen, m_Round);
                NoteQuickRevive(T5Round.QuickReviveIconSeen);
            }

            m_BoxCycle.Update(entities, m_CycleNames, mapId, m_Round);
            PublishBoxCycle();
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
            string status, title, subtitle = "";
            var entries = new List<CycleEntry>();
            var locks = new List<StatRow>();

            if (!m_BoxCycle.HasSpots)
            {
                status = title = "No moving box on this map";
            }
            else
            {
                // Never where the box is: players find it themselves. The cycle
                // only moves on once the box has been used at its new spot.
                var view = m_BoxCycle.PlayerView(out string newCycle, out bool pending);
                string here = m_BoxCycle.RevealedName;
                title = m_BoxCycle.FireSale ? "Fire Sale"
                    : here != null ? "Box at " + here
                    : m_BoxCycle.EverUsed ? "Box moved"
                    : "Box location unknown";
                if (m_BoxCycle.SummonedAt != null) title += "  ·  summoned at " + m_BoxCycle.SummonedAt;

                string cycleText = newCycle == "YES" ? " (new cycle)" : newCycle == "MAYBE" ? " (may be a new cycle)" : "";
                subtitle = !m_BoxCycle.EverUsed ? "Hit the box to start tracking"
                    : pending ? ""
                    : "Next move can go to" + cycleText;
                status = subtitle.Length > 0 ? title + ": " + subtitle : title;

                foreach (var kv in view)
                {
                    if (kv.Value == BoxCycleTracker.SpotState.Current)
                    {
                        entries.Add(CycleEntry.Chip(kv.Key + " (here)", "current"));
                        continue;
                    }
                    bool next = kv.Value == BoxCycleTracker.SpotState.CanBeNext;
                    int lockState = m_BoxCycle.LockStateOf(kv.Key);
                    string kind = lockState == 2 ? "locked" : lockState == 1 && !next ? "maybe" : next ? "next" : "used";
                    string name = lockState == 2 ? kv.Key + " (locked)" : lockState == 1 ? kv.Key + " (maybe locked)" : kv.Key;
                    entries.Add(CycleEntry.Chip(name, kind));
                }

                foreach (var l in m_BoxCycle.Locks())
                {
                    int now = m_Round;
                    var again = l.AgainRounds;
                    string rounds = again.Count == 1 ? "round " + again[0] : "round " + string.Join(", ", again.Take(again.Count - 1)) + " or " + again[again.Count - 1];
                    int minLeft = Math.Max(0, again.Min() - now), maxLeft = Math.Max(0, again.Max() - now);
                    string left = maxLeft == 0 ? "can be hacked again now"
                        : minLeft == maxLeft ? minLeft + (minLeft == 1 ? " round" : " rounds") + " left"
                        : minLeft + "-" + maxLeft + " rounds left";
                    locks.Add(new StatRow
                    {
                        Label = l.Name + " · hacked round " + l.HackedRound,
                        Value = "again " + rounds + " · " + left,
                        Color = l.LockedNow ? ChipLockedText : ChipMaybeText,
                    });
                }
            }

            // Only touch the window when something changed.
            string signature = status + "|" + title + "|" + string.Join(",", entries.Select(e => e.Name + e.Kind)) + "|" + string.Join(",", locks.Select(l => l.Label + l.Value));
            if (signature == m_BoxCycleShown)
            {
                return;
            }
            m_BoxCycleShown = signature;

            BoxCycleStatus = status;
            Dispatcher.Invoke(() =>
            {
                SetValue(BoxTitleProperty, title);
                SetValue(BoxSubtitleProperty, subtitle);
                SetValue(BoxLocksProperty, new ObservableCollection<StatRow>(locks));
                SetValue(ShowBoxLocksProperty, locks.Count > 0);
            });
            BoxCycleEntries = new ObservableCollection<CycleEntry>(entries);
        }

        // ------------------------------------------------------------------
        // Link sharing (called from TrackerLink)
        // ------------------------------------------------------------------
        private void AddBoxCycleToSnapshot(Action<string, string> add)
        {
            add("box_cycle.status", (string)GetValue(BoxCycleStatusProperty));
            add("box_cycle.title", (string)GetValue(BoxTitleProperty));
            add("box_cycle.subtitle", (string)GetValue(BoxSubtitleProperty));
            var entries = (ObservableCollection<CycleEntry>)GetValue(BoxCycleEntriesProperty);
            add("box_cycle.spots", EncodeChips(entries));
            add("box_cycle.locks", EncodeRows((ObservableCollection<StatRow>)GetValue(BoxLocksProperty)));
        }

        private void ApplyBoxCycleFromSnapshot(Dictionary<string, string> values)
        {
            if (!values.TryGetValue("box_cycle.status", out string status))
            {
                return;
            }

            var entries = DecodeChips(values.TryGetValue("box_cycle.spots", out string spots) ? spots : "");
            var locks = DecodeRows(values.TryGetValue("box_cycle.locks", out string lockText) ? lockText : "", ChipLockedText);

            SetValue(BoxTitleProperty, values.TryGetValue("box_cycle.title", out string title) ? title : status);
            SetValue(BoxSubtitleProperty, values.TryGetValue("box_cycle.subtitle", out string sub) ? sub : "");
            SetValue(BoxLocksProperty, new ObservableCollection<StatRow>(locks));
            SetValue(ShowBoxLocksProperty, locks.Count > 0);
            SetValue(BoxCycleStatusProperty, status);
            SetValue(BoxCycleEntriesProperty, new ObservableCollection<CycleEntry>(entries));
        }
    }
}
