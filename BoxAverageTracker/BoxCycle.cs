using System;
using System.Collections.Generic;
using System.Linq;

namespace BoxAverageTracker
{
    // Readable names for box spots.
    //  1. By position (x, y), from entity logs with the box order noted by a
    //     player (Call of the Dead).
    //  2. By the spot's script_noteworthy, read from memory (the box trigger
    //     carries "<spot>", its rubble "<spot>_rubble"), with display names
    //     from BO1 Strat Tester (5and5; names from JBleezy's Reimagined).
    //  3. Otherwise "Spot N".
    public static class BoxSpotNames
    {
        private static readonly Dictionary<string, Dictionary<string, string>> ByNoteworthy = new Dictionary<string, Dictionary<string, string>>
        {
            { "zombie_theater", new Dictionary<string, string> {
                { "crematorium_chest", "Fire Trap" }, { "start_chest", "Mule" }, { "alleyway_chest", "Alley" },
                { "dining_chest", "Speed" }, { "control_chest", "Hell Room" }, { "dressing_chest", "Dressing Room" },
                { "stage_chest", "Stage" }, { "theater_chest", "Theater" }, { "foyer_chest", "Spawn" } } },
            { "zombie_pentagon", new Dictionary<string, string> {
                { "start_chest3", "Bowie Knife" }, { "start_chest2", "Pig Room" }, { "start_chest", "Morgue" },
                { "level1_chest", "MPL" }, { "level1_chest2", "QR" } } },
            { "zombie_cosmodrome", new Dictionary<string, string> {
                { "start_chest", "Power" }, { "base_entry_chest", "PHD" }, { "chest1", "Mule" },
                { "chest2", "Spawn" }, { "chest5", "Speed" }, { "chest6", "PaP" },
                { "storage_area_chest", "Stam" }, { "warehouse_lander_chest", "Clays" } } },
            { "zombie_coast", new Dictionary<string, string> {
                { "residence_chest", "Lighthouse Station Roof" }, { "shiphouse_chest", "Ship Sun Deck" }, { "start_chest", "Mule" },
                { "beach_chest", "Spawn" }, { "lagoon_chest", "Boathouse" }, { "lighthouse_chest", "Lighthouse Level 4" } } },
            { "zombie_temple", new Dictionary<string, string> {
                { "caves1_chest", "AK" }, { "bridge_chest", "Waterfall" }, { "power_chest", "Power" },
                { "blender_chest", "Spawn" } } },
            { "zombie_moon", new Dictionary<string, string> {
                { "start_chest", "Power" }, { "forest_chest", "Biodome" }, { "tower_east_chest", "Mule" },
                { "bridge_chest", "Spawn" } } },
            { "zombie_cod5_asylum", new Dictionary<string, string> {
                { "start_chest", "Power" }, { "magic_box_bathroom", "Double Tap" }, { "magic_box_south", "STG" },
                { "magic_box_hallway", "Thompson" }, { "opened_chest", "Jug Side" } } },
            { "zombie_cod5_sumpf", new Dictionary<string, string> {
                { "start_chest", "Thompson" }, { "attic_chest", "Drop Down" }, { "nw_chest", "Fishing Hut" },
                { "se_chest", "Storage" }, { "sw_chest", "Comm Room" }, { "ne_chest", "Doctor's Quarters" } } },
            { "zombie_cod5_factory", new Dictionary<string, string> {
                { "start_chest", "Power" }, { "chest4", "Hallway" }, { "chest5", "Thompson" },
                { "chest3", "Catwalk" }, { "chest2", "Type 100" }, { "chest1", "MP40" } } },
        };

        // Name from a script_noteworthy seen near the spot, or null.
        public static string NameForNoteworthy(string mapId, string noteworthy)
        {
            if (string.IsNullOrEmpty(noteworthy)) return null;
            string key = noteworthy.EndsWith("_rubble") ? noteworthy.Substring(0, noteworthy.Length - 7) : noteworthy;
            if (ByNoteworthy.TryGetValue(mapId ?? "", out var names) && names.TryGetValue(key, out string name))
            {
                return name;
            }
            return null;
        }

        private class Named
        {
            public string Name;
            public float X, Y;
            public Named(string name, float x, float y) { Name = name; X = x; Y = y; }
        }

