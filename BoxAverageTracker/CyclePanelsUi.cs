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
        public static DependencyProperty SpecialRowsProperty = Prop("SpecialRows", new ObservableCollection<StatRow>());
        public static DependencyProperty ShowSpecialBigProperty = Prop("ShowSpecialBig", false);
        public static DependencyProperty ShowGeorgeButtonProperty = Prop("ShowGeorgeButton", false);
        public static DependencyProperty SpecialBigLabelProperty = Prop("SpecialBigLabel", "");
        public static DependencyProperty SpecialBigValueProperty = Prop("SpecialBigValue", "");
        public static DependencyProperty SpecialNoteProperty = Prop("SpecialNote", "");

        // Moon
        public static DependencyProperty MoonDropsLeftProperty = Prop("MoonDropsLeft", "");
        public static DependencyProperty MoonDropsLimitProperty = Prop("MoonDropsLimit", "");
        public static DependencyProperty MoonTimerLabelProperty = Prop("MoonTimerLabel", "");
        public static DependencyProperty MoonTimerValueProperty = Prop("MoonTimerValue", "");
        public static DependencyProperty MoonLightsProperty = Prop("MoonLights", new ObservableCollection<Brush>());

        private static readonly Brush LightGreen = FrozenBrush(59, 209, 111);
        private static readonly Brush LightRed = FrozenBrush(90, 34, 36);
        private static readonly Brush RowValueBrush = FrozenBrush(232, 236, 235);

        private void SetOnUi(DependencyProperty p, object value) => Dispatcher.Invoke(() => SetValue(p, value));

        private string m_SpecialShown;
        private string m_MoonShown;

        private void PublishSpecial(string mapId)
        {
            var s = m_Drops.BuildSpecial(mapId, m_Round);
            string sig = s == null ? "" : s.Title + "|" + string.Join(";", s.Rows.Select(r => r.Key + "=" + r.Value)) + "|" + s.BigLabel + s.BigValue + "|" + s.Note;
            if (sig == m_SpecialShown) return;
            m_SpecialShown = sig;
            Dispatcher.Invoke(() =>
            {
                SetValue(ShowSpecialProperty, s != null);
                SetValue(ShowGeorgeButtonProperty, mapId == "zombie_coast");
                SetValue(SpecialTitleProperty, s?.Title ?? "");
                SetValue(SpecialRowsProperty, new ObservableCollection<StatRow>((s?.Rows ?? new List<KeyValuePair<string, string>>())
                    .Select(r => new StatRow { Label = r.Key, Value = r.Value, Color = RowValueBrush })));
                SetValue(ShowSpecialBigProperty, s != null && s.BigValue.Length > 0);
                SetValue(SpecialBigLabelProperty, s?.BigLabel ?? "");
                SetValue(SpecialBigValueProperty, s?.BigValue ?? "");
                SetValue(SpecialNoteProperty, s?.Note ?? "");
            });
        }

        private void PublishMoon(string mapId)
        {
            if (mapId != "zombie_moon") return;
            int limit = DropWatcher.DropLimit(mapId);
            int green = m_Drops.MoonLightsGreen;
            string label, value;
            double? left = m_Drops.MoonSecondsLeft;
            if (m_Drops.MoonGateOpen == true) { label = ""; value = "open"; }
            else if (left != null) { var t = TimeSpan.FromSeconds(Math.Ceiling(left.Value)); label = "opens in"; value = string.Format("{0}:{1:00}", (int)t.TotalMinutes, t.Seconds); }
            else if (m_Drops.MoonGateOpen == false) { label = "opens 2:00 after"; value = "next round"; }
            else { label = ""; value = ""; }

            string sig = m_Drops.DropsLeft(mapId) + "|" + green + "|" + label + "|" + value;
            if (sig == m_MoonShown) return;
            m_MoonShown = sig;
            Dispatcher.Invoke(() =>
            {
                SetValue(MoonDropsLeftProperty, m_Drops.DropsLeft(mapId).ToString());
                SetValue(MoonDropsLimitProperty, " / " + limit);
                SetValue(MoonTimerLabelProperty, label);
                SetValue(MoonTimerValueProperty, value);
                var lights = (ObservableCollection<Brush>)GetValue(MoonLightsProperty);
                if (lights.Count != 4 || lights.Count(b => b == LightGreen) != green)
                {
                    SetValue(MoonLightsProperty, new ObservableCollection<Brush>(Enumerable.Range(0, 4).Select(i => i < green ? LightGreen : LightRed)));
                }
            });
        }

        // Link encoding: name:kind;... and label=value;...
        private static string CleanLink(string s) => (s ?? "").Replace(";", " ").Replace(":", " ").Replace("=", " ");

        private static string EncodeChips(IEnumerable<CycleEntry> chips) => string.Join(";", chips.Select(e => CleanLink(e.Name) + ":" + e.Kind));

        private static List<CycleEntry> DecodeChips(string text)
        {
            var list = new List<CycleEntry>();
            foreach (string part in (text ?? "").Split(';'))
            {
                int colon = part.LastIndexOf(':');
                if (colon <= 0) continue;
                var chip = CycleEntry.Chip(part.Substring(0, colon), part.Substring(colon + 1));
                if (chip.Name == "Carpenter") chip.Opacity = 0.4; // always faded
                list.Add(chip);
            }
            return list;
        }

        private static string EncodeRows(IEnumerable<StatRow> rows) => string.Join(";", (rows ?? Enumerable.Empty<StatRow>()).Select(r => CleanLink(r.Label) + "=" + CleanLink(r.Value)));

        private static List<StatRow> DecodeRows(string text, Brush color)
        {
            var list = new List<StatRow>();
            foreach (string part in (text ?? "").Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                list.Add(new StatRow { Label = part.Substring(0, eq), Value = part.Substring(eq + 1), Color = color });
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
            add("ui.special_rows", EncodeRows((ObservableCollection<StatRow>)GetValue(SpecialRowsProperty)));
            add("ui.special_big_label", (string)GetValue(SpecialBigLabelProperty));
            add("ui.special_big", (string)GetValue(SpecialBigValueProperty));
            add("ui.special_note", (string)GetValue(SpecialNoteProperty));
            add("ui.moon_left", (string)GetValue(MoonDropsLeftProperty));
            add("ui.moon_limit", (string)GetValue(MoonDropsLimitProperty));
            add("ui.moon_timer_label", (string)GetValue(MoonTimerLabelProperty));
            add("ui.moon_timer", (string)GetValue(MoonTimerValueProperty));
            add("ui.moon_lights", ((ObservableCollection<Brush>)GetValue(MoonLightsProperty)).Count(b => b == LightGreen).ToString());
        }

        private void ApplyPanelsFromSnapshot(Dictionary<string, string> values)
        {
            string V(string k) => values.TryGetValue(k, out string v) ? v : "";
            SetValue(PapTitleProperty, V("ui.pap_title"));
            SetValue(ShowPapProperty, V("ui.pap_title").Length > 0);
            SetValue(PapEntriesProperty, new ObservableCollection<CycleEntry>(DecodeChips(V("ui.pap"))));
            SetValue(DropTitleProperty, V("ui.drop_title"));
            SetValue(DropCountProperty, V("ui.drop_count"));
            SetValue(ShowSpecialProperty, V("ui.special_show") == "1");
            SetValue(SpecialTitleProperty, V("ui.special_title"));
            SetValue(SpecialRowsProperty, new ObservableCollection<StatRow>(DecodeRows(V("ui.special_rows"), RowValueBrush)));
            SetValue(SpecialBigLabelProperty, V("ui.special_big_label"));
            SetValue(SpecialBigValueProperty, V("ui.special_big"));
            SetValue(ShowSpecialBigProperty, V("ui.special_big").Length > 0);
            SetValue(SpecialNoteProperty, V("ui.special_note"));
            SetValue(MoonDropsLeftProperty, V("ui.moon_left"));
            SetValue(MoonDropsLimitProperty, V("ui.moon_limit"));
            SetValue(MoonTimerLabelProperty, V("ui.moon_timer_label"));
            SetValue(MoonTimerValueProperty, V("ui.moon_timer"));
            int.TryParse(V("ui.moon_lights"), out int green);
            SetValue(MoonLightsProperty, new ObservableCollection<Brush>(Enumerable.Range(0, 4).Select(i => i < green ? LightGreen : LightRed)));
        }
    }
}
