using System;
using System.Collections.Generic;
using System.Linq;

namespace BoxAverageTracker
{
    // Powerup drop cycle, from what the player can see: which powerups
    // dropped and what was allowed to drop at that moment.
    //
    // Game rules (_zombiemode_powerups.gsc): the map's powerups are shuffled
    // into a list and given out in order. An entry that is not allowed when
    // its turn comes (fire sale before the box moved or during a fire sale,
    // Death Machine while one is active or before power, carpenter with fewer
    // than 5 windows fully torn down...) is skipped for the rest of the cycle.
    // When the list runs out it is reshuffled.
    //
    // The tracker keeps every "used up this cycle" set that fits what was
    // seen and shows what is true across all of them.
    public class DropCycleTracker
    {
        public const int Allowed = 1, NotAllowed = 0, Unknown = 2;

        public enum DropState { Used, Later, CanBeNext }

        // Regular cycle powerups per map (include_powerup in each map's
        // script, minus types that never come from the cycle).
        private static readonly Dictionary<string, string[]> MapPools = new Dictionary<string, string[]>
        {
            { "zombie_cod5_prototype", new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter" } },
            { "zombie_cod5_asylum",    new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter" } },
            { "zombie_cod5_sumpf",     new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter" } },
            { "zombie_cod5_factory",   new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter" } },
            { "zombie_theater",        new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter", "fire_sale" } },
            { "zombie_pentagon",       new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter", "fire_sale", "minigun" } },
            { "zombie_cosmodrome",     new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter", "fire_sale", "minigun" } },
            { "zombie_coast",          new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter", "fire_sale", "minigun" } },
            { "zombie_temple",         new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter", "fire_sale" } },
            { "zombie_moon",           new[] { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter", "fire_sale", "minigun" } },
        };

        private static readonly string[] DefaultPool = { "insta_kill", "double_points", "full_ammo", "nuke", "carpenter" };

        private readonly List<string> m_Pool = new List<string>();
        private HashSet<int> m_Cases = new HashSet<int>();
        private readonly Stack<HashSet<int>> m_History = new Stack<HashSet<int>>();
        private readonly Stack<string> m_HistoryNames = new Stack<string>();

        public IReadOnlyList<string> Pool => m_Pool;
        public int DropsSeen { get; private set; }
        public bool CanUndo => m_History.Count > 0;
        public string LastDrop => m_HistoryNames.Count > 0 ? m_HistoryNames.Peek() : null;

        public void Reset(string mapId)
        {
            m_Pool.Clear();
            m_Pool.AddRange(MapPools.TryGetValue(mapId ?? "", out string[] pool) ? pool : DefaultPool);
            m_Cases = new HashSet<int> { 0 }; // start of game: fresh cycle
            m_History.Clear();
            m_HistoryNames.Clear();
            DropsSeen = 0;
        }

        // Tracker opened mid-game: nothing is known about the current cycle.
        public void ResetUnknownHistory(string mapId)
        {
            Reset(mapId);
            int all = (1 << m_Pool.Count) - 1;
            m_Cases = new HashSet<int>();
            for (int sub = all; ; sub = (sub - 1) & all)
            {
                m_Cases.Add(sub == all ? 0 : sub);
                if (sub == 0) break;
            }
        }

        public int IndexOf(string powerup) => m_Pool.IndexOf(powerup);

        // A powerup from the cycle dropped. allowed[i] is what was allowed for
        // each pool entry at that moment (Allowed / NotAllowed / Unknown).
        public void OnDrop(string powerup, int[] allowed)
        {
            int d = m_Pool.IndexOf(powerup);
            if (d < 0)
            {
                // A type we did not expect on this map: seeing it proves it is
                // in the list. Add it as still ahead in every case.
                m_Pool.Add(powerup);
                d = m_Pool.Count - 1;
                Array.Resize(ref allowed, m_Pool.Count);
                allowed[d] = Allowed;
            }

            int n = m_Pool.Count;
            int all = (1 << n) - 1;
            int bit = 1 << d;
            var e = (int[])allowed.Clone();
            e[d] = Allowed; // it dropped, so it was allowed

            var next = new HashSet<int>();
            foreach (int used in m_Cases)
            {
                bool allowedAhead = false;
                for (int i = 0; i < n; i++)
                {
                    if ((used & (1 << i)) == 0 && e[i] == Allowed) allowedAhead = true;
                }

                // From this cycle: entries ahead that were not (surely)
                // allowed may have been skipped on the way to it.
                if ((used & bit) == 0)
                {
                    int maybe = 0;
                    for (int i = 0; i < n; i++)
                    {
                        if (i != d && (used & (1 << i)) == 0 && e[i] != Allowed) maybe |= 1 << i;
                    }
                    AddSubsets(next, used | bit, maybe, all);
                }

                // Nothing ahead was surely allowed: the game may have skipped
                // it all, reshuffled, and this drop starts a new cycle.
                if (!allowedAhead)
                {
                    int maybe = 0;
                    for (int i = 0; i < n; i++)
                    {
                        if (i != d && e[i] != Allowed) maybe |= 1 << i;
                    }
                    AddSubsets(next, bit, maybe, all);
                }
            }

            if (next.Count == 0)
            {
                next.Add(bit == all ? 0 : bit); // should not happen; start over
            }

            m_History.Push(m_Cases);
            m_HistoryNames.Push(powerup);
            m_Cases = next;
            DropsSeen++;
        }

        // A powerup that may or may not have come from the cycle, and the
        // player cannot tell which (Call of the Dead: a Max Ammo from a zombie
        // George electrified can be his or a normal cycle drop). Keep both:
        // every case where it used up the cycle's entry, and every case where
        // the cycle did not move. Later drops narrow it down the same way
        // they would for a player tracking by hand.
        public void OnPossibleDrop(string powerup, int[] allowed)
        {
            var before = new HashSet<int>(m_Cases);
            OnDrop(powerup, allowed);           // pushes history, counts the drop
            m_Cases.UnionWith(before);
            DropsSeen--;                        // not a sure cycle drop
        }

        // "That drop was not from the cycle": put things back as before it.
        public bool Undo()
        {
            if (m_History.Count == 0) return false;
            m_Cases = m_History.Pop();
            m_HistoryNames.Pop();
            DropsSeen--;
            return true;
        }

        private static void AddSubsets(HashSet<int> into, int baseUsed, int maybe, int all)
        {
            for (int sub = maybe; ; sub = (sub - 1) & maybe)
            {
                int used = baseUsed | sub;
                into.Add(used == all ? 0 : used); // all used = reshuffled
                if (sub == 0) break;
            }
        }

        // State of each pool entry given what is allowed right now, and
        // whether the next drop starts a new cycle ("YES" / "MAYBE" / "NO").
        public List<KeyValuePair<string, DropState>> View(int[] allowedNow, out string newCycle)
        {
            int n = m_Pool.Count;
            var state = new DropState[n];
            int freshSure = 0, freshMaybe = 0;

            foreach (int used in m_Cases)
            {
                bool definiteAhead = false, possibleAhead = false;
                for (int i = 0; i < n; i++)
                {
                    if ((used & (1 << i)) != 0) continue;
                    int a = i < allowedNow.Length ? allowedNow[i] : Allowed;
                    if (a == Allowed) { definiteAhead = true; possibleAhead = true; }
                    else if (a == Unknown) possibleAhead = true;
                }

                if (used == 0 || !possibleAhead) freshSure++;
                if (used == 0 || !definiteAhead) freshMaybe++;

                for (int i = 0; i < n; i++)
                {
                    int a = i < allowedNow.Length ? allowedNow[i] : Allowed;
                    bool isUsed = (used & (1 << i)) != 0;
                    if (!isUsed)
                    {
                        if (a != NotAllowed) state[i] = DropState.CanBeNext;
                        else if (state[i] == DropState.Used) state[i] = DropState.Later;
                    }
                    else if (!definiteAhead && a != NotAllowed)
                    {
                        state[i] = DropState.CanBeNext; // a new cycle may start
                    }
                }
            }

            newCycle = freshSure == m_Cases.Count ? "YES" : freshMaybe > 0 ? "MAYBE" : "NO";
            return m_Pool.Select((p, i) => new KeyValuePair<string, DropState>(p, state[i])).ToList();
        }
    }
}