        private static readonly Dictionary<string, Named[]> Maps = new Dictionary<string, Named[]>
        {
            // Call of the Dead (checked against two games, 2026-12-18)
            { "zombie_coast", new[]
                {
                    new Named("Stam",       -70,  2835),
                    new Named("PHD",       -663,   800),
                    new Named("Spawn",    -2050,   699),
                    new Named("Power",     -549,  -957),
                    new Named("Lighthouse", 131,  1599),
                    new Named("Mule",      2217, -2716),
                }
            },
        };

        private const float MatchDistance = 150f;

        public static bool HasPositionNames(string mapId) => Maps.ContainsKey(mapId ?? "");

        public static string NameFor(string mapId, float x, float y, int fallbackNumber)
        {
            if (Maps.TryGetValue(mapId ?? "", out Named[] spots))
            {
                foreach (var spot in spots)
                {
                    float dx = spot.X - x, dy = spot.Y - y;
                    if (dx * dx + dy * dy <= MatchDistance * MatchDistance)
                    {
                        return spot.Name;
                    }
                }
            }
            return "Spot " + fallbackNumber;
        }
    }

    // Box location cycle, from what the player can see: where the box is.
    //
    // Game rules (_zombiemode_weapons.gsc, default_box_move_logic): the box
    // goes through a shuffled list of its spots without repeats. The first
    // cycle can start anywhere in the list (the start spot is not always the
    // first entry). When the list runs out it is reshuffled, and if the new
    // list starts with the spot the box is leaving, that entry is skipped.
    //
    // The tracker keeps every case that fits what was seen: (current spot,
    // spots still ahead in this cycle). What it shows is true in all of them.
    public class BoxCycleTracker
    {
        private const string BoxModel = "zombie_treasure_box";
        private const float SameSpotDistance = 64f;
        private const float NoteworthyDistance = 150f;

        public class Spot
        {
            public string Name;
            public int EntityNumber;
            public float X, Y, Z;
        }

        public enum SpotState { Current, CanBeNext, NotNext }

        private readonly List<Spot> m_Spots = new List<Spot>();
        private HashSet<long> m_Cases = new HashSet<long>();
        private int m_Current = -1;
        private int m_PreviousCount = 0;

        public IReadOnlyList<Spot> Spots => m_Spots;
        public bool HasSpots => m_Spots.Count > 1;
        public string CurrentName => m_Current >= 0 ? m_Spots[m_Current].Name : null;
        public bool Moving { get; private set; }
        public bool FireSale { get; private set; }
        public int MovesSeen { get; private set; }
        // The game counts a box move (level.chest_moves++, which lets Fire
        // Sale drop) the moment the teddy bear shows, before the box is found
        // again: so a teddy bear counts as a move here too.
        private bool m_TeddySeen;
        public bool EverMoved => MovesSeen > 0 || m_TeddySeen;
        public bool WatchedFromStart { get; set; }

        // Moon: the Hacker can summon the box to an empty spot
        // (_zombiemode_hackables_box.gsc). That spot is then locked until a
        // hidden round 2, 3 or 4 rounds later: no summon there before it, no
        // box there during a fire sale, and while any spot is locked the box
        // moves to the next unlocked spot in its list, wrapping round in the
        // same order (custom_box_move_logic). Every possible lock length is
        // kept in the cases; moves and fire sales rule them out.
        private bool m_Hackable;
        private readonly int[] m_SummonRound = new int[16];
        private int m_Round;
        private int m_SummonSpot = -1;      // spot showing a summoned box now
        private int m_PendingSpot = -1;
        private DateTime m_PendingSince;
        private bool m_InFireSale;
        private int m_FireSaleShown;
        private int m_FireSaleRound;
        public string SummonedAt => m_SummonSpot >= 0 && (m_SummonShownAt == DateTime.MinValue || (DateTime.UtcNow - m_SummonShownAt).TotalSeconds < SummonShownSeconds) ? m_Spots[m_SummonSpot].Name : null;

        public class SpotLock
        {
            public string Name;
            public int HackedRound;
            public List<int> AgainRounds;   // rounds it can be hacked again from (still possible)
            public bool LockedNow;          // surely locked this round
            public bool MaybeLockedNow;     // locked in some cases
        }

