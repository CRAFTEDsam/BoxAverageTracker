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
        // Powerups _zombiemode_powerups.gsc get_valid_powerup never skips.
        private static readonly HashSet<string> NeverSkipped = new HashSet<string> { "insta_kill", "double_points", "full_ammo", "nuke" };

        public class GeorgeMax
        {
            public int Round;       // round it dropped (0 = not known)
        }

        private class State
        {
            public HashSet<int> Cases;
            public List<int> OpenRounds;        // round of each open "maybe" drop, by tag bit
            public List<bool> OpenThisPeriod;   // that "maybe" dropped since the drop count last reset
            public int LimitCount;              // cycle drops for sure since the drop count last reset
            public List<GeorgeMax> George;      // confirmed George Max Ammos
            public List<int> Unknowable;        // rounds of "maybe" drops that can never be decided
            public int DropsSeen;
            public State Clone() => new State
            {
                Cases = new HashSet<int>(Cases),
                OpenRounds = new List<int>(OpenRounds),
                OpenThisPeriod = new List<bool>(OpenThisPeriod),
                LimitCount = LimitCount,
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
        private enum EventKind { Drop, Possible, George, Decide, CountReset }

        // The game gives at most this many cycle drops between drop count
        // resets (each round, and Moon teleports): powerup_drop() in
        // _zombiemode_powerups.gsc, zombie_powerup_drop_max_per_round = 4
        // (every map). George's Max Ammo and special-round drops don't
        // count. So past the limit a shocked-zombie Max Ammo must be George's.
        public int RoundLimit { get; private set; } = 4;
        private class Event
        {
            public EventKind Kind;
            public string Powerup;
            public int[] Allowed;
            public int Round;
            public bool GeorgeAnswer;
            public DateTime Time;   // when the drop spawned (or the round started); MinValue = not known
            // Seen late (a Carpenter is only seen when its points come, up to
            // LateCarpenterSeconds after it was picked up): it may have been
            // picked up as early as this. MinValue = its place is known.
            public DateTime Earliest = DateTime.MinValue;
        }

        // A Carpenter's points come once the boards are rebuilt: seen 6-24 s
        // after it was picked up.
        public const double LateCarpenterSeconds = 25;
        // Drops before a late one that it may have come before (at most).
        private const int MaxLateReorder = 4;
        private int m_ReplayIndex = -1;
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
            OpenThisPeriod = new List<bool>(),
            Unknowable = new List<int>(),
            George = new List<GeorgeMax>(),
        };

        public IReadOnlyList<string> Pool => m_Pool;
        public int DropsSeen => m_State.DropsSeen;
        public bool CanUndo => m_History.Count > 0;
        public string LastDrop => m_HistoryNames.Count > 0 ? m_HistoryNames.Peek() : null;

        // George Max Ammos the drops have proven (never guessed).
        public IReadOnlyList<GeorgeMax> ConfirmedGeorgeMaxes => m_State.George;
        // Shocked-zombie Max Ammos not yet known to be George's or the cycle's.
        public int UndecidedMaxes
        {
            get
            {
                if (m_State.OpenRounds.Count == 0) return 0;
                var counts = m_State.Cases.Select(NotCycleCount).ToList();
                return counts.Max() - counts.Min();
            }
        }

        private int NotCycleCount(int key)
        {
            int n = 0;
            for (int j = 0; j < m_State.OpenRounds.Count; j++) if ((key & (1 << (TagShift + j))) == 0) n++;
            return n;
        }

        // Rounds of open shocked-zombie Max Ammos where one of them was George's
        // for sure, even though which one isn't known (e.g. 5 drops in a
        // round with two shocked-zombie Max Ammos: one is the cycle's, one George's).
        public List<int> SureGeorgeOpenRounds =>
            m_State.OpenRounds.Distinct().Where(r => r > 0 && m_State.Cases.All(k =>
                Enumerable.Range(0, m_State.OpenRounds.Count).Any(j => m_State.OpenRounds[j] == r && (k & (1 << (TagShift + j))) == 0))).ToList();

        // Every round George gave a max on, for sure.
        public int GeorgeMaxCount => m_State.George.Count + SureGeorgeOpenRounds.Count;
        public int LastGeorgeRound
        {
            get
            {
                var all = m_State.George.Where(g => g.Round > 0).Select(g => g.Round).Concat(SureGeorgeOpenRounds).ToList();
                if (all.Count > 0) return all.Max();
                return m_State.George.Count > 0 ? -1 : 0; // -1: one dropped, round not known
            }
        }
        // Open shocked-zombie Max Ammo rounds that still leave George's timing unknown.
        public IReadOnlyList<int> UncertainMaxRounds
        {
            get { var sure = SureGeorgeOpenRounds; return m_State.OpenRounds.Where(r => !sure.Contains(r)).ToList(); }
        }
        public IReadOnlyList<int> UndecidedMaxRounds => m_State.OpenRounds;
        public IReadOnlyList<int> UnknowableMaxRounds => m_State.Unknowable;

        // Something other than the drops settled a "maybe" (Call of the Dead:
        // the shocked-kill rule). Returns false if no open one is on that round
        // or the answer contradicts every case.
        public bool DecideMaybe(int round, bool george)
        {
            if (!m_Replaying) m_Events.Add(new Event { Kind = EventKind.Decide, Round = round, GeorgeAnswer = george });
            int j = m_State.OpenRounds.IndexOf(round);
            if (j < 0)
            {
                // One the cycle can never settle (both versions have the same
                // future): the answer only changes George's count and round.
                int u = m_State.Unknowable.IndexOf(round);
                if (u < 0) return false;
                m_State.Unknowable.RemoveAt(u);
                if (george) m_State.George.Add(new GeorgeMax { Round = round });
                return true;
            }
            int tag = 1 << (TagShift + j);
            var kept = new HashSet<int>(m_State.Cases.Where(k => ((k & tag) != 0) != george));
            if (kept.Count == 0) return false;
            m_State.Cases = kept;
            Resolve();
            return true;
        }

        private bool m_Cotd;

        public void Reset(string mapId)
        {
            m_Pool.Clear();
            m_Pool.AddRange(MapPools.TryGetValue(mapId ?? "", out string[] pool) ? pool : DefaultPool);
            RoundLimit = 4;
            m_Cotd = mapId == "zombie_coast";
            m_State = NewState();
            m_History.Clear();
            m_HistoryNames.Clear();
            m_Events.Clear();
            m_Start = m_State.Clone();
            m_StartPoolSize = m_Pool.Count;
            m_StartUnknown = false;
        }

        // Opened mid-game: the first drops seen may be the end of a cycle
        // whose start was never seen.
        private bool m_StartUnknown;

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
            m_StartUnknown = true;
        }

        // ------------------------------------------------------------------
        // The whole game's drops, looked at again at every new drop.
        //
        // The game gives out each cycle's powerups one by one; players may
        // pick up any of them, or none (a drop left on the ground is never
        // seen). So the drops picked up, in order, are the game's drops with
        // some left out, and the cycles split them into runs where no
        // powerup comes twice. Every way of splitting them is tried; for each
        // finished cycle, every powerup that must have dropped in it but was
        // never picked up counts as one missed drop (Insta-Kill, Double
        // Points, Max Ammo and Nuke always drop; Fire Sale and Death Machine
        // when they were allowed the whole cycle long; a Carpenter may have
        // been skipped). The split needing the fewest missed drops is the
        // likeliest: its last run is the cycle now. A new drop can move where
        // earlier cycles started, so it's worked out again every time.
        // Splits that tie all count (the icons show what's true in all of them).

        public int LikelyMissedDrops { get; private set; }
        // Everything still to come may have been skipped before it was allowed.
        private bool m_LikelyMaybeOver;

        // How many drops nobody picked up the likeliest order needs.
        public int LikelyMissed() { LikelyCurrentCycles(); return LikelyMissedDrops; }

        // The drops seen, for LikelyCurrentCycles.
        private List<Event> m_SplitDrops;
        private int[] m_SplitIdx;
        private int[][] m_SplitAllowed;

        // A Carpenter seen late (its points) whose pickup may have come
        // before the drop at its run's start: it may belong to the run
        // before, so it doesn't decide where a run starts.
        private bool Floating(int k, int start)
        {
            var d = m_SplitDrops[k];
            // (At its run's start the split before or after it is tried anyway.)
            return d.Earliest != DateTime.MinValue && k > start
                && m_SplitDrops[start].Time != DateTime.MinValue && d.Earliest <= m_SplitDrops[start].Time;
        }

        // The powerups of drops [b, e), or -1 if one comes twice.
        private int RunMask(int b, int e)
        {
            int mask = 0;
            for (int k = b; k < e; k++)
            {
                if (Floating(k, b)) continue;
                int bit = 1 << m_SplitIdx[k];
                if ((mask & bit) != 0) return -1;
                mask |= bit;
            }
            return mask;
        }

        // The first drop at which each powerup was allowed (n = never yet).
        private int[] m_SplitFirstAllowed;

        // Missed drops if drops [b, e) were a whole cycle.
        // Fire Sale and Death Machine: skipped only if their turn came before
        // they were ever allowed (box not moved yet, power off; these never
        // go back). Once allowed, "not allowed" only means one was running
        // when its turn came, which takes that very drop being chosen while
        // the other is active: far less likely than a drop nobody picked up.
        // So once allowed, a cycle without it counts it as missed.
        private int Missed(int b, int e, int mask)
        {
            if (b == 0 && m_StartUnknown) return 0; // its start was never seen
            int n = m_SplitDrops.Count, carp = m_Pool.IndexOf("carpenter"), missed = 0;
            for (int i = 0; i < m_Pool.Count; i++)
            {
                if ((mask & (1 << i)) != 0) continue;
                bool must = NeverSkipped.Contains(m_Pool[i]);
                if (!must && i != carp)
                {
                    // Must have dropped unless its turn could have come before
                    // it was first allowed: some drop of this cycle (or the
                    // first of the next) came before that.
                    must = m_SplitFirstAllowed[i] <= b;
                }
                if (must) missed++;
            }
            return missed;
        }

        private List<int> LikelyCurrentCycles()
        {
            var drops = m_Events.Where(e => e.Kind == EventKind.Drop || e.Kind == EventKind.Possible).ToList();
            int n = drops.Count;
            LikelyMissedDrops = 0;
            m_LikelyMaybeOver = false;
            if (n == 0) return new List<int> { 0 };
            var idx = new int[n];
            var allowedAt = new int[n][];
            for (int i = 0; i < n; i++)
            {
                var a = drops[i].Allowed ?? new int[0];
                idx[i] = EnsureInPool(drops[i].Powerup, ref a);
                allowedAt[i] = a;
            }
            m_SplitDrops = drops; m_SplitIdx = idx; m_SplitAllowed = allowedAt;
            int pool = m_Pool.Count;
            m_SplitFirstAllowed = new int[pool];
            for (int i = 0; i < pool; i++)
            {
                m_SplitFirstAllowed[i] = n;
                for (int k = 0; k < n; k++)
                    if ((i < allowedAt[k].Length && allowedAt[k][i] == Allowed) || idx[k] == i) { m_SplitFirstAllowed[i] = k; break; }
            }
            int carp = m_Pool.IndexOf("carpenter");

            const int Inf = int.MaxValue / 4;
            var best = new int[n + 1];
            best[0] = 0;
            for (int e = 1; e <= n; e++)
            {
                best[e] = Inf;
                // A cycle is at most the whole list (plus a few late Carpenters
                // that may belong to the one before).
                for (int b = e - 1; b >= 0 && e - b <= pool + MaxLateReorder; b--)
                {
                    int mask = RunMask(b, e);
                    if (mask < 0) continue;
                    if (best[b] >= Inf) continue;
                    int cost = best[b] + Missed(b, e, mask);
                    if (cost < best[e]) best[e] = cost;
                }
            }

            // The cycle now: the last run, from the start that needs the
            // fewest missed drops before it.
            int bestTotal = Inf;
            var starts = new List<int>();
            for (int b = n - 1; b >= 0 && n - b <= pool + MaxLateReorder; b--)
            {
                if (RunMask(b, n) < 0) continue;
                if (best[b] >= Inf) continue;
                if (best[b] < bestTotal) { bestTotal = best[b]; starts.Clear(); starts.Add(b); }
                else if (best[b] == bestTotal) starts.Add(b);
            }
            if (starts.Count == 0) return new List<int> { 1 << idx[n - 1] };
            LikelyMissedDrops = bestTotal;
            m_LikelyMaybeOver = false;

            var sets = new List<int>();
            foreach (int b in starts)
            {
                int used = 0;
                for (int k = b; k < n; k++)
                {
                    if (Floating(k, b)) continue; // may be the last cycle's: not shown as used
                    used |= 1 << idx[k];
                }
                // The tracker opened mid-game, first run: anything may have dropped already.
                if (b == 0 && m_StartUnknown)
                {
                    int all = (1 << pool) - 1, rest = all & ~used;
                    for (int sub = rest; ; sub = (sub - 1) & rest) { sets.Add(used | sub); if (sub == 0) break; }
                }
                else sets.Add(used);
                // A Carpenter that may have been skipped already this cycle
                // (it wasn't surely allowed at every drop of it): both.
                bool carpMaybeSkipped = false;
                for (int k = b; k < n && carp >= 0; k++)
                    if (carp >= allowedAt[k].Length || allowedAt[k][carp] != Allowed) { carpMaybeSkipped = true; break; }
                if (carp >= 0 && used != 0 && (used & (1 << carp)) == 0 && carpMaybeSkipped) sets.Add(used | (1 << carp));
                // Fire Sale and Death Machine that were first allowed partway
                // through this cycle: their turn may have been skipped before
                // that. If nothing else is left, the cycle may be over.
                bool over = used != 0;
                for (int i = 0; i < pool && over; i++)
                    if ((used & (1 << i)) == 0 && !(i == carp ? carpMaybeSkipped : !NeverSkipped.Contains(m_Pool[i]) && m_SplitFirstAllowed[i] > b)) over = false;
                if (over) m_LikelyMaybeOver = true;
            }
            // Everything used: that cycle is over, the next drop starts a new one.
            int full = (1 << pool) - 1;
            return sets.Select(x => x == full ? 0 : x).Distinct().ToList();
        }

        public int IndexOf(string powerup) => m_Pool.IndexOf(powerup);

        // A powerup from the cycle dropped. allowed[i] is what was allowed for
        // each pool entry at that moment (Allowed / NotAllowed / Unknown).
        // The game's drop count went back to 0 (new round, Moon teleport).
        public void OnDropCountReset()
        {
            if (!m_Replaying) m_Events.Add(new Event { Kind = EventKind.CountReset, Time = DateTime.UtcNow });
            m_State.LimitCount = 0;
            for (int j = 0; j < m_State.OpenThisPeriod.Count; j++) m_State.OpenThisPeriod[j] = false;
            Resolve();
        }

        // The 4-drops-a-round limit isn't used to work out the cycle: every
        // player knows it, and a drop left on the ground into the next round
        // makes it unreliable. Only George's spacing is checked here.
        private void ApplyRoundLimit()
        {
            var kept = new HashSet<int>(m_State.Cases.Where(GeorgeSpacingOk));
            if (kept.Count > 0) m_State.Cases = kept;
        }

        // George gives at most one Max Ammo per unlock, and the next unlock
        // is 4-5 rounds after it dropped (director_max_ammo_watcher in
        // _zombiemode_ai_director.gsc). So two George maxes are at least 4
        // rounds apart: never two in one round. Checks the case's "not from
        // the cycle" maybes against each other and the confirmed ones.
        private bool GeorgeSpacingOk(int key)
        {
            var rounds = new List<int>();
            foreach (var g in m_State.George) if (g.Round > 0) rounds.Add(g.Round);
            for (int j = 0; j < m_State.OpenRounds.Count; j++)
                if ((key & (1 << (TagShift + j))) == 0 && m_State.OpenRounds[j] > 0) rounds.Add(m_State.OpenRounds[j]);
            rounds.Sort();
            for (int i = 1; i < rounds.Count; i++)
                if (rounds[i] - rounds[i - 1] < 4) return false;
            return true;
        }

        private static int BitCount(int v) { int n = 0; while (v != 0) { v &= v - 1; n++; } return n; }

        public void OnDrop(string powerup, int[] allowed) => OnDrop(powerup, allowed, DateTime.MinValue);

        public void OnDrop(string powerup, int[] allowed, DateTime spawned) => OnDrop(powerup, allowed, spawned, DateTime.MinValue);

        public void OnDrop(string powerup, int[] allowed, DateTime spawned, DateTime earliest)
        {
            if (!m_Replaying) m_Events.Add(new Event { Kind = EventKind.Drop, Powerup = powerup, Allowed = (int[])allowed.Clone(), Round = CurrentRound, Time = spawned, Earliest = earliest });
            int at = m_Replaying ? m_ReplayIndex : m_Events.Count - 1;
            Save(powerup);
            int d = EnsureInPool(powerup, ref allowed);
            var next = Step(m_State.Cases, d, allowed);
            bool late = earliest != DateTime.MinValue;
            // Seen late (Carpenter): it may have been picked up before the
            // drops seen in the meantime. Keep every order that fits.
            if (late) next.UnionWith(LateOrders(at, earliest, d, allowed));
            if (next.Count == 0)
            {
                // Impossible with the drops seen so far: a drop must have been
                // missed (nobody was near it). Allow for one unseen drop of any
                // kind before this one, as a player would. At that unseen drop
                // the game could only have skipped what get_valid_powerup ever
                // skips (carpenter, fire_sale, minigun): the others were
                // allowed. Treating them as maybe-skipped too would let it
                // explain anything and leave every chip green for good.
                var unknown = UnseenAllowed(allowed);
                var widened = new HashSet<int>();
                for (int x = 0; x < m_Pool.Count; x++)
                {
                    foreach (int c in Step(m_State.Cases, x, unknown)) widened.Add(c);
                }
                next = Step(widened, d, allowed);
            }
            if (next.Count == 0 && m_Cotd && powerup == "full_ammo")
            {
                // Call of the Dead: a Max Ammo when one was already counted
                // this cycle. It counts, but isn't proof of a new cycle: the
                // earlier one may have been George's (his shock not seen). Keep
                // both: this cycle as it stands (one Max Ammo was George's),
                // and a new cycle starting with this one. The next drops show
                // which.
                next = new HashSet<int>(m_State.Cases);
                int bit = 1 << d;
                next.Add(bit == (1 << m_Pool.Count) - 1 ? 0 : bit);
            }
            if (next.Count == 0 && late)
            {
                // A late Carpenter that fits nowhere: its place in the order
                // isn't known, so it never starts a new cycle to make the
                // drops fit (it's counted, the cycle stays as it was). The
                // next drop that doesn't fit sorts it out.
                next = new HashSet<int>(m_State.Cases);
            }
            if (next.Count == 0)
            {
                // Still impossible. Before giving up on what was seen, find
                // where it's off: keep every way it fits (two missed drops,
                // or the new cycle having started a few drops earlier). The
                // next drops narrow it down.
                next = Recover(at, d, allowed);
                if (next.Count > 0 && !m_Replaying) LastRecovery = "didn't fit: kept every way it could fit";
            }
            if (next.Count == 0)
            {
                // Still impossible: start over from this drop.
                if (!m_Replaying) LastRecovery = "didn't fit at all: cycle started over";
                int bit = 1 << d;
                next.Add(bit == (1 << m_Pool.Count) - 1 ? 0 : bit);
                m_State.OpenRounds.Clear();
                m_State.OpenThisPeriod.Clear();
            }
            m_State.Cases = next;
            m_State.DropsSeen++;
            m_State.LimitCount++;
            ApplyRoundLimit();
            Resolve();
        }




        // What the last drop that didn't fit did to the cycle (null: nothing).
        public string LastRecovery { get; set; }

        // A drop (pool entry d, event at index at) that fits no case and no
        // single missed drop just before it. Missed drops somewhere among the
        // last few drops instead: one missed drop earlier on (for example the
        // last drop of a cycle, so the reshuffle came before drops that were
        // put in the old cycle), and only if that can't explain it, two.
        // Fewer missed drops is the likelier story, so only the fewest that
        // fit are kept. Every drop counted is taken as a real cycle drop: the
        // checks that leave out drops not from the cycle are trusted.
        private HashSet<int> Recover(int at, int d, int[] allowed)
        {
            var unknown = UnseenAllowed(allowed);
            var states = m_History.ToArray(); // [0] = before this drop, [p] = before the p-th drop before it
            var between = new List<Event>();   // the plain drops just before it, oldest first
            for (int i = at - 1; i >= 0 && between.Count < m_Pool.Count + 2; i--)
            {
                var e = m_Events[i];
                if (e.Kind == EventKind.CountReset) continue; // a new round: doesn't change the cycle
                if (e.Kind != EventKind.Drop) break;
                between.Insert(0, e);
            }
            for (int missed = 1; missed <= 2; missed++)
            {
                var result = new HashSet<int>();
                // p: the missed drops came just before the p-th drop before
                // this one (0 = just before this one).
                for (int p = 0; p <= between.Count && p < states.Length; p++)
                {
                    var cases = new HashSet<int>(states[p].Cases);
                    for (int m = 0; m < missed && cases.Count > 0; m++)
                    {
                        var widened = new HashSet<int>();
                        for (int x = 0; x < m_Pool.Count; x++) widened.UnionWith(Step(cases, x, unknown));
                        cases = widened;
                    }
                    for (int j = between.Count - p; j < between.Count && cases.Count > 0; j++) cases = StepEvent(cases, between[j]);
                    if (cases.Count > 0) result.UnionWith(Step(cases, d, allowed));
                }
                if (result.Count > 0) return result;
            }
            return new HashSet<int>();
        }

        // What was allowed at a drop nobody saw, just before this one:
        // what get_valid_powerup never skips, and what is allowed now (the
        // box has moved, the power is on: these don't go back). Anything
        // else may have been skipped.
        private int[] UnseenAllowed(int[] allowedNow)
        {
            var a = new int[m_Pool.Count];
            for (int i = 0; i < a.Length; i++)
                a[i] = NeverSkipped.Contains(m_Pool[i]) || (i < allowedNow.Length && allowedNow[i] == Allowed) ? Allowed : Unknown;
            return a;
        }

        private HashSet<int> StepEvent(HashSet<int> cases, Event e)
        {
            var a = e.Allowed;
            int x = EnsureInPool(e.Powerup, ref a);
            return Step(cases, x, a);
        }

        // The cases if the late drop (pool entry d, event at index at) was
        // really picked up before the last 1..k plain drops seen since
        // earliest. Uses the saved state from before those drops. Orders
        // that don't fit are left out (no "missed drop" guesses here).
        private HashSet<int> LateOrders(int at, DateTime earliest, int d, int[] allowed)
        {
            var result = new HashSet<int>();
            var states = m_History.ToArray(); // [0] = before this drop, [1] = before the drop before it...
            var between = new List<Event>();
            for (int i = at - 1; i >= 0 && between.Count < MaxLateReorder; i--)
            {
                var e = m_Events[i];
                if (e.Kind == EventKind.CountReset) continue; // a new round: doesn't change the cycle
                if (e.Kind != EventKind.Drop || e.Time == DateTime.MinValue || e.Time < earliest) break;
                between.Insert(0, e);
            }
            for (int p = 1; p <= between.Count && p < states.Length; p++)
            {
                var cases = Step(states[p].Cases, d, allowed);
                for (int j = between.Count - p; j < between.Count && cases.Count > 0; j++)
                {
                    var e = between[j];
                    var a = e.Allowed;
                    int x = EnsureInPool(e.Powerup, ref a);
                    cases = Step(cases, x, a);
                }
                result.UnionWith(cases);
            }
            return result;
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
            m_State.OpenThisPeriod.Add(true);

            var both = new HashSet<int>(m_State.Cases);                // not from the cycle
            foreach (int c in Step(m_State.Cases, d, allowed)) both.Add(c | tag); // from the cycle
            m_State.Cases = both;
            ApplyRoundLimit();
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
            if (!m_Replaying) m_Events.Add(new Event { Kind = EventKind.George, Powerup = "full_ammo", Round = round, Time = DateTime.UtcNow });
            Save("full_ammo");
            m_State.George.Add(new GeorgeMax { Round = round });
            ApplyRoundLimit();
            Resolve();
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
        // True if event i was a sure cycle drop since the drop count last reset
        // (it used one of this round's drops).
        private bool CountedThisPeriod(int i) =>
            m_Events[i].Kind == EventKind.Drop && !m_Events.Skip(i + 1).Any(e => e.Kind == EventKind.CountReset);

        // The player fixes the round of the last George max (- / + next to
        // "Last George max"). Not past the current round; the 4-round gap to
        // the one before doesn't hold it back (the player knows best). Returns false if it can't move that way.
        public bool ShiftLastGeorge(int delta)
        {
            int i = m_Events.FindLastIndex(e => e.Kind == EventKind.George && e.Round > 0);
            if (i < 0) return false;
            int r = m_Events[i].Round + delta;
            if (r < 1 || (CurrentRound > 0 && r > CurrentRound)) return false;
            // The player's fix wins over the 4-round gap (the one before may
            // be the wrong one); only two on the same round can't be.
            int prev = m_Events.Take(i).Where(e => e.Kind == EventKind.George && e.Round > 0).Select(e => e.Round).DefaultIfEmpty(0).Max();
            if (prev > 0 && r == prev) r += delta;
            if (r < 1 || (CurrentRound > 0 && r > CurrentRound)) return false;
            var e0 = m_Events[i];
            m_Events[i] = new Event { Kind = EventKind.George, Powerup = e0.Powerup, Round = r, Time = e0.Time };
            Rebuild();
            return true;
        }

        public bool RemoveLast(string powerup) => RemoveLast(powerup, out _);

        public bool RemoveLast(string powerup, out bool usedRoundDrop)
        {
            usedRoundDrop = false;
            int i = m_Events.FindLastIndex(e => IsCycleCount(e) && e.Powerup == powerup);
            if (i < 0) return false;
            usedRoundDrop = CountedThisPeriod(i);
            m_Events.RemoveAt(i);
            Rebuild();
            return true;
        }

        // The player knows a Max Ammo was George's: it comes out of the cycle
        // and counts as a confirmed George max. Takes this round's counted
        // Max Ammo, or else the newest undecided shocked-zombie one; if none was
        // counted (nobody near it), just records the George max.
        // Returns the round it was put on.
        public int MarkGeorgeMax(int round) => MarkGeorgeMax(round, out _);

        // Returns the round it was put on, or -g if George already has a max
        // on round g close enough that a second can't be his (nothing changes).
        public int MarkGeorgeMax(int round, out bool usedRoundDrop)
        {
            usedRoundDrop = false;
            // George maxes are at least 4 rounds apart: one already marked or
            // proven on this round or the 3 before it means this press is a
            // repeat (or a mistake), so leave everything as it is.
            if (round > 0)
            {
                var near = m_State.George.Where(g => g.Round > 0 && Math.Abs(round - g.Round) < 4).ToList();
                if (near.Count > 0) return -near.Max(g => g.Round);
            }
            int i = m_Events.FindLastIndex(e => IsCycleCount(e) && e.Powerup == "full_ammo" && e.Round == round && round > 0);
            // Else the newest undecided shocked-zombie Max Ammo, if it's recent
            // enough to be the one the player means (this round or the 3 before).
            if (i < 0) i = m_Events.FindLastIndex(e => e.Kind == EventKind.Possible && e.Powerup == "full_ammo"
                && (round <= 0 || e.Round <= 0 || round - e.Round < 4));
            if (i >= 0)
            {
                int r = m_Events[i].Round > 0 ? m_Events[i].Round : round;
                usedRoundDrop = CountedThisPeriod(i);
                m_Events[i] = new Event { Kind = EventKind.George, Powerup = "full_ammo", Round = r, Time = m_Events[i].Time };
                Rebuild();
                return r;
            }
            ConfirmGeorgeMax(round);
            return round;
        }

        // The drop history, for the panel: every counted drop in order.
        // Index is the drop's place in the event log (pass it back to the
        // methods below). Kind: "cycle", "maybe" (George's or the cycle's),
        // "george".
        public class HistoryItem { public int Index; public string Powerup; public int Round; public string Kind; }

        public int EventCount => m_Events.Count;

        public List<HistoryItem> History()
        {
            var list = new List<HistoryItem>();
            var sure = SureGeorgeOpenRounds;
            for (int i = 0; i < m_Events.Count; i++)
            {
                var e = m_Events[i];
                if (e.Kind == EventKind.Decide || e.Kind == EventKind.CountReset) continue;
                string kind = e.Kind == EventKind.George ? "george" : e.Kind == EventKind.Drop ? "cycle" : "maybe";
                list.Add(new HistoryItem { Index = i, Powerup = e.Powerup, Round = e.Round, Kind = kind });
            }
            // A "maybe" that later drops proved: show what it turned out to be.
            var georgeRounds = new HashSet<int>(m_State.George.Select(g => g.Round));
            var open = new HashSet<int>(m_State.OpenRounds);
            foreach (var h in list.Where(h => h.Kind == "maybe"))
            {
                if (!open.Contains(h.Round) && !m_State.Unknowable.Contains(h.Round))
                    h.Kind = georgeRounds.Contains(h.Round) ? "george" : "cycle";
            }
            return list;
        }

        // History fixes. Each rebuilds the cycle from the start with the
        // change. usedRoundDrop: it counted (or now counts) toward this
        // round's drops.
        public bool RemoveAt(int index, out bool usedRoundDrop)
        {
            usedRoundDrop = false;
            if (index < 0 || index >= m_Events.Count || m_Events[index].Kind == EventKind.Decide || m_Events[index].Kind == EventKind.CountReset) return false;
            usedRoundDrop = CountedThisPeriod(index);
            m_Events.RemoveAt(index);
            Rebuild();
            return true;
        }

        // A drop nobody saw, just before the drop at index (or at the end).
        // Where a drop that spawned at this time belongs: before every
        // counted event that came after it. A drop noticed late (picked up
        // after a later drop was seen) goes back to its place in the order,
        // so it isn't read as a double drop.
        // The last drop counted at or after this time (its powerup and time).
        public bool LastDropSince(DateTime since, out string powerup, out DateTime time)
        {
            for (int i = m_Events.Count - 1; i >= 0; i--)
            {
                var e = m_Events[i];
                if (e.Time == DateTime.MinValue || e.Time < since) break;
                if (e.Kind == EventKind.Drop || e.Kind == EventKind.Possible) { powerup = e.Powerup; time = e.Time; return true; }
            }
            powerup = null; time = DateTime.MinValue;
            return false;
        }

        public int IndexForTime(DateTime spawned)
        {
            int i = m_Events.Count;
            while (i > 0 && m_Events[i - 1].Time != DateTime.MinValue && m_Events[i - 1].Time > spawned) i--;
            return i;
        }

        // The last powerup counted from the cycle before this index, or null.
        public string LastCountedBefore(int index)
        {
            for (int i = Math.Min(index, m_Events.Count) - 1; i >= 0; i--)
            {
                var e = m_Events[i];
                if (e.Kind == EventKind.Drop || e.Kind == EventKind.Possible) return e.Powerup;
            }
            return null;
        }

        // A cycle drop that spawned at this time, put at its place in the order.
        // lateSeconds: it was seen that long after it may have been picked up
        // (a Carpenter, from its points), so its place in the order isn't sure.
        public void OnDropAt(string powerup, int[] allowed, int round, DateTime spawned, out bool usedRoundDrop, out int index, double lateSeconds = 0)
        {
            DateTime earliest = lateSeconds > 0 ? spawned.AddSeconds(-lateSeconds) : DateTime.MinValue;
            index = IndexForTime(spawned);
            if (index >= m_Events.Count)
            {
                usedRoundDrop = true;
                OnDrop(powerup, allowed, spawned, earliest);
                return;
            }
            InsertBefore(index, powerup, out usedRoundDrop, round, allowed, spawned);
            if (earliest != DateTime.MinValue) { m_Events[index].Earliest = earliest; Rebuild(); }
        }

        public bool InsertBefore(int index, string powerup, out bool usedRoundDrop, int atRound = -1, int[] allowedThen = null, DateTime spawned = default(DateTime))
        {
            usedRoundDrop = false;
            if (index < 0 || index > m_Events.Count) return false;
            int round = atRound >= 0 ? atRound : index < m_Events.Count ? m_Events[index].Round : CurrentRound;
            var allowed = allowedThen ?? m_Pool.Select(p => NeverSkipped.Contains(p) ? Allowed : Unknown).ToArray();
            m_Events.Insert(index, new Event { Kind = EventKind.Drop, Powerup = powerup, Allowed = allowed, Round = round, Time = spawned });
            usedRoundDrop = CountedThisPeriod(index);
            Rebuild();
            return true;
        }

        // The Max Ammo at index was George's. False (nothing changes) if it
        // isn't a Max Ammo, is already George's, or George already has a max
        // within 3 rounds of it.
        public bool MarkGeorgeAt(int index, out bool usedRoundDrop)
        {
            usedRoundDrop = false;
            if (index < 0 || index >= m_Events.Count) return false;
            var e = m_Events[index];
            if (e.Powerup != "full_ammo" || !IsCycleCount(e)) return false;
            if (e.Round > 0 && m_Events.Where((x, j) => j != index && x.Kind == EventKind.George && x.Round > 0).Any(x => Math.Abs(x.Round - e.Round) < 4)) return false;
            usedRoundDrop = CountedThisPeriod(index);
            m_Events[index] = new Event { Kind = EventKind.George, Powerup = "full_ammo", Round = e.Round, Time = e.Time };
            Rebuild();
            return true;
        }

        public int CountedOf(string powerup) => m_Events.Count(e => IsCycleCount(e) && e.Powerup == powerup);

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
                for (int i = 0; i < events.Count; i++)
                {
                    var e = events[i];
                    m_ReplayIndex = i;
                    switch (e.Kind)
                    {
                        case EventKind.Drop: OnDrop(e.Powerup, e.Allowed, e.Time, e.Earliest); break;
                        case EventKind.Possible: OnPossibleDrop(e.Powerup, e.Allowed, e.Round); break;
                        case EventKind.George: ConfirmGeorgeMax(e.Round); break;
                        case EventKind.Decide: DecideMaybe(e.Round, e.GeorgeAnswer); break;
                        case EventKind.CountReset: OnDropCountReset(); break;
                    }
                }
            }
            finally { m_Replaying = false; m_ReplayIndex = -1; }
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
                    else if (anyNot && (!asCycle.SetEquals(asNot) || m_State.OpenThisPeriod[j]))
                    {
                        continue; // still open (this round's drop limit may still decide it)
                    }
                    else if (anyNot)
                    {
                        // Both versions have the same future: never knowable.
                        m_State.Unknowable.Add(m_State.OpenRounds[j]);
                    }
                    // else: proven a cycle drop, or both versions now have the
                    // same future (can never be known): stop tracking it.
                    else if (m_State.OpenThisPeriod[j])
                    {
                        m_State.LimitCount++; // proven a cycle drop: it used one of the round's drops
                    }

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
            m_State.OpenThisPeriod.RemoveAt(j);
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
            int freshSure = 0, freshMaybe = 0, carpOrNew = 0, otherMaybe = 0;
            int carp = m_Pool.IndexOf("carpenter");

            var usedSets = new HashSet<int>(LikelyCurrentCycles());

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

                // Only an unknown Carpenter left: the next drop is that
                // Carpenter or the first of a new cycle. Used drops stay red
                // (the title says a new cycle may start) instead of all
                // turning green.
                bool onlyCarp = !definiteAhead && possibleAhead && carp >= 0 && (used & (1 << carp)) == 0
                    && Enumerable.Range(0, n).All(i => i == carp || (used & (1 << i)) != 0
                        || (i < allowedNow.Length ? allowedNow[i] : Allowed) == NotAllowed);
                if (onlyCarp) carpOrNew++;
                else if (used != 0 && !definiteAhead) otherMaybe++;

                for (int i = 0; i < n; i++)
                {
                    int a = i < allowedNow.Length ? allowedNow[i] : Allowed;
                    bool isUsed = (used & (1 << i)) != 0;
                    if (!isUsed)
                    {
                        if (a != NotAllowed) state[i] = DropState.CanBeNext;
                        else if (state[i] == DropState.Used) state[i] = DropState.Later;
                    }
                    else if (!definiteAhead && !onlyCarp && a != NotAllowed)
                    {
                        state[i] = DropState.CanBeNext; // a new cycle may start
                    }
                }
            }

            newCycle = freshSure == usedSets.Count ? "YES"
                : carpOrNew > 0 && otherMaybe == 0 ? "CARP_OR_NEW"
                : freshMaybe > 0 || m_LikelyMaybeOver ? "MAYBE" : "NO";
            // Carpenter or a new cycle: show the cycle as it stands (all
            // used but the Carpenter); the title says a new cycle may start.
            if (newCycle == "CARP_OR_NEW")
                for (int i = 0; i < n; i++) state[i] = i == carp ? DropState.CanBeNext : DropState.Used;
            return m_Pool.Select((p, i) => new KeyValuePair<string, DropState>(p, state[i])).ToList();
        }
    }
}
