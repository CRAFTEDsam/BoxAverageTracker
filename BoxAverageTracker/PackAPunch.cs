using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace BoxAverageTracker
{
    // Call of the Dead: where Pack-a-Punch is and where it can go next.
    //
    // zombie_coast_lighthouse.gsc: after power, PaP sinks, searches for
    // 100-120 s, then rises at a random one of the 3 spots (pp0 ship, pp1
    // front/beach, pp2 out back; players call them Spawn, Stam and Jug)
    // other than the one it just left, stays at
    // least 2:00 and repeats.
    //
    // The game picks the new spot (and moves the machine underground below
    // it) a few seconds before it rises. To give nothing away early, the
    // tracker only takes a spot once the machine has risen and stood still,
    // visible, for a moment: after it has landed.
    public class PackAPunchTracker
    {
        public const string MapId = "zombie_coast";
        private const string ModelPrefix = "zombie_vending_packapunch";
        private const int SpotCount = 3;
        private const double LandedAfterSeconds = 1.5;
        private const float StillDistance = 4f;
        private const float SameSpotDistance = 200f;

        private class Spot { public float X, Y, Z; public string Name; }

        private readonly List<Spot> m_Spots = new List<Spot>();
        private Spot m_Current;     // where it landed last; null while it is moving
        private Spot m_LastLanded;
        private float m_X, m_Y, m_Z;
        private bool m_HavePosition;
        private DateTime m_StillSince;
        // Seen rising out of the ground since its last landing. Its spot before
        // power (where it sits at the start, not one of the 3) never rises, so
        // it is never taken as a landing.
        private bool m_SawRise;
        private bool m_SeenBeforePower; // watched it at its start spot before power

        public void Reset()
        {
            m_Spots.Clear();
            m_Current = null;
            m_LastLanded = null;
            m_HavePosition = false;
            m_SawRise = false;
            m_SeenBeforePower = false;
        }

        // Returns the line to show ("" when not on Call of the Dead).
        // For the panel: title, spots it can go to next, and the spot it left
        // or is at (cannot be next).
        // The 3 spots, which every player knows: always all listed.
        public static readonly string[] SpotNames = { "Stamin-Up", "Juggernog", "Spawn" };

        public string Title { get; private set; } = "";
        public string HereName { get; private set; }   // landed here (red chip)
        public string LeftName { get; private set; }   // moving, left here (orange chip)

        public string Update(List<T5Entity> entities, T5NameCache names, string mapId, bool powerOn, BoxCycleTracker box)
        {
            string text = UpdateText(entities, names, mapId, powerOn, box);
            HereName = null;
            LeftName = null;
            if (mapId != MapId) { Title = ""; return text; }
            // Tracking starts with power: Pack-a-Punch first comes up then.
            if (!powerOn) { Title = "Pack-a-Punch comes out after power"; return text; }

            Title = m_Current != null ? "Pack-a-Punch at " + m_Current.Name
                : m_LastLanded != null ? "Pack-a-Punch moving"
                : "Pack-a-Punch coming up";
            HereName = m_Current?.Name;
            LeftName = m_Current == null ? m_LastLanded?.Name : null;
            return text;
        }

        private string UpdateText(List<T5Entity> entities, T5NameCache names, string mapId, bool powerOn, BoxCycleTracker box)
        {
            if (mapId != MapId)
            {
                return "";
            }
            var now = DateTime.UtcNow;

            T5Entity? machine = null;
            foreach (var e in entities)
            {
                if (e.Hidden || !names.Model(e.ModelIndex).StartsWith(ModelPrefix)) continue;
                if (machine == null || e.Number < machine.Value.Number) machine = e;
            }

            if (machine == null)
            {
                // Sunk and hidden: searching for its next spot.
                m_HavePosition = false;
                m_Current = null;
            }
            else
            {
                var m = machine.Value;
                if (!powerOn) m_SeenBeforePower = true;
                if (!m_HavePosition || Dist(m.X, m.Y, m.Z, m_X, m_Y, m_Z) > StillDistance)
                {
                    // Rising: same spot, higher than before.
                    if (m_HavePosition && powerOn && m.Z > m_Z + 1f && Math.Abs(m.X - m_X) < 64f && Math.Abs(m.Y - m_Y) < 64f) m_SawRise = true;
                    m_X = m.X; m_Y = m.Y; m_Z = m.Z;
                    m_HavePosition = true;
                    m_StillSince = now;
                    if (m_Current != null && Dist(m.X, m.Y, m.Z, m_Current.X, m_Current.Y, m_Current.Z) > StillDistance)
                    {
                        m_Current = null; // it started sinking
                    }
                }
                else if (powerOn && (m_SawRise || !m_SeenBeforePower) && m_Current == null && (now - m_StillSince).TotalSeconds >= LandedAfterSeconds)
                {
                    // Landed (before power it only shows at its start spot).
                    var spot = m_Spots.FirstOrDefault(s => Dist(s.X, s.Y, s.Z, m_X, m_Y, m_Z) <= SameSpotDistance);
                    if (spot == null)
                    {
                        spot = new Spot { X = m_X, Y = m_Y, Z = m_Z, Name = NameFor(m_X, m_Y, entities, names, box) };
                        m_Spots.Add(spot);
                    }
                    m_Current = spot;
                    m_LastLanded = spot;
                    m_SawRise = false;
                }
            }

            if (!powerOn)
            {
                return "Pack-a-Punch: comes out after power";
            }
            if (m_Current != null)
            {
                return "Pack-a-Punch: " + m_Current.Name + "  ·  next: " + Others(m_Current);
            }
            if (m_LastLanded == null)
            {
                return "Pack-a-Punch: moving  ·  can land at any of the " + SpotCount + " spots";
            }
            return "Pack-a-Punch: moving (left " + m_LastLanded.Name + ")  ·  can land at: " + Others(m_LastLanded);
        }

        private string Others(Spot from)
        {
            var parts = m_Spots.Where(s => s != from).Select(s => s.Name).ToList();
            int unseen = SpotCount - m_Spots.Count;
            if (unseen == 1) parts.Add("the spot not seen yet");
            else if (unseen >= 2) parts.Add(m_Spots.Count == 1 ? "either other spot" : "a spot not seen yet");
            return parts.Count == 1 ? parts[0] : string.Join(", ", parts.Take(parts.Count - 1)) + " or " + parts[parts.Count - 1];
        }

        // The 3 spots are by Juggernog, Stamin-Up and the spawn box: name a
        // spot after whichever of those is nearest.
        private static string NameFor(float x, float y, List<T5Entity> entities, T5NameCache names, BoxCycleTracker box)
        {
            var anchors = new List<Tuple<string, float, float>>();
            foreach (var e in entities)
            {
                string model = names.Model(e.ModelIndex);
                if (model.StartsWith("zombie_vending_jugg")) anchors.Add(Tuple.Create("Juggernog", e.X, e.Y));
                else if (model.StartsWith("zombie_vending_marathon")) anchors.Add(Tuple.Create("Stamin-Up", e.X, e.Y));
            }
            foreach (var s in box.Spots)
            {
                if (s.Name == "Spawn") anchors.Add(Tuple.Create("Spawn", s.X, s.Y));
            }

            string best = null;
            float bestDist = float.MaxValue;
            foreach (var a in anchors)
            {
                float d = (a.Item2 - x) * (a.Item2 - x) + (a.Item3 - y) * (a.Item3 - y);
                if (d < bestDist) { bestDist = d; best = a.Item1; }
            }
            return best ?? string.Format("spot at ({0:0}, {1:0})", x, y);
        }

        private static float Dist(float ax, float ay, float az, float bx, float by, float bz)
        {
            float dx = ax - bx, dy = ay - by, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    public partial class MainWindow
    {
        public static DependencyProperty PapStatusProperty = DependencyProperty.Register("PapStatus", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
        public static DependencyProperty ShowPapProperty = DependencyProperty.Register("ShowPap", typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

        public string PapStatus
        {
            get => Dispatcher.Invoke(() => (string)GetValue(PapStatusProperty));
            set => Dispatcher.Invoke(() => { SetValue(PapStatusProperty, value); SetValue(ShowPapProperty, !string.IsNullOrEmpty(value)); });
        }

        private readonly PackAPunchTracker m_Pap = new PackAPunchTracker();
        private string m_PapShown = null;

        // Pack-a-Punch spot it's at now: red like a used spot, without the strike-through.
        private static CycleEntry HereChip(string name)
        {
            var chip = CycleEntry.Chip(name + " (here)", "used");
            chip.Decorations = null;
            return chip;
        }

        private void UpdatePap(List<T5Entity> entities, string mapId, bool powerOn)
        {
            string text = m_Pap.Update(entities, m_CycleNames, mapId, powerOn, m_BoxCycle);
            if (text != m_PapShown)
            {
                m_PapShown = text;
                PapStatus = text;
                var chips = PackAPunchTracker.SpotNames.Select(n =>
                    n == m_Pap.HereName ? HereChip(n)                       // red: it's here, so not next
                    : n == m_Pap.LeftName ? CycleEntry.Chip(n, "later")      // orange: moving or gone from here
                    : CycleEntry.Chip(n, "next")).ToList();
                if (m_Pap.Title.Length == 0) chips.Clear();
                Dispatcher.Invoke(() =>
                {
                    SetValue(PapTitleProperty, m_Pap.Title);
                    SetValue(PapEntriesProperty, new ObservableCollection<CycleEntry>(chips));
                });
            }
        }

        private void ResetPap()
        {
            m_Pap.Reset();
            m_PapShown = null;
            PapStatus = "";
            Dispatcher.Invoke(() =>
            {
                SetValue(PapTitleProperty, "");
                SetValue(PapEntriesProperty, new ObservableCollection<CycleEntry>());
            });
        }

        private void AddPapToSnapshot(Action<string, string> add)
        {
            add("pap.status", (string)GetValue(PapStatusProperty));
        }

        private void ApplyPapFromSnapshot(Dictionary<string, string> values)
        {
            string text = values.TryGetValue("pap.status", out string s) ? s : "";
            SetValue(PapStatusProperty, text);
            SetValue(ShowPapProperty, text.Length > 0);
        }
    }
}
