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

        // A case is a key: bits 0-15 = pool entries used up this cycle,
        // bits 16+ = for each open "maybe" drop, 1 if this case counted it
        // as a cycle drop.
        private const int TagShift = 16;
        private const int UsedMask = 0xFFFF;
        private const int MaxOpenMaybes = 4;

        public class GeorgeMax
        {
            public int Round;       // round it dropped (0 = not known)
        }

        private class State
        {
            public HashSet<int> Cases;
            public List<int> OpenRounds;        // round of each open "maybe" drop, by tag bit
            public List<GeorgeMax> George;      // confirmed George Max Ammos
            public List<int> Unknowable;        // rounds of "maybe" drops that can never be decided
            public int DropsSeen;
            public State Clone() => new State
            {
                Cases = new HashSet<int>(Cases),
                OpenRounds = new List<int>(OpenRounds),
                Unknowable = new List<int>(Unknowable),
                George = new List<GeorgeMax>(George),
                DropsSeen = DropsSeen,
            };
        }

        private readonly List<string> m_Pool = new List<string>();
        private State m_State = NewState();
        private readonly Stack<State> m_History = new Stack<State>();
        private readonly Stack<string> m_HistoryNames = new Stack<string>();

        // Everything that changed the cycle, in order, so it can be rebuilt
        // without one drop (the player says it was not from the cycle).
        private enum EventKind { Drop, Possible, George, Decide }
        private class Event
        {
            public EventKind Kind;
            public string Powerup;
            public int[] Allowed;
            public int Round;
            public bool GeorgeAnswer;
        }
        private readonly List<Event> m_Events = new List<Event>();
        private State m_Start = NewState();
        private int m_StartPoolSize;
        private bool m_Replaying;

        // The round now (set by the scan), stored with each drop.
        public int CurrentRound { get; set; }

        private static State NewState() => new State
        {
            Cases = new HashSet<int> { 0 },
            OpenRounds = new List<int>(),
            Unknowable = new List<int>(),
            George = new List<GeorgeMax>(),
        };

        public IReadOnlyList<string> Pool => m_Pool;
        public int DropsSeen => m_State.DropsSeen;
        public bool CanUndo => m_History.Count > 0;
        public string LastDrop => m_HistoryNames.Count > 0 ? m_HistoryNames.Peek() : null;

        // George Max Ammos the drops have proven (never guessed).
        public IReadOnlyList<GeorgeMax> ConfirmedGeorgeMaxes => m_State.George;
        // Blue-zombie Max Ammos not yet known to be George's or the cycle's.
        public int UndecidedMaxes => m_State.OpenRounds.Count;
        public IReadOnlyList<int> UndecidedMaxRounds => m_State.OpenRounds;
        public IReadOnlyList<int> UnknowableMaxRounds => m_State.Unknowable;

        // Something other than the drops settled a "maybe" (Call of the Dead:
        // the shocked-kill rule). Returns false if no open one is on that round
        // or the answer contradicts every case.
        public bool DecideMaybe(int round, bool george)
        {
            if (!m_Replaying) m_Events.Add(new Event { Kind = EventKind.Decide, Round = round, GeorgeAnswer = george });
            int j = m_State.OpenRounds.IndexOf(round);
            if (j < 0) return false;
            int tag = 1 << (TagShift + j);
            var kept = new HashSet<int>(m_State.Cases.Where(k => ((k & tag) != 0) != george));
            if (kept.Count == 0) return false;
            m_State.Cases = kept;
            Resolve();
            return true;
        }

        public void Reset(string mapId)
        {
            m_Pool.Clear();
            m_Pool.AddRange(MapPools.TryGetValue(mapId ?? "", out string[] pool) ? pool : DefaultPool);
            m_State = NewState();
            m_History.Clear();
            m_HistoryNames.Clear();
            m_Events.Clear();
            m_Start = m_State.Clone();
            m_StartPoolSize = m_Pool.Count;
        }

        // Tracker opened mid-game: nothing is known about the current cycle.
        public void ResetUnknownHistory(string mapId)
        {
            Reset(mapId);
            int all = (1 << m_Pool.Count) - 1;
            m_State.Cases = new HashSet<int>();
            for (int sub = all; ; sub = (sub - 1) & all)
            {
                m_State.Cases.Add(sub == all ? 0 : sub);
                if (sub == 0) break;
            }
            m_Start = m_State.Clone();
        }

        public int IndexOf(string powerup) => m_Pool.IndexOf(powerup);

        // A powerup from the cycle dropped. allowed[i] is what was allowed for
        // each pool entry at that moment (Allowed / NotAllowed / Unknown).
        public void OnDrop(string powerup, int[] allowed)
        {
            if (!m_Replaying) m_Events.Add(new Event { Kind = EventKind.Drop, Powerup = powerup, Allowed = (int[])allowed.Clone(), Round = CurrentRound });
            Save(powerup);
            int d = EnsureInPool(powerup, ref allowed);
            var next = Step(m_State.Cases, d, allowed);
            if (next.Count == 0)
            {
                // Impossible with the drops seen so far: a drop must have been
                // missed (nobody was near it). Allow for one unseen drop of any
                // kind before this one, as a player would.
                var unknown = Enumerable.Repeat(Unknown, m_Pool.Count).ToArray();
                var widened = new HashSet<int>();
                for (int x = 0; x < m_Pool.Count; x++)
                {
                    foreach (int c in Step(m_State.Cases, x, unknown)) widened.Add(c);
                }
                next = Step(widened, d, allowed);
            }
            if (next.Count == 0)
            {
                // Still impossible: start over from this drop.
                int bit = 1 << d;
                next.Add(bit == (1 << m_Pool.Count) - 1 ? 0 : bit);
                m_State.OpenRounds.Clear();
            }
            m_State.Cases = next;
            m_State.DropsSeen++;
            Resolve();
        }

        // A powerup that may or may not have come from the cycle, and the
        // player cannot tell which (Call of the Dead: a Max Ammo from a zombie
        // George electrified can be his or a normal cycle drop). Keep both,
        // tagged, so it can be confirmed later once the drops prove which.
        public void OnPossibleDrop(string powerup, int[] allowed, int round)
        {
            if (!m_Replaying) m_Events.Add(new Event { Kind = EventKind.Possible, Powerup = powerup, Allowed = (int[])allowed.Clone(), Round = round });
            Save(powerup);
            int d = EnsureInPool(powerup, ref allowed);
            int tag = 1 << (TagShift + m_State.OpenRounds.Count);
            m_State.OpenRounds.Add(round);

            var both = new HashSet<int>(m_State.Cases);                // not from the cycle
            foreach (int c in Step(m_State.Cases, d, allowed)) both.Add(c | tag); // from the cycle
            m_State.Cases = both;
            Resolve();

            // Keep the work small: past a few undecided ones, stop tracking
            // the oldest (this only forgets, it never adds information).
            while (m_State.OpenRounds.Count > MaxOpenMaybes)
            {
                m_State.Unknowable.Add(m_State.OpenRounds[0]);
                RemoveTag(0);
            }
        }

        // "That drop was not from the cycle": put things back as before it.
        // A Max Ammo that can only be George's (Call of the Dead: from a zombie
        // the flinger launched, which never drops cycle powerups).
        public void ConfirmGeorgeMax(int round)
        {
            if (!m_Replaying) m_Events.Add(new Event { Kind = EventKind.George, Powerup = "full_ammo", Round = round });
            Save("full_ammo");
            m_State.George.Add(new GeorgeMax { Round = round });
        }

        public bool Undo()
        {
            if (m_History.Count == 0) return false;
            m_State = m_History.Pop();
            m_HistoryNames.Pop();
            if (m_Events.Count > 0) m_Events.RemoveAt(m_Events.Count - 1);
            return true;
        }

        private static bool IsCycleCount(Event e) => e.Kind == EventKind.Drop || e.Kind == EventKind.Possible;

        // "That drop was not from the cycle" (double-click on its chip): take
        // the most recent counted drop of this kind out and rebuild the cycle
        // from the rest, as if it had never been seen. False if none counted.
        public bool RemoveLast(string powerup)
        {
            int i = m_Events.FindLastIndex(e => IsCycleCount(e) && e.Powerup == powerup);
            if (i < 0) return false;
            m_Events.RemoveAt(i);
            Rebuild();
            return true;
        }

        // The player knows a Max Ammo was George's: it comes out of the cycle
        // and counts as a confirmed George max. Takes this round's counted
        // Max Ammo, or else the newest undecided blue-zombie one; if none was
        // counted (nobody near it), just records the George max.
        // Returns the round it was put on.
        public int MarkGeorgeMax(int round)
        {
            int i = m_Events.FindLastIndex(e => IsCycleCount(e) && e.Powerup == "full_ammo" && e.Round == round && round > 0);
            if (i < 0) i = m_Events.FindLastIndex(e => e.Kind == EventKind.Possible && e.Powerup == "full_ammo");
            if (i >= 0)
            {
                int r = m_Events[i].Round > 0 ? m_Events[i].Round : round;
                m_Events[i] = new Event { Kind = EventKind.George, Powerup = "full_ammo", Round = r };
                Rebuild();
                return r;
            }
            ConfirmGeorgeMax(round);
            return round;
        }

        public bool HasCounted(string powerup) => m_Events.Any(e => IsCycleCount(e) && e.Powerup == powerup);

        private void Rebuild()
        {
            m_State = m_Start.Clone();
            m_History.Clear();
            m_HistoryNames.Clear();
            if (m_Pool.Count > m_StartPoolSize) m_Pool.RemoveRange(m_StartPoolSize, m_Pool.Count - m_StartPoolSize);
            var events = m_Events.ToList();
            m_Replaying = true;
            try
            {
                foreach (var e in events)
                {
                    switch (e.Kind)
                    {
                        case EventKind.Drop: OnDrop(e.Powerup, e.Allowed); break;
                        case EventKind.Possible: OnPossibleDrop(e.Powerup, e.Allowed, e.Round); break;
                        case EventKind.George: ConfirmGeorgeMax(e.Round); break;
                        case EventKind.Decide: DecideMaybe(e.Round, e.GeorgeAnswer); break;
                    }
                }
            }
            finally { m_Replaying = false; }
        }

        private void Save(string powerup)
        {
            m_History.Push(m_State.Clone());
            m_HistoryNames.Push(powerup);
        }

        private int EnsureInPool(string powerup, ref int[] allowed)
        {
            int d = m_Pool.IndexOf(powerup);
            if (d < 0)
            {
                // A type we did not expect on this map: seeing it proves it is
                // in the list. Add it as still ahead in every case.
                m_Pool.Add(powerup);
                d = m_Pool.Count - 1;
            }
            if (allowed.Length < m_Pool.Count)
            {
                var grown = new int[m_Pool.Count];
                for (int i = 0; i < grown.Length; i++) grown[i] = i < allowed.Length ? allowed[i] : Allowed;
                allowed = grown;
            }
            return d;
        }

        // Every case after a drop of pool entry d from the cycle. Tags are kept.
        private HashSet<int> Step(HashSet<int> cases, int d, int[] allowed)
        {
            int n = m_Pool.Count;
            int all = (1 << n) - 1;
            int bit = 1 << d;
            var e = (int[])allowed.Clone();
            e[d] = Allowed; // it dropped, so it was allowed

            var next = new HashSet<int>();
            foreach (int key in cases)
            {
                int used = key & UsedMask;
                int tags = key & ~UsedMask;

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
                    AddSubsets(next, used | bit, maybe, all, tags);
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
                    AddSubsets(next, bit, maybe, all, tags);
                }
            }
            return next;
        }

        // Settle "maybe" drops the cases now agree on.
        private void Resolve()
        {
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int j = 0; j < m_State.OpenRounds.Count; j++)
                {
                    int tag = 1 << (TagShift + j);
                    bool anyCycle = false, anyNot = false;
                    var asCycle = new HashSet<int>();
                    var asNot = new HashSet<int>();
                    foreach (int key in m_State.Cases)
                    {
                        if ((key & tag) != 0) { anyCycle = true; asCycle.Add(key & ~tag); }
                        else { anyNot = true; asNot.Add(key); }
                    }

                    if (!anyCycle)
                    {
                        // Every case says it was not from the cycle: George's.
                        m_State.George.Add(new GeorgeMax { Round = m_State.OpenRounds[j] });
                    }
                    else if (anyNot && !asCycle.SetEquals(asNot))
                    {
                        continue; // still open
                    }
                    else if (anyNot)
                    {
                        // Both versions have the same future: never knowable.
                        m_State.Unknowable.Add(m_State.OpenRounds[j]);
                    }
                    // else: proven a cycle drop, or both versions now have the
                    // same future (can never be known): stop tracking it.

                    RemoveTag(j);
                    changed = true;
                    break;
                }
            }
        }

        // Forget open "maybe" j: drop its tag bit and close the gap.
        private void RemoveTag(int j)
        {
            int low = (1 << (TagShift + j)) - 1;
            var cases = new HashSet<int>();
            foreach (int key in m_State.Cases)
            {
                int high = (int)((uint)key >> (TagShift + j + 1)) << (TagShift + j);
                cases.Add((key & low) | high);
            }
            m_State.Cases = cases;
            m_State.OpenRounds.RemoveAt(j);
        }

        private static void AddSubsets(HashSet<int> into, int baseUsed, int maybe, int all, int tags)
        {
            for (int sub = maybe; ; sub = (sub - 1) & maybe)
            {
                int used = baseUsed | sub;
                into.Add((used == all ? 0 : used) | tags); // all used = reshuffled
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

            var usedSets = new HashSet<int>();
            foreach (int key in m_State.Cases) usedSets.Add(key & UsedMask);

            foreach (int used in usedSets)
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

            newCycle = freshSure == usedSets.Count ? "YES" : freshMaybe > 0 ? "MAYBE" : "NO";
            return m_Pool.Select((p, i) => new KeyValuePair<string, DropState>(p, state[i])).ToList();
        }
    }
}
