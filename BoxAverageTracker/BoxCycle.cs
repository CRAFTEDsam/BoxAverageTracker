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
                { "crematorium_chest", "Crematorium" }, { "start_chest", "VIP Lounge" }, { "alleyway_chest", "Alley" },
                { "dining_chest", "Dining Room" }, { "control_chest", "Boiler Room" }, { "dressing_chest", "Dressing Room" },
                { "stage_chest", "Stage" }, { "theater_chest", "Theater" }, { "foyer_chest", "Spawn Room" } } },
            { "zombie_pentagon", new Dictionary<string, string> {
                { "start_chest3", "Weapon Testing" }, { "start_chest2", "Pig Research" }, { "start_chest", "Morgue" },
                { "level1_chest", "Hallway" }, { "level1_chest2", "Conference Room" } } },
            { "zombie_cosmodrome", new Dictionary<string, string> {
                { "start_chest", "Power" }, { "base_entry_chest", "PHD Lander" }, { "chest1", "Mule Kick" },
                { "chest2", "Centrifuge" }, { "chest5", "Speed Cola Lander" }, { "chest6", "Pack-a-Punch" },
                { "storage_area_chest", "Storage" }, { "warehouse_lander_chest", "Junkyard" } } },
            { "zombie_coast", new Dictionary<string, string> {
                { "residence_chest", "Lighthouse Station Roof" }, { "shiphouse_chest", "Ship Sun Deck" }, { "start_chest", "Mule Kick" },
                { "beach_chest", "Spawn" }, { "lagoon_chest", "Boathouse" }, { "lighthouse_chest", "Lighthouse Level 4" } } },
            { "zombie_temple", new Dictionary<string, string> {
                { "caves1_chest", "Waterslide Exit" }, { "bridge_chest", "Waterfall" }, { "power_chest", "Water Wheels" },
                { "blender_chest", "Spawn" } } },
            { "zombie_moon", new Dictionary<string, string> {
                { "start_chest", "Power" }, { "forest_chest", "Biodome" }, { "tower_east_chest", "Teleporter Area" },
                { "bridge_chest", "Spawn" } } },
            { "zombie_cod5_asylum", new Dictionary<string, string> {
                { "start_chest", "Power" }, { "magic_box_bathroom", "Double Tap" }, { "magic_box_south", "STG-44" },
                { "magic_box_hallway", "Thompson" }, { "opened_chest", "Jug Side" } } },
            { "zombie_cod5_sumpf", new Dictionary<string, string> {
                { "start_chest", "Downstairs" }, { "attic_chest", "Upstairs" }, { "nw_chest", "Fishing Hut" },
                { "se_chest", "Storage" }, { "sw_chest", "Comm Center" }, { "ne_chest", "Doctor's Quarters" } } },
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
                    new Named("Stamin-Up",  -70,  2835),
                    new Named("PHD",       -663,   800),
                    new Named("Spawn",    -2050,   699),
                    new Named("Power",     -549,  -957),
                    new Named("Lighthouse", 131,  1599),
                    new Named("Mule Kick", 2217, -2716),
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
        public bool WatchedFromStart { get; set; }

        public void Reset()
        {
            m_Spots.Clear();
            m_Cases.Clear();
            m_Current = -1;
            m_PreviousCount = 0;
            Moving = false;
            FireSale = false;
            MovesSeen = 0;
            WatchedFromStart = false;
        }

        // Returns true when anything shown changed.
        public bool Update(List<T5Entity> entities, T5NameCache names, string mapId)
        {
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

            FireSale = shown.Count > 1;
            Moving = shown.Count == 0 && m_Current >= 0;

            if (shown.Count == 1)
            {
                int spot = shown[0];
                if (m_Current < 0 || m_Cases.Count == 0)
                {
                    StartAt(spot); // start of the game, or tracker opened mid-game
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
                    }
                }
            }

            m_PreviousCount = shown.Count;
            return before != Moving || beforeFs != FireSale || beforeCurrent != m_Current;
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
        private static long Key(int current, int ahead) => ((long)current << 32) | (uint)ahead;
        private static int CurrentOf(long key) => (int)(key >> 32);
        private static int AheadOf(long key) => (int)(key & 0xFFFFFFFF);

        // Box seen at a spot with no known history: any of the other spots
        // may still be ahead in this cycle.
        private void StartAt(int spot)
        {
            m_Current = spot;
            m_Cases = new HashSet<long>();
            int others = AllMask & ~(1 << spot);
            for (int sub = others; ; sub = (sub - 1) & others)
            {
                m_Cases.Add(Key(spot, sub));
                if (sub == 0) break;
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
                if (ahead != 0)
                {
                    if ((ahead & bit) != 0)
                    {
                        cases.Add(Key(next, ahead & ~bit));
                    }
                }
                else if (next != cur)
                {
                    // New cycle. Its first entry was either `next`, or the spot
                    // the box was leaving (skipped) followed by `next`.
                    cases.Add(Key(next, AllMask & ~bit));
                    cases.Add(Key(next, AllMask & ~bit & ~(1 << cur)));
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

        // Spot states for the panel, plus whether the next move starts a new
        // cycle: "YES", "MAYBE" or "NO".
        public List<KeyValuePair<string, SpotState>> View(out string newCycle)
        {
            int canBeNext = 0, fresh = 0;
            foreach (long c in m_Cases)
            {
                int cur = CurrentOf(c), ahead = AheadOf(c);
                if (ahead != 0)
                {
                    canBeNext |= ahead;
                }
                else
                {
                    canBeNext |= AllMask & ~(1 << cur);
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
