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
        // Drop history chips: the powerup and its kind (shared over the link).
        public string HistPowerup { get; set; } = "";
        public string HistKind { get; set; } = "";
        // Drop chips: clicking one marks that drop as seen (too far to count).
        public string Key { get; set; }
        public bool Clickable { get; set; }
        // Drop chips are drawn as a coloured icon (our own drawings, not
        // the game's artwork); the chip's tint and outline give its state,
        // and the name shows on hover.
        public ImageSource Icon { get; set; }
        // Drop chips: icon / text size, set to fill one line (LayoutDropChips).
        public double IconSize { get; set; } = 28;
        public double ChipFontSize { get; set; } = 14;
        public bool HasIcon => Icon != null;
        public bool IsUsed => Kind == "used";
        public double IconOpacity => IsUsed ? 0.45 : 1.0;
        public string HistoryTip { get; set; }
        public string Tip => HistoryTip ?? (Clickable ? Name + "\nClick: missed drop\nDouble-click: not from the cycle" : null);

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
            // Fix the drawing to its 48 x 48 box.
            group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 48, 48))));
            foreach (var l in layers)
            {
                Brush fill = Paint(l.Fill);
                Pen pen = null;
                if (l.Stroke != null)
                {
                    pen = new Pen(Paint(l.Stroke), l.Width)
                    { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                }
                group.Children.Add(new GeometryDrawing(fill, pen, Geometry.Parse(l.Data)));
            }
            var image = new DrawingImage(group);
            image.Freeze();
            s_IconImages[powerup] = image;
            return image;
        }

        // "#rrggbb", or "lg:#top,#bottom" for a top-to-bottom gradient.
        private static Brush Paint(string spec)
        {
            if (spec == null) return null;
            if (spec.StartsWith("lg:"))
            {
                var c = spec.Substring(3).Split(',');
                return new LinearGradientBrush((Color)ColorConverter.ConvertFromString(c[0]), (Color)ColorConverter.ConvertFromString(c[1]), 90);
            }
            return (Brush)new BrushConverter().ConvertFrom(spec);
        }

        // 48 x 48 drawings (own work), by powerup: layers bottom to top.
        public static readonly Dictionary<string, IconLayer[]> DropIcons = new Dictionary<string, IconLayer[]>
        {
            { "full_ammo", new[] {
                new IconLayer("M6,17 L36,17 L42,13 L12,13 Z", "lg:#8C9A55,#6E7B3F", null, 0),
                new IconLayer("M36,17 L42,13 L42,38 L36,42 Z", "lg:#4F5A2A,#3E4721", null, 0),
                new IconLayer("M6,17 H36 V42 H6 Z", "lg:#77854A,#58642F", null, 0),
                new IconLayer("M6,17 H36 V21 H6 Z", "#4C5728", null, 0),
                new IconLayer("M14,13 Q14,7 21,7 Q28,7 28,13", null, "#2F3519", 2.4),
                new IconLayer("M30,21 H34 V29 H30 Z", "lg:#9AA0A3,#6E7477", null, 0),
                new IconLayer("M9,25 H27 V34 H9 Z", "#4E5A2B", null, 0),
                new IconLayer("M11,28 H25 M11,31 H20", null, "#C9C39A", 1.3),
                new IconLayer("M8.5,39 a1,1 0 1 0 2,0 a1,1 0 1 0 -2,0 Z M31.5,39 a1,1 0 1 0 2,0 a1,1 0 1 0 -2,0 Z", "#2F3519", null, 0),
            } },
            { "insta_kill", new[] {
                new IconLayer("M24,4 C35,4 41,11 41,21 C41,27 38,30 36,32 L35,38 C35,40 33,41 31,41 L17,41 C15,41 13,40 13,38 L12,32 C10,30 7,27 7,21 C7,11 13,4 24,4 Z", "lg:#E6E0CF,#B9B19A", null, 0),
                new IconLayer("M10,20 C11,15 14,14 18,15 C21,16 21,22 19,25 C17,28 12,27 11,25 C10,23 10,22 10,20 Z", "#1E1D1A", null, 0),
                new IconLayer("M38,20 C37,15 34,14 30,15 C27,16 27,22 29,25 C31,28 36,27 37,25 C38,23 38,22 38,20 Z", "#1E1D1A", null, 0),
                new IconLayer("M24,26 L21,32 Q24,33.5 27,32 Z", "#2A2824", null, 0),
                new IconLayer("M15,35 H33 V41 H15 Z", "#CFC8B3", null, 0),
                new IconLayer("M18,35 V41 M21,35 V41 M24,35 V41 M27,35 V41 M30,35 V41", null, "#6B6556", 1.0),
                new IconLayer("M15,38 H33", null, "#6B6556", 0.9),
                new IconLayer("M12,9 C15,6 19,5 22,5", null, "#F4F0E4", 1.4),
            } },
            { "double_points", new[] {
                new IconLayer("M5,16 L19,38 M19,16 L5,38", null, "#3A3A3A", 7.5),
                new IconLayer("M5,16 L19,38 M19,16 L5,38", null, "lg:#D9DDE0,#8D9499", 5.2),
                new IconLayer("M24,17 Q25,9 33.5,9 Q42,9 42,17 Q42,24 28,36 H43", null, "#3A3A3A", 7.5),
                new IconLayer("M24,17 Q25,9 33.5,9 Q42,9 42,17 Q42,24 28,36 H43", null, "lg:#D9DDE0,#8D9499", 5.2),
            } },
            { "nuke", new[] {
                new IconLayer("M38,17 L46,10 L46,38 L38,31 Z", "lg:#6F777C,#4A5055", null, 0),
                new IconLayer("M33,19 H40 V29 H33 Z", "lg:#5B6368,#3D4347", null, 0),
                new IconLayer("M4,24 C4,15 12,13 20,13 H33 C36,13 37,17 37,24 C37,31 36,35 33,35 H20 C12,35 4,33 4,24 Z", "lg:#8A9298,#4C5358", null, 0),
                new IconLayer("M23,13 V35", null, "#3C4246", 1.4),
                new IconLayer("M8,19 C11,16 16,16 22,16", null, "#B5BCC1", 1.6),
                new IconLayer("M26,20 H32 V28 H26 Z", "#C9A43A", null, 0),
                new IconLayer("M27.5,22 L30.5,26 M30.5,22 L27.5,26", null, "#3C4246", 1.0),
            } },
            { "carpenter", new[] {
                new IconLayer("M21,18 H27 V44 Q27,46 25,46 H23 Q21,46 21,44 Z", "lg:#9C6B3C,#6E4A28", null, 0),
                new IconLayer("M6,8 H30 L38,10 Q44,12 44,19 L40,15 L30,16 H6 Z", "lg:#C5CBD0,#7E868C", null, 0),
                new IconLayer("M6,8 H10 V16 H6 Z", "#6C7378", null, 0),
                new IconLayer("M19,16 H29 V20 H19 Z", "#5E656A", null, 0),
            } },
            { "fire_sale", new[] {
                new IconLayer("M4,24 L18,8 H44 V40 H18 Z M10,24 a2.6,2.6 0 1 0 5.2,0 a2.6,2.6 0 1 0 -5.2,0 Z", "lg:#C9463B,#8E2B24", null, 0),
                new IconLayer("M12.6,24 C8,18 6,14 4,10", null, "#C9B58A", 1.3),
                new IconLayer("M26,17 H21 V24 H26 V31 H21", null, "#F3E6CF", 2.2),
                new IconLayer("M28,31 L30.5,17 L33,31 M29,26 H32", null, "#F3E6CF", 2.0),
                new IconLayer("M35,17 V31 H38.5", null, "#F3E6CF", 2.2),
                new IconLayer("M42.5,17 H39.5 V31 H42.5 M39.5,24 H42", null, "#F3E6CF", 2.0),
            } },
            { "minigun", new[] {
                new IconLayer("M2,17 H26 V19.5 H2 Z M2,21.5 H26 V24 H2 Z M2,26 H26 V28.5 H2 Z", "lg:#B2B9BE,#6F777C", null, 0),
                new IconLayer("M6,15.5 H9 V30 H6 Z M18,15.5 H21 V30 H18 Z", "#4D5459", null, 0),
                new IconLayer("M25,13 H40 Q44,13 44,17 V30 Q44,33 41,33 H25 Z", "lg:#666E73,#3B4146", null, 0),
                new IconLayer("M29,16 H39 V20 H29 Z", "#2E3337", null, 0),
                new IconLayer("M34,33 H40 L42,44 H36 Z", "lg:#6B4E33,#4A3523", null, 0),
                new IconLayer("M27,33 Q27,40 33,41", null, "#2E3337", 2.0),
                new IconLayer("M41,20 C46,22 46,30 40,31", null, "#C9A43A", 2.2),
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
                case "here": e.Color = MainWindow.ChipLaterText; e.Background = MainWindow.ChipLaterBack; break; // box / Pack-a-Punch spot it's at now
                case "current": e.Color = MainWindow.ChipCurrentText; e.Background = MainWindow.ChipCurrentBack; break;
                case "notyet": e.Color = MainWindow.ChipCurrentText; e.Background = MainWindow.ChipCurrentBack; e.Opacity = 0.4; break; // can't drop yet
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
            if (m_CycleMapId == null || IsShowingHostData) return;
            var process = BoxTracker.m_BlackOpsProcess;
            if (process == null || process.HasExited || !(BoxTracker.currentGame is T5)) return;
            if (BoxTracker.currentGame.MapId != m_CycleMapId) return;

            // This version reads no entities: drops on the ground can't be seen.
            return;
        }

        private void UpdateCycles()
        {
            // Always tracked, whatever is shown: the panel options only hide
            // sections, so turning one back on shows the whole game so far.
            if (IsShowingHostData)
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
                m_GameFromStart = fromStart;
                T5Round.Reset(mapId); // a restart: the first chalk seen is this game's
                ResetDropCycle(mapId, fromStart);
            }
            m_CycleLastTime = time;
            ApplyLoadedState(mapId);
            ApplyHistoryImport(mapId);

            // No entity list in this version. The only "entities" the drop
            // watcher gets are the players, from their own client data
            // (positions), so teleports (Moon's "Teleported this round", Der
            // Riese's teleporter drop) are still seen as a player jumping
            // across the map in one scan.
            var entities = m_BoxHits.PlayerPositions();

            // The round: read every tick, so a special round that starts the
            // moment the chalk changes is put on the new round.
            {
                // Watched from the start: the first chalk mark shown is this game's
                // first round (a countdown, No Man's Land or the strat tester can
                // keep it hidden for a while).
                int round = T5Round.Read(mapId, m_GameFromStart);
                if (round > 0 && round != m_Round)
                {
                    TrackerLog("round " + round);
                    // Five: a whole round with at most one kill was a thief round.
                    int killsNow = TotalKills();
                    if (mapId == "zombie_pentagon" && round == m_Round + 1 && m_KillsRound == m_Round && killsNow - m_KillsAtRoundStart <= 1)
                    {
                        lock (m_DropsLock)
                            if (m_Drops.NoteThiefRoundOver(m_Round)) { TrackerLog("thief round " + m_Round + " (kills " + (killsNow - m_KillsAtRoundStart) + ")"); m_DropCycleShown = null; m_SpecialShown = null; }
                    }
                    // Five: the tracker took this round for a thief round, but
                    // it had more than one kill: it wasn't one.
                    else if (mapId == "zombie_pentagon" && round == m_Round + 1 && m_KillsRound == m_Round)
                    {
                        lock (m_DropsLock)
                            if (m_Drops.UndoThiefRound(m_Round))
                            {
                                TrackerLog("round " + m_Round + " not a thief round (kills " + (killsNow - m_KillsAtRoundStart) + "): taken back off");
                                if (m_SpecialRoundSeen == m_Round) m_SpecialRoundSeen = -1;
                                m_DropCycleShown = null; m_SpecialShown = null;
                            }
                    }
                    // A special round signal seen just before the chalk moved
                    // on, held back for being too soon on the old round: it's
                    // the new round's, if that one isn't too soon.
                    if (round == m_Round + 1 && m_PendingSpecialFrom == m_Round && time - m_SpecialStartedAtTime >= 0 && time - m_SpecialStartedAtTime <= 3000)
                    {
                        lock (m_DropsLock)
                            if (!m_Drops.SpecialTooSoon(round) && !m_Drops.IsSpecialRound(round))
                            {
                                m_Drops.NoteSpecialRound(round, true);
                                m_SpecialRoundSeen = round;
                                m_SpecialShown = null;
                                TrackerLog("special round " + round);
                            }
                    }
                    m_PendingSpecialFrom = -1;
                    m_KillsAtRoundStart = killsNow;
                    m_KillsRound = m_Round > 0 ? round : -1; // only rounds watched from their start
                    // A special round seen starting just before the chalk
                    // moved on belongs to the new round.
                    if (round == m_Round + 1 && m_SpecialRoundSeen == m_Round && time - m_SpecialStartedAtTime >= 0 && time - m_SpecialStartedAtTime <= 3000)
                    {
                        lock (m_DropsLock) m_Drops.MoveSpecialRound(m_Round, round);
                        m_SpecialRoundSeen = round;
                        TrackerLog("special round moved to " + round);
                    }
                }
                if (round > 0) m_Round = round;
                NotePerkIcon(T5Round.PerkIconSeen, m_Round);
                NoteQuickRevive(T5Round.QuickReviveIconSeen);
            }

            m_Popups.Scan();
            UpdateSpecialSignals(mapId);
            UpdateMoonFogTeleport(mapId);

            // Always read (it also follows whose points changed, for perks).
            var boxEvents = m_BoxHits.Tick(mapId, time, m_Popups.New);
            if (m_BoxCycle.LoadSpots(mapId))
            {
                foreach (var ev in boxEvents)
                {
                    int spot = m_BoxCycle.SpotIndex(ev.Spot);
                    TrackerLog("box " + ev.Kind + " at " + ev.Spot);
                    if (ev.Kind == BoxHitWatcher.Kind.Hit) m_BoxCycle.OnHit(spot, m_Round);
                    else if (ev.Kind == BoxHitWatcher.Kind.Teddy) { m_BoxCycle.OnTeddy(spot); m_DropCycleShown = null; } // Fire Sale can drop from now
                    else if (ev.Kind == BoxHitWatcher.Kind.Summon) m_BoxCycle.OnSummon(spot, m_Round);
                    else if (ev.Kind == BoxHitWatcher.Kind.FireSaleHit) m_BoxCycle.OnFireSaleHit(spot, m_Round);
                }
            }
            PublishBoxCycle();
            UpdatePickups(mapId, time);
            UpdateDropCycle(entities, mapId, m_Round);
        }

        private int m_Round = 0;
        private int m_KillsAtRoundStart, m_KillsRound = -1;

        private static int TotalKills()
        {
            int k = 0;
            for (int p = 0; p < 4; p++) k += BoxTracker.ReadInt(0x01C0A6C8 + p * 0x1D28 + 4);
            return k;
        }
        private bool m_GameFromStart;
        private int m_RoundReadTick = 0;
        private readonly BoxHitWatcher m_BoxHits = new BoxHitWatcher();
        private readonly SpecialRoundSignals m_SpecialSignals = new SpecialRoundSignals();
        private readonly PickupWatcher m_Pickups = new PickupWatcher();
        private readonly ScorePopups m_Popups = new ScorePopups();
        private readonly DropHud m_DropHud = new DropHud();

        private void UpdatePickups(string mapId, int time)
        {
            var r = m_Pickups.Tick(mapId, m_Round, m_BoxHits, time, m_Popups.New);
            lock (m_DropsLock) m_Drops.PlayersInGame = m_Pickups.PlayersInGame;
            lock (m_DropsLock)
            {
                // Someone has a perk now (bought or from a bottle).
                m_Drops.NotePerk(r.AnyPerk, m_Round);
                m_Drops.EveryoneHasAllPerks = r.EveryoneHasAllPerks;
                if (m_Drops.AnyPerkNow != r.AnyPerk) { m_Drops.AnyPerkNow = r.AnyPerk; m_SpecialShown = null; }
                m_Drops.AskGeorgeDeathMachine = m_AskGeorgeDm;
                if (r.FreePerk) { TrackerLog("free perk"); m_Drops.NoteFreePerk(mapId); m_DropCycleShown = null; }
                m_Drops.NoteRoundForStratTester(m_Round);
                if (r.WeaponTaken && mapId == "zombie_pentagon" && m_Drops.NoteThiefRound(m_Round))
                {
                    TrackerLog("weapon taken: thief round " + m_Round);
                    m_SpecialRoundSeen = m_Round;
                    m_SpecialShown = null;
                }
                if (r.SpawnPerks && !m_Drops.StratTester) { TrackerLog("perks at spawn: strat tester, power on, Fire Sale allowed"); m_Drops.NoteStratTester(m_Round); m_DropCycleShown = null; }
                // Drops picked up, from the screen (DropHud).
                bool fsWas = m_DropHud.FireSaleOn, dmWas = m_DropHud.DeathMachineOn;
                foreach (string found in m_DropHud.Tick(mapId, time, m_Popups.New))
                {
                    TrackerLog("drop " + found);
                    string drop = found;
                    int ago = 0;
                    int bar = found.IndexOf('|');
                    if (bar > 0) { drop = found.Substring(0, bar); int.TryParse(found.Substring(bar + 1), out ago); }
                    if (drop == "tesla") m_Drops.NoteGeorgeWaffe();
                    else if (drop == "nuke_cancel") m_Drops.CancelNuke();
                    else
                    {
                        int nukesBefore = m_Drops.Cycle.CountedOf("nuke");
                        m_Drops.OnPickup(drop, mapId, m_Round, m_BoxCycle, ago);
                        // Whether this Nuke went into the cycle (so a cancel takes back only it).
                        if (drop == "nuke") m_Drops.LastNukeCounted = m_Drops.Cycle.CountedOf("nuke") > nukesBefore;
                    }
                    m_DropCycleShown = null;
                }
                m_Drops.DeathMachineOnScreen = m_DropHud.DeathMachineOn;
                // Orange on / off as an icon comes or goes.
                if (fsWas != m_DropHud.FireSaleOn || dmWas != m_DropHud.DeathMachineOn) m_DropCycleShown = null;
                if (r.QuickRevive) m_Drops.NoteQuickRevive(true);
            }
            if (!r.PowerOn && !r.MaxAmmo && !r.PerkBought) return;
            if (r.MaxAmmo) TrackerLog("Max Ammo");
            if (r.PerkBought) TrackerLog("perk bought");
            if (r.PowerSwitchedNow) TrackerLog("power on");
            lock (m_DropsLock)
            {
                // Solo Death Machine: possible from power or Quick Revive,
                // whichever comes first. Ascension's monkeys: power and a perk.
                if (r.QuickRevive) m_Drops.NoteQuickRevive(true);
                if (r.PerkBought) m_Drops.NotePerk(true, m_Round);
                if (r.PowerOn) m_Drops.NotePowerOn(m_Round, r.PowerSwitchedNow);
                if (r.MaxAmmo) m_Drops.OnPickup("full_ammo", mapId, m_Round, m_BoxCycle);
                m_DropCycleShown = null;
                m_SpecialShown = null;
            }
        }
        private int m_SpecialRoundSeen = -1;
        private int m_PendingSpecialFrom = -1;  // a too-soon special signal, held for the chalk moving on
        private bool m_SpecialSignalOn;
        private int m_SpecialStartedAtTime = -100000;
        private DateTime m_RoundStartedAt = DateTime.MinValue;
        private int m_RoundStartedFor = -1;
        // A round with no special-round signal this long after it started
        // counts as a normal round (special rounds show from their start).
        private const double NormalRoundAfterSeconds = 25.0;

        // Moon's second teleport check: the fog switching between No Man's
        // Land and the Moon (works before the position is known).
        private bool? m_MoonOnNml;

        private void UpdateMoonFogTeleport(string mapId)
        {
            if (mapId != "zombie_moon") { m_MoonOnNml = null; return; }
            bool? now = SpecialRoundSignals.MoonOnNoMansLand();
            if (now == null) return;
            if (m_MoonOnNml != null && now != m_MoonOnNml)
            {
                lock (m_DropsLock) m_Drops.NoteTeleport(mapId, DateTime.UtcNow);
            }
            m_MoonOnNml = now;
        }

        private void UpdateSpecialSignals(string mapId)
        {
            int round = m_Round;
            if (round <= 0) return;
            if (round != m_RoundStartedFor) { m_RoundStartedFor = round; m_RoundStartedAt = DateTime.UtcNow; }
            // Dogs and monkeys show from the round's first moment; the thief
            // takes a while to show himself (no screen signal yet).
            double decide = mapId == "zombie_pentagon" ? NormalRoundAfterSeconds : 5.0;
            bool special = m_SpecialSignals.SpecialNow(mapId);
            // A special round counts for the round it starts in. The game
            // only undoes the special fog and melee range when the next round
            // properly begins, after the chalk has already moved on, so a
            // signal still on from the last round says nothing about this one.
            bool started = special && !m_SpecialSignalOn;
            m_SpecialSignalOn = special;
            lock (m_DropsLock)
            {
                if (!m_Drops.HasSpecialRounds(mapId)) return;
                // Special rounds come 4 or 5 rounds apart: with none seen by the
                // 5th round after the last one, this round is one. The player
                // can move it with - / + next to "Last ... round".
                m_Drops.RoundStartedAt = m_RoundStartedAt;
                m_Drops.RoundDecideSeconds = decide;
                int lastSpecial = m_Drops.LastSpecialRound();
                // Monkeys: the 5th round after, or later if put off for want of
                // a perk, once someone has one as the round starts.
                bool due = mapId == "zombie_cosmodrome"
                    ? lastSpecial > 0 && round >= lastSpecial + 5 && m_Drops.AnyPerkNow && (round == lastSpecial + 5 || m_Drops.IsNormalRound(round - 1))
                        && (DateTime.UtcNow - m_RoundStartedAt).TotalSeconds < 3
                    : lastSpecial > 0 && round == lastSpecial + 5;
                if (!started && due && !m_Drops.IsSpecialRound(round))
                {
                    TrackerLog("special round " + round + " assumed (5 rounds after the last)");
                    m_Drops.NoteSpecialRound(round, true);
                    m_SpecialRoundSeen = round;
                    m_SpecialShown = null;
                }
                if (started && m_Drops.SpecialTooSoon(round) && !m_Drops.IsSpecialRound(round))
                {
                    // Within 3 rounds of the last one: it can't be a special
                    // round. Unless the chalk is just about to move on (held
                    // for the new round, see the round change).
                    m_SpecialStartedAtTime = BoxTracker.currentGame?.TimeCount ?? 0;
                    m_PendingSpecialFrom = round;
                    TrackerLog("special round signal on round " + round + " ignored (within 3 rounds of the last)");
                }
                else if (started)
                {
                    m_SpecialStartedAtTime = BoxTracker.currentGame?.TimeCount ?? 0;
                    if (m_SpecialRoundSeen != round) TrackerLog("special round " + round);
                    m_Drops.NoteSpecialRound(round, true);
                    m_SpecialRoundSeen = round;
                }
                else if (!special && m_SpecialRoundSeen != round && (DateTime.UtcNow - m_RoundStartedAt).TotalSeconds >= decide)
                {
                    m_Drops.NoteNormalRound(round);
                }
            }
        }

        // Game time (as read by T5.TimeCount) below which the tracker counts
        // as having watched the game from its start.
        private const int GameStartWindow = 600;

        // ------------------------------------------------------------------
        // Save game / Load game: everything the tracker knows about the game
        // (drops and cycles, box order, special rounds, George, power, thief,
        // Moon), next to Evelyn's box stats in the same file.

        private const string StateMapKey = "T5CT-Map=", StateFromStartKey = "T5CT-FromStart=", StateDropsKey = "T5CT-Drops=", StateBoxKey = "T5CT-Box=";
        private volatile string[] m_LoadedState; // map, from start, drops, box: waiting for that map

        private void WriteTrackerState(System.IO.StringWriter toWrite)
        {
            string map = m_CycleMapId;
            if (map == null || IsShowingHostData) return;
            string drops, box;
            lock (m_DropsLock)
            {
                drops = TrackerState.Save(m_Drops);
                box = TrackerState.Save(m_BoxCycle);
            }
            toWrite.WriteLine();
            toWrite.WriteLine(StateMapKey + map);
            toWrite.WriteLine(StateFromStartKey + m_GameFromStart);
            toWrite.WriteLine(StateDropsKey + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(drops)));
            toWrite.WriteLine(StateBoxKey + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(box)));
        }

        // From Load game: kept until the tracker is on that map (now, if it is).
        // Returns false if the file has no tracker data (saved by Evelyn's
        // tracker or before this version).
        private bool ReadTrackerState(string[] fileText)
        {
            string Get(string key) => fileText.FirstOrDefault(x => x.StartsWith(key))?.Substring(key.Length);
            string map = Get(StateMapKey), fromStart = Get(StateFromStartKey), drops = Get(StateDropsKey), box = Get(StateBoxKey);
            if (string.IsNullOrEmpty(map) || drops == null || box == null) return false;
            try
            {
                m_LoadedState = new[]
                {
                    map, fromStart ?? "False",
                    System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(drops)),
                    System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(box)),
                };
                return true;
            }
            catch (FormatException) { return false; }
        }

        // On the scan thread, once the tracker is on the saved game's map.
        private void ApplyLoadedState(string mapId)
        {
            var state = m_LoadedState;
            if (state == null || state[0] != mapId) return;
            m_LoadedState = null;
            try
            {
                lock (m_DropsLock)
                {
                    TrackerState.LoadInto(m_Drops, state[2]);
                    TrackerState.LoadInto(m_BoxCycle, state[3]);
                    m_GameFromStart = bool.TryParse(state[1], out bool fs) && fs;
                    m_DropCycleShown = null;
                    m_SpecialShown = null;
                }
                m_BoxCycleShown = null;
                TrackerLog("loaded saved game data");
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex); // a damaged file: keep tracking as before
            }
        }

        // ------------------------------------------------------------------
        // Load game history: the "Game history" text file an older version
        // wrote during this game (drops by round, special rounds, box order),
        // for switching trackers mid-game. Applied once the tracker is on
        // that map, in place of what it has seen since it was opened.

        private class HistoryImport
        {
            public string MapId;
            public bool FromStart;
            public List<KeyValuePair<string, int>> Drops = new List<KeyValuePair<string, int>>(); // powerup, round ("george:" prefix = George's)
            public List<int> SpecialRounds = new List<int>();
            public List<string> BoxOrder = new List<string>();
            public List<string> UnknownSpots = new List<string>();
        }
        private volatile HistoryImport m_HistoryImport;

        private static readonly Dictionary<string, string> PowerupByName = new Dictionary<string, string>
        {
            { "Insta-Kill", "insta_kill" }, { "Double Points", "double_points" }, { "Max Ammo", "full_ammo" }, { "Nuke", "nuke" },
            { "Carpenter", "carpenter" }, { "Fire Sale", "fire_sale" }, { "Death Machine", "minigun" },
        };

        private void LoadGameHistoryClick(object sender, RoutedEventArgs e)
        {
            var dialog = new System.Windows.Forms.OpenFileDialog
            {
                Title = "Game history file from the other tracker (its \"Game history\" folder)",
                Filter = "Game history (*.txt)|*.txt",
            };
            string folder = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Game history");
            if (System.IO.Directory.Exists(folder)) dialog.InitialDirectory = folder;
            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

            HistoryImport import;
            try { import = ParseGameHistory(System.IO.File.ReadAllLines(dialog.FileName)); }
            catch (Exception ex) { Console.WriteLine(ex); import = null; }
            if (import == null)
            {
                System.Windows.Forms.MessageBox.Show("That doesn't look like a T5CT Game history file.", "Load game history");
                return;
            }
            var answer = System.Windows.Forms.MessageBox.Show(
                "Was that tracker running from the start of this game (before you loaded in)?",
                "Load game history", System.Windows.Forms.MessageBoxButtons.YesNo, System.Windows.Forms.MessageBoxIcon.Question);
            import.FromStart = answer == System.Windows.Forms.DialogResult.Yes;
            m_HistoryImport = import;
            string spots = string.Join(", ", BoxSpotPositions.For(import.MapId).Select(s => s.Name));
            if (import.UnknownSpots.Count > 0)
                System.Windows.Forms.MessageBox.Show("Box spots not recognised: " + string.Join(", ", import.UnknownSpots) + ".\n\nThis map's names: " + spots, "Load game history");
            else if (import.BoxOrder.Count == 0 && spots.Length > 0)
                System.Windows.Forms.MessageBox.Show("This file has no box order (older versions didn't write it), so the box is tracked from the next hit.\n\nTo add it, type the spots under BOX ORDER in the file, one per line, oldest first, and load it again.\n\nThis map's names: " + spots, "Load game history");
            if (m_CycleMapId != import.MapId)
                System.Windows.Forms.MessageBox.Show("Loaded. It will show once you're in that game's map.", "Load game history");
        }

        private static HistoryImport ParseGameHistory(string[] lines)
        {
            const string header = "Black Ops 1 Zombies - ";
            if (lines.Length == 0 || !lines[0].StartsWith(header)) return null;
            string mapName = lines[0].Substring(header.Length).Trim();
            string mapId = MapNames.FirstOrDefault(kv => kv.Value == mapName).Key;
            if (mapId == null) return null;
            var import = new HistoryImport { MapId = mapId };
            string section = "";
            foreach (string raw in lines.Skip(1))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("DROPS")) { section = "drops"; continue; }
                if (line.StartsWith("SPECIAL ROUNDS")) { section = "special"; continue; }
                if (line.StartsWith("BOX ORDER")) { section = "box"; continue; }
                if (line == "none yet") continue;
                if (section == "drops" && line.StartsWith("Round "))
                {
                    int colon = line.IndexOf(':');
                    if (colon < 0) continue;
                    int.TryParse(line.Substring(6, colon - 6).Trim(), out int round); // "Round ?" = 0
                    foreach (string part in line.Substring(colon + 1).Split(','))
                    {
                        string name = part.Trim();
                        bool george = name.EndsWith("(George's)");
                        int paren = name.IndexOf(" (", StringComparison.Ordinal);
                        if (paren >= 0) name = name.Substring(0, paren);
                        if (PowerupByName.TryGetValue(name, out string powerup))
                            import.Drops.Add(new KeyValuePair<string, int>((george ? "george:" : "") + powerup, round));
                    }
                }
                else if (section == "special")
                {
                    int colon = line.IndexOf(':');
                    if (colon < 0) continue;
                    foreach (string part in line.Substring(colon + 1).Split(','))
                        if (int.TryParse(part.Trim(), out int r) && r > 0) import.SpecialRounds.Add(r);
                }
                else if (section == "box")
                {
                    // "1. Name", or just the name (typed in by hand).
                    int dot = line.IndexOf(". ", StringComparison.Ordinal);
                    string spot = (dot >= 0 ? line.Substring(dot + 2) : line).Trim();
                    if (spot.StartsWith("?")) continue;
                    string known = BoxSpotPositions.For(mapId).Select(s => s.Name)
                        .FirstOrDefault(n => string.Equals(n, spot, StringComparison.OrdinalIgnoreCase));
                    if (known != null) import.BoxOrder.Add(known); else import.UnknownSpots.Add(spot);
                }
            }
            return import;
        }

        // On the scan thread, once the tracker is on that map.
        private void ApplyHistoryImport(string mapId)
        {
            var import = m_HistoryImport;
            if (import == null || import.MapId != mapId) return;
            m_HistoryImport = null;
            try
            {
                lock (m_DropsLock)
                {
                    var cycle = m_Drops.Cycle;
                    if (import.FromStart) cycle.Reset(mapId); else cycle.ResetUnknownHistory(mapId);
                    var pool = cycle.Pool.ToList();
                    // The file has each drop's round, not its time: spread
                    // them out in order, ending a minute ago.
                    var t0 = DateTime.UtcNow.AddSeconds(-60 - 30.0 * import.Drops.Count);
                    bool saleSeen = false, dmSeen = false;
                    for (int k = 0; k < import.Drops.Count; k++)
                    {
                        string p = import.Drops[k].Key;
                        bool george = p.StartsWith("george:");
                        if (george) p = p.Substring("george:".Length);
                        int round = import.Drops[k].Value;
                        if (p == "fire_sale") saleSeen = true;
                        if (p == "minigun") dmSeen = true;
                        var allowed = pool.Select(x => x == "carpenter" ? DropCycleTracker.Unknown
                            : x == "fire_sale" ? (saleSeen ? DropCycleTracker.Allowed : DropCycleTracker.Unknown)
                            : x == "minigun" ? (dmSeen ? DropCycleTracker.Allowed : DropCycleTracker.Unknown)
                            : DropCycleTracker.Allowed).ToArray();
                        if (round > 0) cycle.CurrentRound = round;
                        cycle.OnDropAt(p, allowed, round, t0.AddSeconds(30.0 * k), out _, out int index);
                        if (george) cycle.MarkGeorgeAt(index, out _);
                    }
                    if (m_Round > 0) cycle.CurrentRound = m_Round;
                    foreach (int r in import.SpecialRounds) m_Drops.NoteSpecialRound(r);
                    // A Death Machine needs the power on.
                    if (dmSeen) m_Drops.NotePowerOn(0, false);
                    m_GameFromStart = import.FromStart;
                    m_DropCycleShown = null;
                    m_SpecialShown = null;
                }
                // No box order in the file (older versions never wrote it):
                // keep the box as this tracker has seen it.
                if (import.BoxOrder.Count > 0)
                {
                    m_BoxCycle.Reset();
                    m_BoxCycle.LoadSpots(mapId);
                    m_BoxCycle.WatchedFromStart = import.FromStart;
                    foreach (string name in import.BoxOrder)
                    {
                        int spot = m_BoxCycle.SpotIndex(name);
                        if (spot >= 0) m_BoxCycle.OnHit(spot, m_Round);
                    }
                }
                m_BoxCycleShown = null;
                TrackerLog("loaded game history: " + import.Drops.Count + " drops, " + import.BoxOrder.Count + " box spots");
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }
        }

        private void ResetCycles(string status)
        {
            m_Round = 0;
            m_BoxCycle.Reset();
            m_BoxHits.Reset();
            m_SpecialSignals.Reset();
            m_MoonOnNml = null;
            m_Pickups.Reset();
            m_Popups.Reset();
            m_DropHud.Reset();
            m_SpecialRoundSeen = -1;
            m_SpecialSignalOn = false;
            m_KillsRound = -1;
            m_RoundStartedFor = -1;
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
            PublishBoxHistory(); // the box order (panel section and Game history file)

            string status, title, subtitle = "", summoned = "";
            var entries = new List<CycleEntry>();
            var locks = new List<StatRow>();

            if (!m_BoxCycle.HasSpots)
            {
                status = title = m_CycleMapId == "zombie_cod5_prototype" || m_CycleMapId == null ? "No moving box on this map" : "Box spots not added for this map yet";
            }
            else
            {
                // Never where the box is: players find it themselves. The cycle
                // only moves on once the box has been used at its new spot.
                var view = m_BoxCycle.PlayerView(out string newCycle, out bool pending);
                string here = m_BoxCycle.RevealedName;
                title = m_BoxCycle.FireSale || m_DropHud.FireSaleOn ? "Fire Sale"
                    : here != null ? "Box at " + here
                    : m_BoxCycle.EverUsed ? "Box moved"
                    : "Box location unknown";
                summoned = m_BoxCycle.SummonedAt != null ? "summoned at " + m_BoxCycle.SummonedAt : "";

                string cycleText = newCycle == "YES" ? " (new cycle)" : newCycle == "MAYBE" ? " (may be a new cycle)" : "";
                subtitle = !m_BoxCycle.EverUsed ? "Hit the box to start tracking"
                    : pending ? ""
                    : "Next move can go to" + cycleText;
                status = (subtitle.Length > 0 ? title + ": " + subtitle : title) + (summoned.Length > 0 ? " (" + summoned + ")" : "");

                foreach (var kv in view)
                {
                    if (kv.Value == BoxCycleTracker.SpotState.Current)
                    {
                        entries.Add(CycleEntry.Chip(kv.Key + " (here)", "here"));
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
                    string rounds = "round " + string.Join(", ", again);
                    int minLeft = Math.Max(0, again.Min() - now), maxLeft = Math.Max(0, again.Max() - now);
                    string left = maxLeft == 0 ? "can be hacked again now"
                        : minLeft == maxLeft ? minLeft + (minLeft == 1 ? " round" : " rounds") + " left"
                        : minLeft + "-" + maxLeft + " rounds left";
                    locks.Add(new StatRow
                    {
                        Label = l.Name + " · hacked round " + l.HackedRound,
                        Name = l.Name,
                        Detail = "· hacked round " + l.HackedRound,
                        Value = "again " + rounds + " · " + left,
                        Color = l.LockedNow ? ChipLockedText : ChipMaybeText,
                    });
                }
            }

            // Only touch the window when something changed.
            string signature = status + "|" + title + "|" + summoned + "|" + string.Join(",", entries.Select(e => e.Name + e.Kind)) + "|" + string.Join(",", locks.Select(l => l.Label + l.Value));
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
                SetValue(BoxSummonedProperty, summoned);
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
            add("box_cycle.summoned", (string)GetValue(BoxSummonedProperty));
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
            SetValue(BoxSummonedProperty, values.TryGetValue("box_cycle.summoned", out string summonedAt) ? summonedAt : "");
            SetValue(BoxLocksProperty, new ObservableCollection<StatRow>(locks));
            SetValue(ShowBoxLocksProperty, locks.Count > 0);
            SetValue(BoxCycleStatusProperty, status);
            SetValue(BoxCycleEntriesProperty, new ObservableCollection<CycleEntry>(entries));
        }
    }
}