        // What players know: where the box is only once it has been used
        // there (a weapon or teddy bear floats up out of it). Until then the
        // panel keeps showing the cycle as it was at the last use, so it
        // never tells anyone where the box went before they find it.
        private int m_RevealedSpot = -1;

        // Every spot the box has been at, in order, with the round it got
        // there. A spot is only named once the box was hit there: until then
        // players don't know it either.
        public class HistoryEntry { public int Spot; public int Round; public bool Revealed; }
        private readonly List<HistoryEntry> m_History = new List<HistoryEntry>();
        public IReadOnlyList<HistoryEntry> History => m_History;
        public string SpotName(int spot) => spot >= 0 && spot < m_Spots.Count ? m_Spots[spot].Name : "?";
        private List<KeyValuePair<string, SpotState>> m_ShownView;
        private string m_ShownNewCycle = "";
        private HashSet<int> m_SpinEntities = new HashSet<int>();

        public bool EverUsed => m_RevealedSpot >= 0;
        public string RevealedName => m_RevealedSpot >= 0 && !MovedSinceUsed ? m_Spots[m_RevealedSpot].Name : null;
        public bool MovedSinceUsed => m_RevealedSpot >= 0 && (Moving || m_Current != m_RevealedSpot);

        private static bool IsSpinModel(string model) =>
            model.StartsWith("t5_weapon") || model.StartsWith("weapon_") || model == "zombie_teddybear";

        // A weapon or teddy appearing above the real box (not in a fire sale,
        // not a summoned box): someone is using it, so its spot is known.
        private void DetectUse(List<T5Entity> entities, T5NameCache names)
        {
            var near = new HashSet<int>();
            bool used = false;
            if (m_Current >= 0 && !FireSale && !Moving)
            {
                var spot = m_Spots[m_Current];
                foreach (var e in entities)
                {
                    if (Math.Abs(e.X - spot.X) > 30 || Math.Abs(e.Y - spot.Y) > 30) continue;
                    float dz = e.Z - spot.Z;
                    if (dz < 15 || dz > 90 || !IsSpinModel(names.Model(e.ModelIndex))) continue;
                    near.Add(e.Number);
                    if (!m_SpinEntities.Contains(e.Number)) used = true;
                }
            }
            m_SpinEntities = near;
            if (used)
            {
                m_RevealedSpot = m_Current;
                if (m_History.Count > 0 && m_History[m_History.Count - 1].Spot == m_Current) m_History[m_History.Count - 1].Revealed = true;
                m_ShownView = View(out m_ShownNewCycle);
            }
        }

        // The panel's view: every spot, nothing about where the box is now.
        // pending: the box has moved since it was last used (or has never
        // been used), so this is the cycle as players last knew it.
        public List<KeyValuePair<string, SpotState>> PlayerView(out string newCycle, out bool pending)
        {
            List<KeyValuePair<string, SpotState>> view;
            if (m_RevealedSpot < 0)
            {
                newCycle = "";
                pending = true;
                return m_Spots.Select(s => new KeyValuePair<string, SpotState>(s.Name, SpotState.CanBeNext)).ToList();
            }
            if (MovedSinceUsed && m_ShownView != null)
            {
                // Moved, not hit yet at its new spot: the cycle as it was, with
                // the spot it left now used (red). The new spot stays unknown.
                newCycle = m_ShownNewCycle;
                pending = true;
                return m_ShownView.Select(kv => new KeyValuePair<string, SpotState>(kv.Key, kv.Value == SpotState.Current ? SpotState.NotNext : kv.Value)).ToList();
            }
            // Hit at its spot: the live cycle, the box's spot shown as current.
            view = View(out newCycle);
            pending = false;
            return view;
        }

        public void Reset()
        {
            m_RevealedSpot = -1;
            m_History.Clear();
            m_ShownView = null;
            m_ShownNewCycle = "";
            m_SpinEntities = new HashSet<int>();
            m_Hackable = false;
            Array.Clear(m_SummonRound, 0, m_SummonRound.Length);
            m_Round = 0;
            m_SummonSpot = -1;
            m_PendingSpot = -1;
            m_InFireSale = false;
            m_Spots.Clear();
            m_Cases.Clear();
            m_Current = -1;
            m_PreviousCount = 0;
            Moving = false;
            FireSale = false;
            MovesSeen = 0;
            m_TeddySeen = false;
            WatchedFromStart = false;
        }

