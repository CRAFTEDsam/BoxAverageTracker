using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BoxAverageTracker
{
    // One round of the drop history: "R5" and that round's drops.
    public class HistoryRow
    {
        public string Label { get; set; }
        public ObservableCollection<CycleEntry> Chips { get; set; }
    }

    // Drop history and box order, from the start of the game. Only what the
    // player could know: drops someone was near, picked up or marked, and
    // box spots once the box was hit there.
    public partial class MainWindow
    {
        // In-app history sections: off unless turned on (the text file is the main record).
        public static DependencyProperty OptDropHistoryProperty = SavedOption("OptDropHistory", false);
        public static DependencyProperty OptBoxHistoryProperty = SavedOption("OptBoxHistory", false);

        public static DependencyProperty DropHistoryRowsProperty = Prop("DropHistoryRows", new ObservableCollection<HistoryRow>());
        public static DependencyProperty ShowDropHistoryProperty = Prop("ShowDropHistory", false);
        public static DependencyProperty BoxHistoryEntriesProperty = Prop("BoxHistoryEntries", new ObservableCollection<CycleEntry>());
        public static DependencyProperty ShowBoxHistoryProperty = Prop("ShowBoxHistory", false);

        private string m_DropHistoryShown, m_BoxHistoryShown;

        // Called from PublishDropCycle (inside m_DropsLock).
        private void PublishDropHistory()
        {
            var items = m_Drops.Cycle.History();
            string special = m_Drops.SpecialRoundsLine(m_CycleMapId);
            string sig = string.Join(",", items.Select(h => h.Index + h.Powerup + h.Round + h.Kind)) + "|" + special;
            if (sig == m_DropHistoryShown) return;
            m_DropHistoryShown = sig;
            m_DropHistoryText = items.GroupBy(h => h.Round).OrderBy(g => g.Key).Select(g =>
                (g.Key > 0 ? "Round " + g.Key : "Round ?") + ": " + string.Join(", ", g.Select(h => DropWatcher.Pretty(h.Powerup)
                    + (h.Kind == "maybe" ? " (George's or the cycle's)" : h.Kind == "george" ? " (George's)" : "")))).ToList();
            m_SpecialHistoryText = special;
            WriteHistoryFile();

            var rows = items.GroupBy(h => h.Round).OrderByDescending(g => g.Key).Select(g => new HistoryRow
            {
                Label = g.Key > 0 ? "R" + g.Key : "R?",
                Chips = new ObservableCollection<CycleEntry>(g.Select(HistoryChip)),
            }).ToList();

            Dispatcher.Invoke(() =>
            {
                SetValue(DropHistoryRowsProperty, new ObservableCollection<HistoryRow>(rows));
                SetValue(ShowDropHistoryProperty, rows.Count > 0);
            });
        }

        private static CycleEntry HistoryChip(DropCycleTracker.HistoryItem h)
        {
            // grey: from the cycle; light purple: George's or the cycle's (not
            // known yet); blue: George's.
            string kind = h.Kind == "maybe" ? "maybe" : h.Kind == "george" ? "george" : "current";
            var chip = CycleEntry.Chip(DropWatcher.Pretty(h.Powerup), kind == "george" ? "current" : kind);
            if (kind == "george") { chip.Color = GeorgeChipText; chip.Background = GeorgeChipBack; }
            chip.Icon = CycleEntry.DropIcon(h.Powerup);
            chip.Key = "h:" + h.Index;
            chip.HistPowerup = h.Powerup;
            chip.HistKind = h.Kind;
            chip.Clickable = true;
            chip.HistoryTip = chip.Name
                + (h.Kind == "maybe" ? " (George's or the cycle's)" : h.Kind == "george" ? " (George's)" : "")
                + (h.Round > 0 ? ", round " + h.Round : "")
                + "\nDouble-click: remove\nRight-click: more";
            return chip;
        }

        public static readonly Brush GeorgeChipText = FrozenBrush(111, 183, 232), GeorgeChipBack = FrozenBrush(20, 40, 56);

        // Called from PublishBoxCycle.
        private void PublishBoxHistory()
        {
            var history = m_BoxCycle.History;
            string sig = string.Join(",", history.Select(h => h.Spot + ":" + h.Revealed));
            if (sig == m_BoxHistoryShown) return;
            m_BoxHistoryShown = sig;
            m_BoxHistoryText = history.Select((h, i) => (i + 1) + ". " + (h.Revealed ? m_BoxCycle.SpotName(h.Spot) : "? (not hit there)")).ToList();
            WriteHistoryFile();

            var chips = new List<CycleEntry>();
            for (int i = 0; i < history.Count; i++)
            {
                var h = history[i];
                string name = h.Revealed ? m_BoxCycle.SpotName(h.Spot) : "?";
                var chip = CycleEntry.Chip((i + 1) + ". " + name, "current");
                chip.HistoryTip = h.Revealed ? name : "Not hit there, so not known";
                if (!h.Revealed) chip.Opacity = 0.6;
                chips.Add(chip);
            }
            Dispatcher.Invoke(() =>
            {
                SetValue(BoxHistoryEntriesProperty, new ObservableCollection<CycleEntry>(chips));
                SetValue(ShowBoxHistoryProperty, chips.Count > 0);
            });
        }

        // ------------------------------------------------------------------
        // Text file: "Game history" folder next to the tracker, one file per
        // game, rewritten whenever the drops or box order change.
        // ------------------------------------------------------------------
        private readonly object m_HistoryFileLock = new object();
        private List<string> m_DropHistoryText = new List<string>(), m_BoxHistoryText = new List<string>();
        private string m_HistoryFile, m_HistoryMap, m_SpecialHistoryText;
        private const int GameHistoryFilesKept = 2; // this game and the one before
        private DateTime m_HistoryStart;

        private static readonly Dictionary<string, string> MapNames = new Dictionary<string, string>
        {
            { "zombie_cod5_prototype", "Nacht der Untoten" }, { "zombie_cod5_asylum", "Verruckt" },
            { "zombie_cod5_sumpf", "Shi No Numa" }, { "zombie_cod5_factory", "Der Riese" },
            { "zombie_theater", "Kino der Toten" }, { "zombie_pentagon", "Five" },
            { "zombie_cosmodrome", "Ascension" }, { "zombie_coast", "Call of the Dead" },
            { "zombie_temple", "Shangri-La" }, { "zombie_moon", "Moon" },
        };

        // A new game: the next write starts a new file.
        private void StartHistoryFile(string mapId)
        {
            lock (m_HistoryFileLock)
            {
                m_HistoryFile = null;
                m_HistoryMap = mapId;
                m_HistoryStart = DateTime.Now;
                m_DropHistoryText = new List<string>();
                m_BoxHistoryText = new List<string>();
                m_SpecialHistoryText = null;
            }
            m_DropHistoryShown = null;
            m_BoxHistoryShown = null;
        }

        private void WriteHistoryFile()
        {
            lock (m_HistoryFileLock)
            {
                if (m_HistoryMap == null || (m_DropHistoryText.Count == 0 && m_BoxHistoryText.Count == 0)) return;
                try
                {
                    string map = MapNames.TryGetValue(m_HistoryMap, out string n) ? n : m_HistoryMap;
                    if (m_HistoryFile == null)
                    {
                        string folder = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Game history");
                        System.IO.Directory.CreateDirectory(folder);
                        m_HistoryFile = System.IO.Path.Combine(folder, map + " " + m_HistoryStart.ToString("yyyy-MM-dd_HH-mm-ss") + ".txt");
                        DeleteOldGameHistory(folder, m_HistoryFile);
                    }
                    var lines = new List<string>
                    {
                        "Black Ops 1 Zombies - " + map,
                        "Game started " + m_HistoryStart.ToString("yyyy-MM-dd HH:mm:ss"),
                        "Only what players could know: drops someone was near, picked up or marked, and box spots once the box was hit there.",
                        "",
                        "DROPS (oldest first)",
                    };
                    lines.AddRange(m_DropHistoryText.Count > 0 ? m_DropHistoryText : new List<string> { "none yet" });
                    if (m_SpecialHistoryText != null)
                    {
                        lines.Add("");
                        lines.Add("SPECIAL ROUNDS (their Max Ammos are not in the drops above)");
                        lines.Add(m_SpecialHistoryText);
                    }
                    lines.Add("");
                    lines.Add("BOX ORDER");
                    lines.AddRange(m_BoxHistoryText.Count > 0 ? m_BoxHistoryText : new List<string> { "none yet" });
                    System.IO.File.WriteAllLines(m_HistoryFile, lines);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex); // a locked or read-only folder: the panel still works
                }
            }
        }

        // Only the newest games are kept: when a new game's file is made, the
        // older ones go, so the folder never holds more than GameHistoryFilesKept.
        private static void DeleteOldGameHistory(string folder, string newFile)
        {
            try
            {
                var old = new System.IO.DirectoryInfo(folder).GetFiles("*.txt")
                    .Where(f => !string.Equals(f.FullName, System.IO.Path.GetFullPath(newFile), StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(f => f.CreationTimeUtc)
                    .Skip(GameHistoryFilesKept - 1);
                foreach (var f in old)
                {
                    try { f.Delete(); } catch (Exception ex) { Console.WriteLine(ex); }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }
        }

        // ------------------------------------------------------------------
        // Fixing the drop history.
        // ------------------------------------------------------------------
        private static int HistoryIndex(object sender) =>
            sender is FrameworkElement el && el.DataContext is CycleEntry c && c.Key != null && c.Key.StartsWith("h:")
                ? int.Parse(c.Key.Substring(2)) : -1;

        private void HistChipClick(object sender, MouseButtonEventArgs e)
        {
            int index = HistoryIndex(sender);
            if (index < 0) return;
            e.Handled = true; // not a window drag
            if (e.ClickCount >= 2)
            {
                if (IsShowingHostData) SendToHost("DO histremove " + index);
                else FixHistory(w => w.RemoveHistory(index));
            }
        }

        private void HistChipRightClick(object sender, MouseButtonEventArgs e)
        {
            int index = HistoryIndex(sender);
            if (index < 0) return;
            e.Handled = true; // not the window's own menu

            var menu = new ContextMenu();
            var remove = new MenuItem { Header = "Remove this drop (it wasn't from the cycle)" };
            bool linked = IsShowingHostData;
            remove.Click += (s, a) => { if (linked) SendToHost("DO histremove " + index); else FixHistory(w => w.RemoveHistory(index)); };
            menu.Items.Add(remove);

            var insert = new MenuItem { Header = "Add a missed drop before this one" };
            List<string> pool;
            pool = linked ? m_LinkPool.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList()
                          : m_Drops.Cycle.Pool.ToList(); // no lock on the UI thread (see FixHistory)
            foreach (string p in pool)
            {
                string powerup = p;
                var item = new MenuItem { Header = DropWatcher.Pretty(p) };
                item.Click += (s, a) => { if (linked) SendToHost("DO histinsert " + index + " " + powerup); else FixHistory(w => w.InsertHistory(index, powerup)); };
                insert.Items.Add(item);
            }
            menu.Items.Add(insert);

            if ((linked || m_CycleMapId == "zombie_coast") && (sender as FrameworkElement)?.DataContext is CycleEntry c && c.Name == DropWatcher.Pretty("full_ammo"))
            {
                var george = new MenuItem { Header = "This Max Ammo was George's" };
                george.Click += (s, a) => { if (linked) SendToHost("DO histgeorge " + index); else FixHistory(w => w.MarkGeorgeHistory(index)); };
                menu.Items.Add(george);
            }

            menu.PlacementTarget = sender as UIElement;
            menu.IsOpen = true;
        }

        // Link: the drop history as "R5|3.full_ammo.george,4.nuke.current;R4|...".
        private static string EncodeDropHistory(IEnumerable<HistoryRow> rows) =>
            string.Join(";", (rows ?? Enumerable.Empty<HistoryRow>()).Select(r => r.Label + "|" +
                string.Join(",", r.Chips.Select(c => (c.Key ?? "h:-1").Substring(2) + "." + c.HistPowerup + "." + c.HistKind))));

        private static List<HistoryRow> DecodeDropHistory(string text)
        {
            var rows = new List<HistoryRow>();
            foreach (string part in (text ?? "").Split(';'))
            {
                int bar = part.IndexOf('|');
                if (bar <= 0) continue;
                var chips = new List<CycleEntry>();
                foreach (string c in part.Substring(bar + 1).Split(','))
                {
                    var f = c.Split('.');
                    if (f.Length != 3 || !int.TryParse(f[0], out int index)) continue;
                    chips.Add(HistoryChip(new DropCycleTracker.HistoryItem { Index = index, Powerup = f[1], Kind = f[2], Round = 0 }));
                }
                rows.Add(new HistoryRow { Label = part.Substring(0, bar), Chips = new ObservableCollection<CycleEntry>(chips) });
            }
            return rows;
        }

        private void FixHistory(Action<DropWatcher> fix)
        {
            // Not on the UI thread: the scan thread can hold this lock while it waits for the UI.
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                fix(m_Drops);
                m_DropCycleShown = null;
                m_SpecialShown = null;
                m_MoonShown = null;
                PublishDropCycle(m_CycleMapId);
            } });
        }
    }
}
