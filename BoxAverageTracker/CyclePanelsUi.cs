using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace BoxAverageTracker
{
    // A label / value line in a cycle panel section.
    public class StatRow
    {
        public string Label { get; set; }
        public string Value { get; set; }
        // Shows - / + to fix the value (the last George max round).
        public bool Adjustable { get; set; }
        // Optional split of Label for the hack-lock rows: the spot's name in
        // bold, then a grey detail ("· hacked round 14").
        private string m_Name;
        public string Name { get => m_Name ?? Label; set => m_Name = value; }
        public string Detail { get; set; }
        public Brush Color { get; set; }
    }

    // Properties behind the cycle panels (design option A): a section per
    // thing tracked, coloured chips, label / value rows, big counters.
    public partial class MainWindow
    {
        private static DependencyProperty Prop<T>(string name, T value) =>
            DependencyProperty.Register(name, typeof(T), typeof(MainWindow), new PropertyMetadata(value));

        // Box
        public static DependencyProperty BoxTitleProperty = Prop("BoxTitle", "Box: waiting for Black Ops 1");
        public static DependencyProperty BoxSubtitleProperty = Prop("BoxSubtitle", "");
        public static DependencyProperty BoxSummonedProperty = Prop("BoxSummoned", "");
        public static DependencyProperty BoxLocksProperty = Prop("BoxLocks", new ObservableCollection<StatRow>());
        public static DependencyProperty ShowBoxLocksProperty = Prop("ShowBoxLocks", false);

        // Pack-a-Punch (Call of the Dead)
        public static DependencyProperty PapTitleProperty = Prop("PapTitle", "");
        public static DependencyProperty PapEntriesProperty = Prop("PapEntries", new ObservableCollection<CycleEntry>());

        // Drops
        public static DependencyProperty DropTitleProperty = Prop("DropTitle", "Drops: waiting for Black Ops 1");
        public static DependencyProperty DropCountProperty = Prop("DropCount", "");

        // Special rounds / George / Astronaut
        public static DependencyProperty ShowSpecialProperty = Prop("ShowSpecial", false);
        public static DependencyProperty SpecialTitleProperty = Prop("SpecialTitle", "");
        public static DependencyProperty SpecialCountProperty = Prop("SpecialCount", "");
        public static DependencyProperty SpecialRowsProperty = Prop("SpecialRows", new ObservableCollection<StatRow>());
        public static DependencyProperty SpecialNoteProperty = Prop("SpecialNote", "");

        // Moon
        public static DependencyProperty MoonDropsLeftProperty = Prop("MoonDropsLeft", "");
        public static DependencyProperty MoonDropsLimitProperty = Prop("MoonDropsLimit", "");

        private static readonly Brush RowValueBrush = FrozenBrush(232, 236, 235);

        private void SetOnUi(DependencyProperty p, object value) => Dispatcher.Invoke(() => SetValue(p, value));

        private string m_SpecialShown;
        private string m_MoonShown;

        private void PublishSpecial(string mapId)
        {
            var s = m_Drops.BuildSpecial(mapId, m_Round);
            string sig = s == null ? "" : s.Title + "|" + s.Count + "|" + string.Join(";", s.Rows.Select(r => r.Key + "=" + r.Value)) + "|" + s.Note;
            if (sig == m_SpecialShown) return;
            m_SpecialShown = sig;
            Dispatcher.Invoke(() =>
            {
                SetValue(ShowSpecialProperty, s != null);
                SetValue(SpecialTitleProperty, s?.Title ?? "");
                SetValue(SpecialCountProperty, s?.Count ?? "");
                SetValue(SpecialRowsProperty, new ObservableCollection<StatRow>((s?.Rows ?? new List<KeyValuePair<string, string>>())
                    .Select(r => new StatRow { Label = r.Key, Value = r.Value, Color = RowValueBrush, Adjustable = r.Key == "Last George max" && s.Count != "0 GM's" && !r.Value.StartsWith("none") })));
                SetValue(SpecialNoteProperty, s?.Note ?? "");
            });
        }

        private void PublishMoon(string mapId)
        {
            if (mapId != "zombie_moon") return;
            int limit = DropWatcher.DropLimit(mapId);
            string sig = m_Drops.DropsLeft(mapId).ToString();
            if (sig == m_MoonShown) return;
            m_MoonShown = sig;
            Dispatcher.Invoke(() =>
            {
                SetValue(MoonDropsLeftProperty, m_Drops.DropsLeft(mapId).ToString());
                SetValue(MoonDropsLimitProperty, " / " + limit);
            });
        }

        // Link encoding: name:kind;... and label=value;...
        private static string CleanLink(string s) => (s ?? "").Replace(";", " ").Replace(":", " ").Replace("=", " ").Replace("\t", " ");

        private static string EncodeChips(IEnumerable<CycleEntry> chips) => string.Join(";", chips.Select(e => CleanLink(e.Name) + ":" + e.Kind));

        private static List<CycleEntry> DecodeChips(string text)
        {
            var list = new List<CycleEntry>();
            foreach (string part in (text ?? "").Split(';'))
            {
                int colon = part.LastIndexOf(':');
                if (colon <= 0) continue;
                var chip = CycleEntry.Chip(part.Substring(0, colon), part.Substring(colon + 1));
                if (chip.Name == "Carpenter" && chip.Kind != "used") chip.Opacity = 0.5; // faded until one drops
                list.Add(chip);
            }
            return list;
        }

        // Label and value are split by a tab: the link's own Clean() turns
        // every "=" in a value into a space, which used to wipe these rows
        // (the George section and Moon hack locks came through empty).
        private static string EncodeRows(IEnumerable<StatRow> rows) => string.Join(";", (rows ?? Enumerable.Empty<StatRow>()).Select(r => CleanLink(r.Label) + "\t" + CleanLink(r.Value)));

        private static List<StatRow> DecodeRows(string text, Brush color)
        {
            var list = new List<StatRow>();
            foreach (string part in (text ?? "").Split(';'))
            {
                int tab = part.IndexOf('\t');
                if (tab <= 0) continue;
                string label = part.Substring(0, tab);
                var row = new StatRow { Label = label, Value = part.Substring(tab + 1), Color = color };
                // Hack-lock rows: bold spot name, then the grey detail.
                int dot = label.IndexOf(" · ");
                if (dot > 0) { row.Name = label.Substring(0, dot); row.Detail = label.Substring(dot + 1); }
                list.Add(row);
            }
            return list;
        }

        private void AddPanelsToSnapshot(Action<string, string> add)
        {
            add("ui.pap_title", (string)GetValue(PapTitleProperty));
            add("ui.pap", EncodeChips((ObservableCollection<CycleEntry>)GetValue(PapEntriesProperty)));
            add("ui.drop_title", (string)GetValue(DropTitleProperty));
            add("ui.drop_count", (string)GetValue(DropCountProperty));
            add("ui.special_show", (bool)GetValue(ShowSpecialProperty) ? "1" : "0");
            add("ui.special_title", (string)GetValue(SpecialTitleProperty));
            add("ui.special_count", (string)GetValue(SpecialCountProperty));
            add("ui.special_rows", EncodeRows((ObservableCollection<StatRow>)GetValue(SpecialRowsProperty)));
            add("ui.special_note", (string)GetValue(SpecialNoteProperty));
            add("ui.moon_left", (string)GetValue(MoonDropsLeftProperty));
            add("ui.moon_limit", (string)GetValue(MoonDropsLimitProperty));
        }

        private void ApplyPanelsFromSnapshot(Dictionary<string, string> values)
        {
            string V(string k) => values.TryGetValue(k, out string v) ? v : "";
            SetValue(PapTitleProperty, V("ui.pap_title"));
            SetValue(ShowPapProperty, V("ui.pap_title").Length > 0);
            var papChips = DecodeChips(V("ui.pap"));
            foreach (var c in papChips) c.Key = "pap:" + c.Name.Replace(" (here)", ""); // clickable on a partner too
            SetValue(PapEntriesProperty, new ObservableCollection<CycleEntry>(papChips));
            SetValue(DropTitleProperty, V("ui.drop_title"));
            SetValue(DropCountProperty, V("ui.drop_count"));
            SetValue(ShowSpecialProperty, V("ui.special_show") == "1");
            SetValue(SpecialTitleProperty, V("ui.special_title"));
            SetValue(SpecialCountProperty, V("ui.special_count"));
            var specialRows = DecodeRows(V("ui.special_rows"), RowValueBrush);
            if (V("ui.george_adjust") == "1") foreach (var r in specialRows) if (r.Label == "Last George max") r.Adjustable = true;
            SetValue(SpecialRowsProperty, new ObservableCollection<StatRow>(specialRows));
            SetValue(SpecialNoteProperty, V("ui.special_note"));
            SetValue(MoonDropsLeftProperty, V("ui.moon_left"));
            SetValue(MoonDropsLimitProperty, V("ui.moon_limit"));
        }
    }
}