        // Returns true when anything shown changed.
        public bool Update(List<T5Entity> entities, T5NameCache names, string mapId, int round = 0)
        {
            m_Hackable = mapId == "zombie_moon";
            if (round > 0) m_Round = round;
            if (m_Spots.Count == 0)
            {
                FindSpots(entities, names, mapId);
                if (m_Spots.Count == 0)
                {
                    return false;
                }
            }

            // Which spots show the box right now. The box model at a spot is
            // hidden everywhere except where the box is (several during a
            // fire sale).
            var shown = new List<int>();
            var byNumber = new Dictionary<int, T5Entity>();
            foreach (var e in entities) byNumber[e.Number] = e;

            for (int i = 0; i < m_Spots.Count; i++)
            {
                if (byNumber.TryGetValue(m_Spots[i].EntityNumber, out T5Entity ent) && !ent.Hidden)
                {
                    shown.Add(i);
                }
            }

            bool before = Moving, beforeFs = FireSale;
            int beforeCurrent = m_Current;
            int beforeSummon = m_SummonSpot;

            if (m_Hackable)
            {
                shown = HandleSummons(shown);
            }

            FireSale = shown.Count > 1;
            Moving = shown.Count == 0 && m_Current >= 0;

            if (shown.Count == 1)
            {
                int spot = shown[0];
                if (m_Current < 0 || m_Cases.Count == 0)
                {
                    StartAt(spot); // start of the game, or tracker opened mid-game
                    m_History.Add(new HistoryEntry { Spot = spot, Round = m_Round });
                }
                else if (spot != m_Current)
                {
                    if (m_PreviousCount > 1)
                    {
                        // Back to one box after a fire sale. The box does not
                        // move during one, so this is the real spot, not a move.
                        m_Current = spot;
                    }
                    else
                    {
                        Move(spot);
                        m_History.Add(new HistoryEntry { Spot = spot, Round = m_Round });
                    }
                }
            }

            m_PreviousCount = shown.Count;
            int beforeRevealed = m_RevealedSpot;
            DetectUse(entities, names);
            if (beforeRevealed != m_RevealedSpot) return true;
            return before != Moving || beforeFs != FireSale || beforeCurrent != m_Current || beforeSummon != m_SummonSpot;
        }

        // ------------------------------------------------------------------
        // Without the entity list: spots come from the fixed table
        // (BoxSpotPositions), and the box is followed through hits and teddy
        // bears seen in the players' points (BoxHitWatcher).

        // Loads the map's spots from the table. False if the map has none.
        public bool LoadSpots(string mapId)
        {
            if (m_Spots.Count > 0) return true;
            var table = BoxSpotPositions.For(mapId);
            if (table.Count < 2) return false;
            foreach (var t in table) m_Spots.Add(new Spot { Name = t.Name, EntityNumber = -1, X = t.X, Y = t.Y, Z = t.Z });
            m_Hackable = mapId == "zombie_moon";
            return true;
        }

        // Moon: the box summoned to this spot with the Hacker (1200 paid there).
        // It opens once for free and goes; the spot is then locked 2-4 rounds.
        private DateTime m_SummonShownAt = DateTime.MinValue;
        private const double SummonShownSeconds = 20.0;

        public void OnSummon(int spot, int round)
        {
            if (!m_Hackable || spot < 0 || spot >= m_Spots.Count || spot == m_Current) return;
            if (round > 0) m_Round = round;
            Summon(spot);
            m_SummonSpot = spot;
            m_SummonShownAt = DateTime.UtcNow;
        }

        // Moon: a fire sale box was paid for at this spot (10 points), so it
        // showed a box: a summoned spot there was not locked that round.
        public void OnFireSaleHit(int spot, int round)
        {
            if (!m_Hackable || spot < 0 || spot >= m_Spots.Count || round <= 0) return;
            if (m_SummonRound[spot] == 0) return;
            var kept = new HashSet<long>(m_Cases.Where(c => CurrentOf(c) == spot || LockUntil(LocksOf(c), spot) < round));
            if (kept.Count > 0) m_Cases = kept;
        }

        public int SpotIndex(string name) => m_Spots.FindIndex(s => s.Name == name);

