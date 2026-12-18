using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxAverageTracker
{
    // Finds powerup drops in game memory (read-only), decides which ones came
    // from the drop cycle, and feeds them to DropCycleTracker.
    //
    // Not from the cycle, and left out automatically:
    //  - perk bottles, bonfire sales, bonus points (never cycle drops)
    //  - Call of the Dead, George's death drop: a Death Machine / Wunderwaffe
    //    (same model) that spawns with a perk bottle next to it
    //
    // Maybe from the cycle (both kept open, never decided by the tracker):
    //  - Call of the Dead: a Max Ammo from a zombie George electrified (the
    //    blue ones). It can be George's Max Ammo or a normal cycle drop, and
    //    the player cannot tell which, so the tracker must not either.
    // Anything else out of the cycle (dog round Max Ammo, Easter egg
    // Wunderwaffe...) can be taken back with "Undo last drop".
    public class DropWatcher
    {
        private static readonly Dictionary<string, string> PowerupModels = new Dictionary<string, string>
        {
            { "zombie_skull", "insta_kill" },
            { "zombie_x2_icon", "double_points" },
            { "zombie_ammocan", "full_ammo" },
            { "zombie_bomb", "nuke" },
            { "zombie_carpenter", "carpenter" },
            { "zombie_firesale", "fire_sale" },
            { "zombie_pickup_minigun", "minigun" },
            { "zombie_revive", "all_revive" },
            { "zombie_pickup_perk_bottle", "free_perk" },
            { "zombie_pickup_bonfire", "bonfire_sale" },
            { "zombie_z_money_icon", "bonus_points" },
        };

        // Call of the Dead: level._ZOMBIE_ACTOR_FLAG_ELECTRIFIED = 2, stored
        // in the actor's client flags (setclientflag 0x8063C0: actor pointer
        // at entity +0x13C, flags at actor +0xE4).
        private const string CotdMapId = "zombie_coast";
        private const int ElectrifiedBit = 1 << 2;
        private const int ActorClientFlagsOffset = 0xE4;

        private const double ClassifyDelaySeconds = 0.4;
        private const double GeorgePairSeconds = 1.5;
        private const float GeorgePairDistance = 200f;
        private const double ElectrifiedMemorySeconds = 1.5;
        private const float ElectrifiedDistance = 120f;
        private const double PickedUpBeforeSeconds = 24.0; // powerups time out after ~26 s
        private const double DeathMachineSeconds = 30.0;

        private class Seen
        {
            public string Powerup;   // what it was when it first appeared: this is what the cycle gave
            public string Current;   // what it shows now (Shangri-La monkeys and Moon's Hacker change it)
            public float X, Y, Z;
            public DateTime Spawned;
            public int Round;
            public int[] AllowedAtSpawn;
            public bool Classified;
            public bool FromCycle;
        }

        private class Electrified
        {
            public float X, Y, Z;
            public DateTime LastSeen;
        }

        private readonly Dictionary<int, Seen> m_Powerups = new Dictionary<int, Seen>();
        private readonly List<Seen> m_RecentPerkBottles = new List<Seen>();
        private readonly Dictionary<int, Electrified> m_Electrified = new Dictionary<int, Electrified>();

        private DateTime m_DeathMachineUntil = DateTime.MinValue;
        private DateTime m_DeathMachineUnsureUntil = DateTime.MinValue;
        private bool m_KnowsFromStart;

        public DropCycleTracker Cycle { get; } = new DropCycleTracker();
        public bool PowerOn { get; private set; }
        public string LastEvent { get; private set; } = "";

        public void Reset(string mapId, bool fromStartOfGame)
        {
            m_Powerups.Clear();
            m_RecentPerkBottles.Clear();
            m_Electrified.Clear();
            m_DeathMachineUntil = DateTime.MinValue;
            m_DeathMachineUnsureUntil = DateTime.MinValue;
            m_KnowsFromStart = fromStartOfGame;
            PowerOn = false;
            LastEvent = "";

            if (fromStartOfGame) Cycle.Reset(mapId);
            else Cycle.ResetUnknownHistory(mapId);
        }

        // What is allowed right now, per pool entry, from visible things.
        public int[] AllowedNow(BoxCycleTracker box)
        {
            var now = DateTime.UtcNow;
            var pool = Cycle.Pool;
            var a = new int[pool.Count];

            for (int i = 0; i < pool.Count; i++)
            {
                switch (pool[i])
                {
                    case "fire_sale":
                        if (box.FireSale) a[i] = DropCycleTracker.NotAllowed;
                        else if (box.MovesSeen > 0) a[i] = DropCycleTracker.Allowed;
                        else a[i] = m_KnowsFromStart && box.WatchedFromStart ? DropCycleTracker.NotAllowed : DropCycleTracker.Unknown;
                        break;

                    case "minigun":
                        if (now < m_DeathMachineUntil) a[i] = DropCycleTracker.NotAllowed;
                        else if (now < m_DeathMachineUnsureUntil) a[i] = DropCycleTracker.Unknown;
                        else if (PowerOn) a[i] = DropCycleTracker.Allowed;
                        else a[i] = DropCycleTracker.Unknown; // solo + Quick Revive allows it before power
                        break;

                    case "carpenter":   // needs 5 fully torn-down windows: not tracked
                    case "all_revive":  // needs someone down: not tracked
                        a[i] = DropCycleTracker.Unknown;
                        break;

                    default:
                        a[i] = DropCycleTracker.Allowed;
                        break;
                }
            }
            return a;
        }

        // Returns true when the cycle changed.
        public bool Scan(List<T5Entity> entities, T5NameCache names, string mapId, BoxCycleTracker box, int round)
        {
            var now = DateTime.UtcNow;
            bool changed = false;

            // Power: perk machines switch to their "_on" model.
            if (!PowerOn && entities.Any(e => { string m = names.Model(e.ModelIndex); return m.StartsWith("zombie_vending_") && m.EndsWith("_on"); }))
            {
                PowerOn = true;
            }

            if (mapId == CotdMapId)
            {
                TrackElectrified(entities, now);
            }

            int[] allowed = AllowedNow(box);
            var present = new HashSet<int>();

            foreach (var ent in entities)
            {
                string model = names.Model(ent.ModelIndex);
                if (!PowerupModels.TryGetValue(model, out string powerup))
                {
                    continue;
                }

                present.Add(ent.Number);
                if (m_Powerups.TryGetValue(ent.Number, out Seen known))
                {
                    // Already seen. It may move (a monkey carrying it) or change
                    // type (Shangri-La monkeys flip it, Moon's Hacker swaps it):
                    // the cycle only counts what it was when it first appeared.
                    known.Current = powerup;
                    continue;
                }

                var seen = new Seen
                {
                    Powerup = powerup, Current = powerup, X = ent.X, Y = ent.Y, Z = ent.Z,
                    Spawned = now, AllowedAtSpawn = allowed, Round = round,
                };
                m_Powerups[ent.Number] = seen;

                if (powerup == "free_perk")
                {
                    m_RecentPerkBottles.Add(seen);
                }
            }

            // Powerups that went away: a Death Machine gone well before its
            // timeout was picked up, so another one cannot drop for 30 s.
            foreach (int number in m_Powerups.Keys.Where(k => !present.Contains(k)).ToList())
            {
                var gone = m_Powerups[number];
                m_Powerups.Remove(number);

                if (gone.Current == "minigun")
                {
                    double life = (now - gone.Spawned).TotalSeconds;
                    if (life < PickedUpBeforeSeconds) m_DeathMachineUntil = now.AddSeconds(DeathMachineSeconds);
                    else m_DeathMachineUnsureUntil = now.AddSeconds(DeathMachineSeconds);
                }
                if (!gone.Classified)
                {
                    changed |= Classify(gone, mapId);
                }
            }

            foreach (var seen in m_Powerups.Values.Where(s => !s.Classified && (now - s.Spawned).TotalSeconds >= ClassifyDelaySeconds).ToList())
            {
                changed |= Classify(seen, mapId);
            }

            m_RecentPerkBottles.RemoveAll(p => (now - p.Spawned).TotalSeconds > 10);
            return changed;
        }

        private bool Classify(Seen seen, string mapId)
        {
            seen.Classified = true;

            switch (seen.Powerup)
            {
                case "free_perk":
                case "bonfire_sale":
                case "bonus_points":
                    LastEvent = Pretty(seen.Powerup) + " (not from the cycle)";
                    return true;
            }

            // A reward that comes with a perk bottle next to it: George's death
            // drop on Call of the Dead (Death Machine / Wunderwaffe), the end of
            // a monkey round on Ascension (Max Ammo).
            if ((seen.Powerup == "minigun" || seen.Powerup == "full_ammo") && m_RecentPerkBottles.Any(p =>
                Math.Abs((p.Spawned - seen.Spawned).TotalSeconds) <= GeorgePairSeconds && Dist(p, seen) <= GeorgePairDistance))
            {
                LastEvent = mapId == CotdMapId ? "George's weapon drop (not from the cycle)" : Pretty(seen.Powerup) + " reward (not from the cycle)";
                return true;
            }

            if (mapId == CotdMapId && seen.Powerup == "full_ammo" && m_Electrified.Values.Any(z =>
                (seen.Spawned - z.LastSeen).TotalSeconds <= ElectrifiedMemorySeconds && Dist(z, seen) <= ElectrifiedDistance))
            {
                // George's or the cycle's: not knowable, so keep both.
                Cycle.OnPossibleDrop(seen.Powerup, seen.AllowedAtSpawn, seen.Round);
                LastEvent = "Max Ammo from a blue zombie (George's or the cycle's)";
                return true;
            }

            seen.FromCycle = true;
            Cycle.OnDrop(seen.Powerup, seen.AllowedAtSpawn);
            LastEvent = Pretty(seen.Powerup);
            return true;
        }

        private void TrackElectrified(List<T5Entity> entities, DateTime now)
        {
            foreach (var ent in entities)
            {
                if (ent.ActorPointer == 0) continue;
                int flags = BoxTracker.ReadInt(ent.ActorPointer + ActorClientFlagsOffset);
                if ((flags & ElectrifiedBit) == 0) continue;

                m_Electrified[ent.Number] = new Electrified { X = ent.X, Y = ent.Y, Z = ent.Z, LastSeen = now };
            }

            foreach (int key in m_Electrified.Where(kv => (now - kv.Value.LastSeen).TotalSeconds > 5).Select(kv => kv.Key).ToList())
            {
                m_Electrified.Remove(key);
            }
        }

        private static float Dist(Seen a, Seen b) => Dist(a.X, a.Y, a.Z, b.X, b.Y, b.Z);
        private static float Dist(Electrified a, Seen b) => Dist(a.X, a.Y, a.Z, b.X, b.Y, b.Z);
        private static float Dist(float ax, float ay, float az, float bx, float by, float bz)
        {
            float dx = ax - bx, dy = ay - by, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public static string Pretty(string powerup)
        {
            switch (powerup)
            {
                case "insta_kill": return "Insta-Kill";
                case "double_points": return "Double Points";
                case "full_ammo": return "Max Ammo";
                case "nuke": return "Nuke";
                case "carpenter": return "Carpenter";
                case "fire_sale": return "Fire Sale";
                case "minigun": return "Death Machine";
                case "all_revive": return "Revive All";
                case "free_perk": return "Perk Bottle";
                case "bonfire_sale": return "Bonfire Sale";
                case "bonus_points": return "Bonus Points";
            }
            return powerup;
        }
    }

    // "Drop cycle" panel.
    public partial class MainWindow
    {
        private static readonly Brush CycleLaterBrush = FrozenBrush(255, 155, 50);

        public static DependencyProperty ShowDropCycleProperty = DependencyProperty.Register("ShowDropCycle", typeof(bool), typeof(MainWindow), new PropertyMetadata(false, SaveApplicationConfig));
        public static DependencyProperty DropCycleStatusProperty = DependencyProperty.Register("DropCycleStatus", typeof(string), typeof(MainWindow), new PropertyMetadata("waiting for Black Ops 1"));
        public static DependencyProperty DropCycleEntriesProperty = DependencyProperty.Register("DropCycleEntries", typeof(ObservableCollection<CycleEntry>), typeof(MainWindow), new PropertyMetadata(new ObservableCollection<CycleEntry>()));
        public static DependencyProperty DropCycleLastProperty = DependencyProperty.Register("DropCycleLast", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
        public static DependencyProperty DropCycleGeorgeProperty = DependencyProperty.Register("DropCycleGeorge", typeof(string), typeof(MainWindow), new PropertyMetadata(""));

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
        public ObservableCollection<CycleEntry> DropCycleEntries
        {
            get => Dispatcher.Invoke(() => (ObservableCollection<CycleEntry>)GetValue(DropCycleEntriesProperty));
            set => Dispatcher.Invoke(() => SetValue(DropCycleEntriesProperty, value));
        }
        public string DropCycleGeorge
        {
            get => Dispatcher.Invoke(() => (string)GetValue(DropCycleGeorgeProperty));
            set => Dispatcher.Invoke(() => SetValue(DropCycleGeorgeProperty, value));
        }
        public string DropCycleLast
        {
            get => Dispatcher.Invoke(() => (string)GetValue(DropCycleLastProperty));
            set => Dispatcher.Invoke(() => SetValue(DropCycleLastProperty, value));
        }

        private readonly DropWatcher m_Drops = new DropWatcher();
        private readonly object m_DropsLock = new object();
        private string m_DropCycleShown = null;

        private void ToggleShowDropCycle(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) ShowDropCycle = menuItem.IsChecked;
        }

        private void UndoLastDropClick(object sender, RoutedEventArgs e)
        {
            lock (m_DropsLock)
            {
                string last = m_Drops.Cycle.LastDrop;
                if (m_Drops.Cycle.Undo())
                {
                    DropCycleLast = "undid " + DropWatcher.Pretty(last);
                    m_DropCycleShown = null;
                    PublishDropCycle(m_CycleMapId);
                }
            }
        }

        // Called from UpdateCycles on every scan.
        private void UpdateDropCycle(List<T5Entity> entities, string mapId, int round)
        {
            lock (m_DropsLock)
            {
                m_Drops.Scan(entities, m_CycleNames, mapId, m_BoxCycle, round);
                PublishDropCycle(mapId);
            }
        }

        private void ResetDropCycle(string mapId, bool fromStartOfGame)
        {
            lock (m_DropsLock)
            {
                m_Drops.Reset(mapId, fromStartOfGame);
                m_DropCycleShown = null;
            }
        }

        private void ClearDropCycleDisplay(string status)
        {
            m_DropCycleShown = null;
            if (DropCycleStatus != status || DropCycleEntries.Count > 0)
            {
                DropCycleStatus = status;
                DropCycleEntries = new ObservableCollection<CycleEntry>();
                DropCycleLast = "";
                DropCycleGeorge = "";
            }
        }

        private void PublishDropCycle(string mapId)
        {
            var view = m_Drops.Cycle.View(m_Drops.AllowedNow(m_BoxCycle), out string newCycle);
            string status = newCycle == "YES" ? "next drop starts a new cycle"
                : newCycle == "MAYBE" ? "next drop may start a new cycle"
                : "next drop is from this cycle";

            var entries = new List<CycleEntry>();
            foreach (var kv in view)
            {
                switch (kv.Value)
                {
                    case DropCycleTracker.DropState.CanBeNext:
                        entries.Add(new CycleEntry { Name = DropWatcher.Pretty(kv.Key), Color = CycleNextBrush, Opacity = 1.0 });
                        break;
                    case DropCycleTracker.DropState.Later:
                        entries.Add(new CycleEntry { Name = DropWatcher.Pretty(kv.Key), Color = CycleLaterBrush, Opacity = 1.0 });
                        break;
                    default:
                        entries.Add(new CycleEntry { Name = DropWatcher.Pretty(kv.Key), Color = CycleUsedBrush, Opacity = 0.35 });
                        break;
                }
            }

            string last = m_Drops.LastEvent.Length > 0 ? "last: " + m_Drops.LastEvent : "";

            // Call of the Dead: George Max Ammos the drops have proven, never guessed.
            string george = "";
            if (mapId == "zombie_coast")
            {
                var confirmed = m_Drops.Cycle.ConfirmedGeorgeMaxes;
                george = "George maxes: " + confirmed.Count;
                if (confirmed.Count > 0)
                {
                    int lastRound = confirmed[confirmed.Count - 1].Round;
                    george += lastRound > 0 ? "  ·  last on round " + lastRound : "  ·  last round unknown";
                }
                int undecided = m_Drops.Cycle.UndecidedMaxes;
                if (undecided > 0)
                {
                    george += "  ·  " + undecided + " not known yet";
                }
            }

            string signature = status + "|" + last + "|" + george + "|" + string.Join(",", entries.Select(e => e.Name + ":" + StateCode(e)));
            if (signature == m_DropCycleShown)
            {
                return;
            }
            m_DropCycleShown = signature;

            DropCycleStatus = status;
            DropCycleLast = last;
            DropCycleGeorge = george;
            DropCycleEntries = new ObservableCollection<CycleEntry>(entries);
        }

        private static string StateCode(CycleEntry e)
        {
            if (e.Opacity < 1) return "used";
            return e.Color == CycleLaterBrush ? "later" : "next";
        }

        // Link sharing (called from TrackerLink)
        private void AddDropCycleToSnapshot(Action<string, string> add)
        {
            add("drop_cycle.status", (string)GetValue(DropCycleStatusProperty));
            add("drop_cycle.last", (string)GetValue(DropCycleLastProperty));
            add("drop_cycle.george", (string)GetValue(DropCycleGeorgeProperty));
            var entries = (ObservableCollection<CycleEntry>)GetValue(DropCycleEntriesProperty);
            add("drop_cycle.drops", string.Join(";", entries.Select(e => e.Name.Replace(";", " ").Replace(":", " ") + ":" + StateCode(e))));
        }

        private void ApplyDropCycleFromSnapshot(Dictionary<string, string> values)
        {
            if (!values.TryGetValue("drop_cycle.status", out string status))
            {
                return;
            }

            var entries = new List<CycleEntry>();
            if (values.TryGetValue("drop_cycle.drops", out string drops) && drops.Length > 0)
            {
                foreach (string part in drops.Split(';'))
                {
                    int colon = part.LastIndexOf(':');
                    if (colon <= 0) continue;
                    string state = part.Substring(colon + 1);
                    string name = part.Substring(0, colon);
                    if (state == "next") entries.Add(new CycleEntry { Name = name, Color = CycleNextBrush, Opacity = 1.0 });
                    else if (state == "later") entries.Add(new CycleEntry { Name = name, Color = CycleLaterBrush, Opacity = 1.0 });
                    else entries.Add(new CycleEntry { Name = name, Color = CycleUsedBrush, Opacity = 0.35 });
                }
            }

            SetValue(DropCycleStatusProperty, status);
            SetValue(DropCycleLastProperty, values.TryGetValue("drop_cycle.last", out string last) ? last : "");
            SetValue(DropCycleGeorgeProperty, values.TryGetValue("drop_cycle.george", out string george) ? george : "");
            SetValue(DropCycleEntriesProperty, new ObservableCollection<CycleEntry>(entries));
        }
    }
}
