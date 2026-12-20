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
    //
    // What it shows is only what a player knows. The lighthouse beam that
    // points at Pack-a-Punch can't be seen from everywhere, so a landing is
    // only shown once a player has been near that spot (RevealDistance), or
    // the player clicks the spot's chip to say "it's here". Likewise it only
    // shows "moving" if a player was near when it sank. Otherwise the panel
    // keeps showing where it was last seen.
    public class PackAPunchTracker
    {
        public const string MapId = "zombie_coast";
        private const string ModelPrefix = "zombie_vending_packapunch";
        private const int SpotCount = 3;
        private const double LandedAfterSeconds = 1.5;
        private const float StillDistance = 4f;
        private const float SameSpotDistance = 200f;
        // A player this close to a spot can see the machine there (used only
        // until the blind areas below are filled in).
        private const float RevealDistance = 750f;

        // Areas where the lighthouse beam can't be seen (boxes in map
        // units: x, y and height ranges). While every player is inside one,
        // a new landing isn't shown; once a player has been outside them all
        // for 3 s it is. A spot already shown stays shown, and its sinking is
        // shown wherever the players are.
        // One floor of a closed-off area: its outline (a walked polygon, a
        // circle, or a box) and the height of its floor. The height it covers
        // is set from the floor (FinishAreas): from half a player's height
        // below it (for tracking error) to 2.5 players above it (for jumping),
        // but never past the floor of an area above it, so a big ground floor
        // doesn't reach into smaller floors over it.
        public class Area
        {
            public string Name;
            public float FloorZ;
            public float[] Polygon;                  // x1, y1, x2, y2, ... (walked outline)
            public float CenterX, CenterY, Radius;   // circle, if Radius > 0
            public float MinX, MaxX, MinY, MaxY;     // box, otherwise
            public float MinZ = float.MinValue, MaxZ = float.MaxValue;

            public bool ContainsXY(float x, float y)
            {
                if (Polygon != null && Polygon.Length >= 6)
                {
                    bool inside = false;
                    int n = Polygon.Length / 2;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        float xi = Polygon[2 * i], yi = Polygon[2 * i + 1], xj = Polygon[2 * j], yj = Polygon[2 * j + 1];
                        if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
                    }
                    return inside;
                }
                if (Radius > 0) return (x - CenterX) * (x - CenterX) + (y - CenterY) * (y - CenterY) <= Radius * Radius;
                return x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;
            }

            public bool Contains(float x, float y, float z) => z >= MinZ && z <= MaxZ && ContainsXY(x, y);

            // Rough bounds across the map, to find areas stacked over each other.
            public void Bounds(out float x0, out float y0, out float x1, out float y1)
            {
                if (Polygon != null && Polygon.Length >= 6)
                {
                    x0 = y0 = float.MaxValue; x1 = y1 = float.MinValue;
                    for (int i = 0; i < Polygon.Length; i += 2)
                    {
                        x0 = Math.Min(x0, Polygon[i]); x1 = Math.Max(x1, Polygon[i]);
                        y0 = Math.Min(y0, Polygon[i + 1]); y1 = Math.Max(y1, Polygon[i + 1]);
                    }
                }
                else if (Radius > 0) { x0 = CenterX - Radius; x1 = CenterX + Radius; y0 = CenterY - Radius; y1 = CenterY + Radius; }
                else { x0 = MinX; x1 = MaxX; y0 = MinY; y1 = MaxY; }
            }
        }

        private const float PlayerHeight = 72f; // standing player, in map units
        public static readonly List<Area> BlindAreas = FinishAreas(new List<Area>
        {
            // Filled in from walked recordings (Debug: record walked area).
        });

        // Heights: half a player below the floor to 2.5 players above it,
        // cut off at the floor of any area stacked above.
        private static List<Area> FinishAreas(List<Area> areas)
        {
            foreach (var a in areas)
            {
                a.MinZ = a.FloorZ - PlayerHeight * 0.5f;
                a.MaxZ = a.FloorZ + PlayerHeight * 2.5f;
            }
            foreach (var a in areas)
            {
                a.Bounds(out float ax0, out float ay0, out float ax1, out float ay1);
                foreach (var b in areas)
                {
                    if (b == a || b.FloorZ <= a.FloorZ || b.FloorZ >= a.MaxZ) continue;
                    b.Bounds(out float bx0, out float by0, out float bx1, out float by1);
                    bool overlap = ax0 <= bx1 && bx0 <= ax1 && ay0 <= by1 && by0 <= ay1;
                    if (overlap) a.MaxZ = b.FloorZ;
                }
            }
            return areas;
        }
        private const double OutsideSeconds = 3.0;
        private DateTime m_OutsideSince = DateTime.MaxValue;

        private static bool InBlindArea(T5Entity p) => BlindAreas.Any(a => a.Contains(p.X, p.Y, p.Z));

        // What the player knows (all the panel shows).
        private string m_ShownHere;   // seen landed here
        private string m_ShownLeft;   // seen leaving here (moving)
        // Moving / landed are heard (sound cues), so always shown; only the
        // spot needs sight.
        private bool m_ShownMoving;   // it's moving (spot it left in m_ShownLeft, if known)
        private bool m_ShownLanded;   // it has landed, spot not seen

        // The player says Pack-a-Punch is at this spot (clicked its chip).
        public void MarkHere(string name)
        {
            if (!SpotNames.Contains(name)) return;
            m_ShownHere = name;
            m_ShownLeft = null;
            m_ShownMoving = false;
            m_ShownLanded = false;
        }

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
            m_ShownHere = null;
            m_ShownLeft = null;
            m_OutsideSince = DateTime.MaxValue;
            m_ShownMoving = false;
            m_ShownLanded = false;
        }

        // Returns the line to show ("" when not on Call of the Dead).
        // For the panel: title, spots it can go to next, and the spot it left
        // or is at (cannot be next).
        // The 3 spots, which every player knows: always all listed.
        public static readonly string[] SpotNames = { "Stamin-Up", "Juggernog", "Spawn" };

        public string Title { get; private set; } = "";
        public string HereName { get; private set; }   // landed here (red chip)
        public string LeftName { get; private set; }   // left here: grey while moving, red once it has landed elsewhere
        public bool LandedUnseen => m_ShownLanded;

        public string Update(List<T5Entity> entities, T5NameCache names, string mapId, bool powerOn, BoxCycleTracker box)
        {
            string text = UpdateText(entities, names, mapId, powerOn, box);
            HereName = null;
            LeftName = null;
            if (mapId != MapId) { Title = ""; return text; }
            // Tracking starts with power: Pack-a-Punch first comes up then.
            if (!powerOn) { Title = "Pack-a-Punch comes out after power"; return text; }
            Title = m_ShownHere != null ? "Pack-a-Punch at " + m_ShownHere
                : m_ShownMoving ? "Pack-a-Punch moving"
                : m_ShownLanded ? "Pack-a-Punch landed (spot not seen)"
                : "Pack-a-Punch not seen yet";
            HereName = m_ShownHere;
            LeftName = m_ShownHere == null ? m_ShownLeft : null;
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

            // Only what a player could see.
            var players = entities.Where(e => e.Number < 4).ToList();
            bool canSeeLanding;
            if (BlindAreas.Count > 0)
            {
                // Someone outside the blind areas for 3 s can see the beam.
                bool anyOutside = players.Any(p => !InBlindArea(p));
                if (!anyOutside) m_OutsideSince = DateTime.MaxValue;
                else if (m_OutsideSince == DateTime.MaxValue) m_OutsideSince = now;
                canSeeLanding = anyOutside && (now - m_OutsideSince).TotalSeconds >= OutsideSeconds;
            }
            else
            {
                // No areas yet: a player near the spot.
                canSeeLanding = m_Current != null && players.Any(p => { var sp = m_Current; return (p.X - sp.X) * (p.X - sp.X) + (p.Y - sp.Y) * (p.Y - sp.Y) <= RevealDistance * RevealDistance; });
            }

            if (m_Current != null)
            {
                if (m_ShownHere != m_Current.Name && canSeeLanding)
                {
                    m_ShownHere = m_Current.Name; m_ShownLeft = null; m_ShownMoving = false; m_ShownLanded = false;
                }
                else if (m_ShownHere != m_Current.Name && m_ShownMoving)
                {
                    // Heard it land, spot not seen.
                    m_ShownMoving = false; m_ShownLanded = true; m_ShownHere = null;
                }
            }
            else if (m_LastLanded != null && !m_ShownMoving)
            {
                // Heard it sink. Name the spot it left only if that was seen.
                m_ShownLeft = m_ShownHere == m_LastLanded.Name ? m_ShownHere : null;
                m_ShownHere = null;
                m_ShownMoving = true;
                m_ShownLanded = false;
            }

            if (m_ShownHere != null)
            {
                return "Pack-a-Punch: " + m_ShownHere + "  ·  next: " + string.Join(", ", SpotNames.Where(n => n != m_ShownHere));
            }
            if (m_ShownMoving)
            {
                return m_ShownLeft != null
                    ? "Pack-a-Punch: moving (left " + m_ShownLeft + ")  ·  can land at: " + string.Join(", ", SpotNames.Where(n => n != m_ShownLeft))
                    : "Pack-a-Punch: moving";
            }
            if (m_ShownLanded)
            {
                return "Pack-a-Punch: landed, spot not seen" + (m_ShownLeft != null ? "  ·  not at " + m_ShownLeft : "");
            }
            return "Pack-a-Punch: not seen yet";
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

        // Pack-a-Punch spot it's at now: orange, the same as the box's spot.
        private static CycleEntry HereChip(string name) => CycleEntry.Chip(name + " (here)", "here");

        private void UpdatePap(List<T5Entity> entities, string mapId, bool powerOn)
        {
            string text = m_Pap.Update(entities, m_CycleNames, mapId, powerOn, m_BoxCycle);
            if (text != m_PapShown)
            {
                m_PapShown = text;
                PapStatus = text;
                var chips = PackAPunchTracker.SpotNames.Select(n =>
                {
                    var c = n == m_Pap.HereName ? HereChip(n)                       // orange: it's here, so not next
                        : n == m_Pap.LeftName ? CycleEntry.Chip(n, m_Pap.LandedUnseen ? "used" : "current") // grey: moving; red: landed elsewhere (spot not seen)
                        : CycleEntry.Chip(n, "next");
                    c.Key = "pap:" + n; // click: "Pack-a-Punch is here"
                    return c;
                }).ToList();
                if (m_Pap.Title.Length == 0) chips.Clear();
                Dispatcher.Invoke(() =>
                {
                    SetValue(PapTitleProperty, m_Pap.Title);
                    SetValue(PapEntriesProperty, new ObservableCollection<CycleEntry>(chips));
                });
            }
        }

        // Click a Pack-a-Punch spot: the player saw it there.
        private void PapChipClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!(sender is FrameworkElement el && el.DataContext is CycleEntry chip && chip.Key != null && chip.Key.StartsWith("pap:"))) return;
            e.Handled = true; // not a window drag
            string name = chip.Key.Substring(4);
            if (IsShowingHostData) { SendToHost("DO papseen " + name); return; }
            MarkPapHere(name);
        }

        private void MarkPapHere(string name)
        {
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                m_Pap.MarkHere(name);
                m_PapShown = null;
            } });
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