        // Someone paid for the box at this spot (not a fire sale box): the box
        // is there, and players know it.
        public void OnHit(int spot, int round)
        {
            if (spot < 0 || spot >= m_Spots.Count) return;
            if (round > 0) m_Round = round;
            if (m_Current < 0 || m_Cases.Count == 0)
            {
                StartAt(spot);
                m_History.Add(new HistoryEntry { Spot = spot, Round = m_Round });
            }
            else if (spot != m_Current)
            {
                // The box moved (seen as a teddy bear, or missed): it is here now.
                Move(spot);
                m_History.Add(new HistoryEntry { Spot = spot, Round = m_Round });
            }
            Moving = false;
            m_RevealedSpot = spot;
            if (m_History.Count > 0 && m_History[m_History.Count - 1].Spot == spot) m_History[m_History.Count - 1].Revealed = true;
            m_ShownView = View(out m_ShownNewCycle);
        }

        // The teddy bear: the box is leaving this spot. Where it goes is
        // unknown until someone hits it there.
        public void OnTeddy(int spot)
        {
            if (spot < 0 || spot != m_Current) return;
            Moving = true;
            m_TeddySeen = true;
        }

        // Moon: takes a summoned box out of the shown list (it is not the
        // real box), records summons, and uses fire sales as evidence.
        private List<int> HandleSummons(List<int> shown)
        {
            var now = DateTime.UtcNow;

            // A summoned box that went away.
            if (m_SummonSpot >= 0 && !shown.Contains(m_SummonSpot)) m_SummonSpot = -1;
            if (m_SummonSpot >= 0) shown = shown.Where(s => s != m_SummonSpot).ToList();

            // Fire sale: every unlocked spot shows a box at once.
            if (shown.Count > 2 || (m_InFireSale && shown.Count > 1))
            {
                if (!m_InFireSale)
                {
                    m_InFireSale = true;
                    m_FireSaleShown = 0;
                    m_FireSaleRound = m_Round;
                }
                foreach (int s in shown) m_FireSaleShown |= 1 << s;
                m_PendingSpot = -1;
                return shown;
            }
            if (m_InFireSale && shown.Count <= 1)
            {
                m_InFireSale = false;
                FireSaleEvidence(m_FireSaleShown, m_FireSaleRound);
            }

            // One extra box next to the real one, for a moment: a summon.
            if (shown.Count == 2 && m_Current >= 0 && shown.Contains(m_Current))
            {
                int other = shown.First(s => s != m_Current);
                if (m_PendingSpot != other)
                {
                    m_PendingSpot = other;
                    m_PendingSince = now;
                    return new List<int> { m_Current };
                }
                if ((now - m_PendingSince).TotalSeconds < 0.5)
                {
                    return new List<int> { m_Current };
                }
                m_PendingSpot = -1;
                m_SummonSpot = other;
                Summon(other);
                return new List<int> { m_Current };
            }
            m_PendingSpot = -1;
            return shown;
        }

        private void FindSpots(List<T5Entity> entities, T5NameCache names, string mapId)
        {
            var found = new List<Spot>();
            foreach (var e in entities.OrderBy(e => e.Number))
            {
                if (names.Model(e.ModelIndex) != BoxModel)
                {
                    continue;
                }

                // Skip copies that are close to a spot already found (the box
                // spawns a temporary copy when it flies away).
                if (found.Any(s => Dist2(s, e) < SameSpotDistance * SameSpotDistance))
                {
                    continue;
                }

                found.Add(new Spot { EntityNumber = e.Number, X = e.X, Y = e.Y, Z = e.Z });
            }

            if (found.Count < 2 || found.Count > 16)
            {
                return; // map without a moving box, or not loaded yet
            }

            for (int i = 0; i < found.Count; i++)
            {
                var spot = found[i];
                string name = null;

                // Prefer names checked by position; else the spot's own
                // script_noteworthy (box trigger or rubble right next to it).
                if (!BoxSpotNames.HasPositionNames(mapId))
                {
                    foreach (var e in entities)
                    {
                        if (e.NoteworthyId == 0 || Dist2(spot, e) > NoteworthyDistance * NoteworthyDistance) continue;
                        name = BoxSpotNames.NameForNoteworthy(mapId, names.Classname(e.NoteworthyId));
                        if (name != null) break;
                    }
                }

                spot.Name = name ?? BoxSpotNames.NameFor(mapId, spot.X, spot.Y, i + 1);
            }
            m_Spots.AddRange(found);
        }

        private static float Dist2(Spot s, T5Entity e)
        {
            float dx = s.X - e.X, dy = s.Y - e.Y, dz = s.Z - e.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        private int AllMask => (1 << m_Spots.Count) - 1;

        // A case: bits 0-15 spots still ahead in this cycle, 16-23 the current
        // spot, 24+ for each spot 2 bits: its lock lasts 2 + that many rounds.
        private static long Key(int current, int ahead, long locks) => (locks << 24) | ((long)current << 16) | (uint)(ahead & 0xFFFF);
        private static int CurrentOf(long key) => (int)((key >> 16) & 0xFF);
        private static int AheadOf(long key) => (int)(key & 0xFFFF);
        private static long LocksOf(long key) => key >> 24;
        private static int Code(long locks, int spot) => (int)((locks >> (2 * spot)) & 3);
        private static long SetCode(long locks, int spot, int code) => (locks & ~(3L << (2 * spot))) | ((long)code << (2 * spot));

        // Round a summoned spot stays locked through (0: never summoned).
        private int LockUntil(long locks, int spot) => m_SummonRound[spot] == 0 ? 0 : m_SummonRound[spot] + 2 + Code(locks, spot);

        private int LockedMask(long locks, int round)
        {
            int mask = 0;
            for (int i = 0; i < m_Spots.Count; i++)
            {
                if (m_SummonRound[i] > 0 && LockUntil(locks, i) >= round) mask |= 1 << i;
            }
            return mask;
        }

        // Every combination of lock lengths for the spots summoned so far.
        private List<long> AllLockCombos()
        {
            var combos = new List<long> { 0 };
            for (int i = 0; i < m_Spots.Count; i++)
            {
                if (m_SummonRound[i] == 0) continue;
                combos = combos.SelectMany(l => new[] { SetCode(l, i, 0), SetCode(l, i, 1), SetCode(l, i, 2) }).ToList();
            }
            return combos;
        }

        private static IEnumerable<int> Subsets(int mask)
        {
            for (int sub = mask; ; sub = (sub - 1) & mask)
            {
                yield return sub;
                if (sub == 0) yield break;
            }
        }

        // Box seen at a spot with no known history: any of the other spots
        // may still be ahead in this cycle.
        private void StartAt(int spot)
        {
            m_Current = spot;
            m_Cases = new HashSet<long>();
            int others = AllMask & ~(1 << spot);
            foreach (long locks in AllLockCombos())
            {
                foreach (int sub in Subsets(others)) m_Cases.Add(Key(spot, sub, locks));
            }
        }

        private void Move(int next)
        {
            MovesSeen++;
            var cases = new HashSet<long>();
            int bit = 1 << next;

            foreach (long c in m_Cases)
            {
                int cur = CurrentOf(c), ahead = AheadOf(c);
                long locks = LocksOf(c);
                int locked = LockedMask(locks, m_Round);

                if (locked == 0)
                {
                    // Normal move (default_box_move_logic).
                    if (ahead != 0)
                    {
                        if ((ahead & bit) != 0) cases.Add(Key(next, ahead & ~bit, locks));
                    }
                    else if (next != cur)
                    {
                        // New cycle. Its first entry was either `next`, or the
                        // spot the box was leaving (skipped) followed by `next`.
                        cases.Add(Key(next, AllMask & ~bit, locks));
                        cases.Add(Key(next, AllMask & ~bit & ~(1 << cur), locks));
                    }
                    continue;
                }

                // Some spot is locked (custom_box_move_logic): the next unlocked
                // spot in the list; locked ones on the way are passed over.
                if ((locked & bit) != 0 || next == cur) continue;
                if ((ahead & bit) != 0)
                {
                    foreach (int skipped in Subsets(ahead & locked & ~bit)) cases.Add(Key(next, ahead & ~bit & ~skipped, locks));
                }
                if ((ahead & ~locked) == 0)
                {
                    // Nothing unlocked left: round to the start of the same list.
                    foreach (int skipped in Subsets((locked | (1 << cur)) & ~bit & AllMask)) cases.Add(Key(next, AllMask & ~bit & ~skipped, locks));
                }
            }

            m_Current = next;
            if (cases.Count == 0)
            {
                StartAt(next); // something was missed; start over from here
            }
            else
            {
                m_Cases = cases;
            }
        }

        // A summon at a spot: allowed only once its last lock is over; it is
        // then locked for 2, 3 or 4 rounds (hidden).
        private void Summon(int spot)
        {
            var cases = new HashSet<long>();
            foreach (bool prune in new[] { true, false })
            {
                foreach (long c in m_Cases)
                {
                    long locks = LocksOf(c);
                    if (prune && m_SummonRound[spot] > 0 && LockUntil(locks, spot) > m_Round) continue;
                    for (int code = 0; code < 3; code++) cases.Add(Key(CurrentOf(c), AheadOf(c), SetCode(locks, spot, code)));
                }
                if (cases.Count > 0) break;
            }
            m_SummonRound[spot] = m_Round;
            if (cases.Count > 0) m_Cases = cases;
        }

        // After a fire sale: a summoned spot that showed a box was unlocked
        // that round, one that did not was locked.
        private void FireSaleEvidence(int shownMask, int round)
        {
            if (round <= 0) return;
            var kept = new HashSet<long>(m_Cases.Where(c =>
            {
                long locks = LocksOf(c);
                for (int i = 0; i < m_Spots.Count; i++)
                {
                    if (m_SummonRound[i] == 0 || i == CurrentOf(c)) continue;
                    bool locked = LockUntil(locks, i) >= round;
                    bool showed = (shownMask & (1 << i)) != 0;
                    if (locked == showed) return false;
                }
                return true;
            }));
            if (kept.Count > 0) m_Cases = kept;
        }

        // Summoned spots and what is known about their locks.
        public List<SpotLock> Locks()
        {
            var list = new List<SpotLock>();
            for (int i = 0; i < m_Spots.Count; i++)
            {
                if (m_SummonRound[i] == 0) continue;
                // Summoned before the box was first found (no cycle yet): any
                // of the three lock lengths.
                var until = m_Cases.Count > 0
                    ? new HashSet<int>(m_Cases.Select(c => LockUntil(LocksOf(c), i)))
                    : new HashSet<int> { m_SummonRound[i] + 2, m_SummonRound[i] + 3, m_SummonRound[i] + 4 };
                if (until.Count == 0) continue;
                int lockedCount = until.Count(u => u >= m_Round);
                if (lockedCount == 0 && until.Max() < m_Round - 1) continue; // long over
                list.Add(new SpotLock
                {
                    Name = m_Spots[i].Name,
                    HackedRound = m_SummonRound[i],
                    AgainRounds = until.OrderBy(u => u).ToList(),
                    LockedNow = lockedCount == until.Count,
                    MaybeLockedNow = lockedCount > 0 && lockedCount < until.Count,
                });
            }
            return list;
        }

        public int LockStateOf(string name)
        {
            var l = Locks().FirstOrDefault(x => x.Name == name);
            return l == null ? 0 : l.LockedNow ? 2 : l.MaybeLockedNow ? 1 : 0;
        }

        // Spot states for the panel, plus whether the next move starts a new
        // cycle: "YES", "MAYBE" or "NO".
        public List<KeyValuePair<string, SpotState>> View(out string newCycle)
        {
            int canBeNext = 0, fresh = 0;
            foreach (long c in m_Cases)
            {
                int cur = CurrentOf(c), ahead = AheadOf(c);
                int locked = LockedMask(LocksOf(c), m_Round);
                int open = ahead & ~locked;
                if (open != 0)
                {
                    canBeNext |= open;
                }
                else
                {
                    canBeNext |= AllMask & ~locked & ~(1 << cur);
                    fresh++;
                }
            }

            newCycle = m_Cases.Count == 0 ? "" : fresh == m_Cases.Count ? "YES" : fresh > 0 ? "MAYBE" : "NO";

            var view = new List<KeyValuePair<string, SpotState>>();
            for (int i = 0; i < m_Spots.Count; i++)
            {
                var state = i == m_Current ? SpotState.Current
                    : (canBeNext & (1 << i)) != 0 ? SpotState.CanBeNext
                    : SpotState.NotNext;
                view.Add(new KeyValuePair<string, SpotState>(m_Spots[i].Name, state));
            }
            return view;
        }
    }
}
