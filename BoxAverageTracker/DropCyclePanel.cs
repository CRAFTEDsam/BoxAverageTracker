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
    //  - Call of the Dead: a Max Ammo from a zombie George shocked. It can
    //    be George's Max Ammo or a normal cycle drop, and
    //    the player cannot tell which, so the tracker must not either.
    //
    // Special rounds (left out, and counted as special maxes):
    //  - dog rounds (Shi No Numa, Der Riese, Kino), monkey rounds (Ascension),
    //    thief rounds (Five). These rounds spawn only their special enemy,
    //    and special enemies never drop cycle powerups, so every powerup
    //    seen in one (the end-of-round Max Ammo, the thief's Fire Sale /
    //    Bonfire Sale, the monkeys' perk bottle) is out of the cycle.
    //    A round counts as special when its enemy is seen and no normal
    //    zombie is (Der Riese teleporter dogs come in normal rounds).
    //  - The next special round is shown as the range the game's rules allow
    //    (_zombiemode_ai_dogs / _monkey / _thief), never the real value:
    //    dogs first on 5-7, monkeys 1-3 rounds after power and a perk, the
    //    thief 1-3 rounds after power, then every 4 or 5 rounds.
    //
    // Moon:
    //  - The Hacker turns a powerup into another (Max Ammo <-> Fire Sale) on
    //    the same entity: it counts as what it first dropped as. A "zombie"
    //    powerup it hacks is deleted and a new Max Ammo spawned in its place:
    //    that replacement is not a new drop.
    //  - Powerups from the QED (good or bad) spawn where it exploded, from
    //    specific_powerup_drop: not from the cycle. The thrown QED is found by
    //    a model name containing "quantum".
    //
    // Teleporters (a player jumping across the map counts as a teleport):
    //  - Der Riese (special_powerup_drop): the teleporter drop (in the spawn
    //    room by the Kar98k) about 2 s after a teleport takes from the cycle on rounds 1-10; from round 11 it is
    //    random from the whole list and not from the cycle.
    //  - Kino (eeroom_powerup_drop): the powerup that can appear in the
    //    secret rooms is a set random one, not from the cycle (by its spots).
    //  - Ascension: the Double Points from the rocket at a fixed spot.
    //  - Call of the Dead: the Easter egg's Wunderwaffe reward (same model as
    //    a Death Machine) spawns once, by the metal door the egg is played
    //    at (ent_metal_door): the first Death Machine look-alike near it.
    // Anything else out of the cycle can be taken back with "Undo last drop".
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
        // Looping sound "zmb_electric_zombie_loop" (entity +0xB0).
        public const int ShockLoopSound = 202;
        // _ZOMBIE_ACTOR_FLAG_LAUNCH_RAGDOLL = 0: set by the flinger (fling_zombie,
        // zombie_coast_flinger.gsc), which also sets no_powerups.
        private const int FlungBit = 1 << 0;
        private const int MaxPlayers = 4;
        private const float FlungDistance = 400f; // ragdolls fly: allow more room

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

            // Only what a player could notice: a drop's effects (cycle, counts,
            // "Last:") wait until a player was near it or picked it up; one
            // nobody noticed is dropped.
            public readonly List<Action> Pending = new List<Action>();
            public bool Noticed;
            public bool Applied;
            public float LastX, LastY, LastZ;
        }

        // A player this close to a drop noticed it (game units, about an
        // inch each; measured from the player's feet to the drop's centre,
        // which floats 40 above the ground, like the game's 64-unit pickup).
        private const float NoticeDistance = 128f;
        // A player this close when it vanished picked it up (the announcer
        // then says it for everyone).
        private const float PickupDistance = 128f;

        private static void Do(Seen seen, Action effect) => seen.Pending.Add(effect);

        // Drops nobody was near that went away, kept a short while so a
        // player's own mark can use one up instead of counting it twice.
        private readonly List<Tuple<Seen, DateTime>> m_Unnoticed = new List<Tuple<Seen, DateTime>>();
        private BoxCycleTracker m_LastBox;

        // A player saw a drop too far away to count: they say what it was and
        // it is counted as a cycle drop, the same whether or not a matching
        // unnoticed drop exists (so marking can't be used to find hidden
        // drops). A matching unnoticed drop is used up so it isn't counted
        // twice if someone goes near it later.
        public void MarkSeen(string powerup)
        {
            if (powerup == "minigun") m_DeathMachineSeen = true;
            var match = m_Powerups.Values.FirstOrDefault(p => !p.Applied && !p.Noticed && p.Powerup == powerup)
                ?? m_Unnoticed.Select(t => t.Item1).FirstOrDefault(p => !p.Applied && p.Powerup == powerup);
            if (match != null)
            {
                match.Applied = true;
                match.Pending.Clear();
            }

            int[] allowed = m_LastBox != null ? AllowedNow(m_LastBox) : Enumerable.Repeat(DropCycleTracker.Unknown, Cycle.Pool.Count).ToArray();
            // Adding a Carpenter by hand: it did drop, so it was allowed.
            int ci = Cycle.IndexOf(powerup);
            if (ci >= 0 && ci < allowed.Length && allowed[ci] == DropCycleTracker.NotAllowed) allowed[ci] = DropCycleTracker.Allowed;
            m_DropsSinceReset++;
            Cycle.OnDrop(powerup, allowed);
            if (powerup == "carpenter") CarpenterListed = true;
            LastEvent = Pretty(powerup) + " (marked by you)";
        }

        // A player near a drop, on the same floor: within the distance across,
        // and the drop at about the player's height. A powerup floats ~40
        // units above the floor and a player's position is at their feet, so
        // one on the floor below or above, or under the map, doesn't count
        // even if the player stands right over it.
        private const float BelowFeet = 48f, AboveFeet = 112f;
        private bool PlayerWithin(float x, float y, float z, float distance) =>
            m_Players.Values.Any(p =>
            {
                float dz = z - p.Z;
                if (dz < -BelowFeet || dz > AboveFeet) return false;
                float dx = x - p.X, dy = y - p.Y;
                return dx * dx + dy * dy <= distance * distance;
            });

        // Applies a drop's effects once it is decided and noticed.
        private bool ApplyIfNoticed(Seen seen)
        {
            if (seen.Applied || !seen.Classified || !seen.Noticed) return false;
            seen.Applied = true;
            // A Fire Sale before the box has ever moved can't happen in a normal
            // game (get_valid_powerup needs chest_moves >= 1). With the power on
            // from the start, that's the strat tester mod: from now on, Fire
            // Sale is allowed whenever one isn't already on.
            if (seen.Powerup == "fire_sale" && !StratTester && PowerAtStart && m_LastBox != null
                && !m_LastBox.EverMoved && m_LastBox.WatchedFromStart)
            {
                StratTester = true;
                ShockLog?.Invoke("STRAT-TESTER fire sale before the box moved, power on at start");
            }
            foreach (var effect in seen.Pending) effect();
            seen.Pending.Clear();
            ShockLog?.Invoke("DROP-COUNTED " + seen.Powerup + " -> " + LastEvent);
            if (seen.Powerup == "carpenter" && seen.FromCycle) CarpenterListed = true;
            if (seen.Powerup == "fire_sale" && StratTester && LastEvent == "Fire Sale") LastEvent = "Fire Sale (strat tester: Fire Sale allowed before the box moves this game)";
            return true;
        }

        private class Electrified
        {
            public float X, Y, Z;
            public DateTime LastSeen;
            public int Actor;
            public bool Flung;           // launched by the flinger: can't drop cycle powerups
            public bool Wunderwaffe;     // killed by the Wunderwaffe: can't drop cycle powerups
            public DateTime? ClearedAt;  // flag gone but still alive (dying, or hit by the Human Gun)
            public bool Done;
        }

        private readonly Dictionary<int, Seen> m_Powerups = new Dictionary<int, Seen>();
        private readonly List<Seen> m_RecentPerkBottles = new List<Seen>();
        private readonly Dictionary<int, Electrified> m_Electrified = new Dictionary<int, Electrified>();

        // Special round enemy models, by map.
        private static readonly Dictionary<string, string[]> SpecialEnemy = new Dictionary<string, string[]>
        {
            { "zombie_cod5_sumpf", new[] { "zombie_wolf", "dog" } },
            { "zombie_cod5_factory", new[] { "zombie_wolf", "dog" } },
            { "zombie_theater", new[] { "zombie_wolf", "dog" } },
            { "zombie_cosmodrome", new[] { "c_zom_monkey_0", "monkey" } },
            { "zombie_pentagon", new[] { "c_zom_electrician_body", "thief" } },
        };
        private const double SpecialAfterSeconds = 10.0;

        private DateTime m_SpecialLastSeen = DateTime.MinValue;
        private readonly HashSet<int> m_SpecialEnemyRounds = new HashSet<int>();
        private readonly HashSet<int> m_NormalEnemyRounds = new HashSet<int>();
        private int m_SpecialMaxes;
        private int m_PowerRound;
        // Power on at the start (strat tester): the mod can move the round
        // (e.g. 1 -> 20) before the game starts, and George's unlock round is
        // counted from whatever round it was when the power went on. So the
        // power round is anywhere from m_PowerRound to m_PowerRoundHigh (the
        // round when the first zombie appeared).
        private int m_PowerRoundHigh;
        private bool m_ZombiesStarted;
        private int m_PerkRound;    // round the first perk was seen (0: not yet / unknown)
        private bool m_PowerRoundPending, m_PerkRoundPending; // seen, round not read yet
        private bool m_PerkSeen;
        private bool m_PerkChecked;
        private bool m_Scanned;

        // Moon: QEDs in flight, and where recent ones exploded.
        private const double QedSeconds = 1.5;
        private const float QedDistance = 150f;
        private const float ReplacedDistance = 24f;
        private readonly Dictionary<int, T5Entity> m_QedLive = new Dictionary<int, T5Entity>();
        private readonly List<Tuple<float, float, float, DateTime>> m_QedBursts = new List<Tuple<float, float, float, DateTime>>();

        // Teleports: a player that moved this far in one scan.
        private const float TeleportJump = 500f;
        private const double TeleportDropSeconds = 6.0;
        private readonly Dictionary<int, T5Entity> m_Players = new Dictionary<int, T5Entity>();
        private DateTime m_LastTeleport = DateTime.MinValue;

        // Moon: the Astronaut (_zombiemode_ai_astro.gsc). One at a time; the
        // next can spawn 1 or 2 rounds after one dies, only on the Moon, once
        // 25-75% of that round's zombies are dead. Never drops powerups.
        private const string MoonMapId = "zombie_moon";
        private const string AstronautModel = "c_zom_moon_pressure_suit_body_zombie";
        private bool m_AstroAlive;
        private int m_AstroLastRound;
        private int m_AstroDiedRound;

        // Moon: "teleported this round" box and the drop limit.
        public string MoonDropsText(string mapId)
        {
            int limit = 4;
            int left = Math.Max(0, limit - m_DropsSinceReset);
            return "Drops left this round: " + left + " of " + limit + (TeleportedThisRound ? " (reset by the teleport)" : "");
        }

        // Moon: the Biodome jump pad powerup (zombie_moon_jump_pad.gsc
        // moon_biodome_powerup_temptation). Every 60-180 s while the Biodome is
        // open, a powerup floats around a jump pad, switching between Fire
        // Sale, Insta-Kill, Nuke, Double Points and Carpenter. It is set up
        // directly (powerup_setup), never from the cycle, and doesn't count
        // toward the per-round limit. It spawns exactly on one of these
        // "struct_tempt_*" points (zombie_moon map data).
        private static readonly float[,] BiodomeTemptPoints =
        {
            { -1136f, 7280f, 256f },
            { -800f, 7280f, 256f },
            { -968f, 7112f, 256f },
            { -968f, 7448f, 256f },
            { -464f, 5960f, 256f },
            { -632f, 5792f, 256f },
            { -632f, 6128f, 256f },
            { -800f, 5960f, 256f },
            { -1256f, 6488f, 384f },
            { -1424f, 6320f, 384f },
            { -1424f, 6656f, 384f },
            { -216f, 6704f, 384f },
            { -384f, 6536f, 384f },
            { -384f, 6872f, 384f },
            { -552f, 6704f, 384f },
            { 240f, 7312f, 256f },
            { 240f, 7648f, 256f },
            { 408f, 7480f, 256f },
            { 72f, 7480f, 256f },
            { 440f, 6656f, 256f },
            { 608f, 6488f, 256f },
            { 608f, 6824f, 256f },
            { 776f, 6656f, 256f },
            { 1032f, 7048f, 384f },
            { 1032f, 7384f, 384f },
            { 864f, 7216f, 384f }
        };
        private const float BiodomeTemptDistance = 16f;

        private static bool AtBiodomeTemptPoint(float x, float y, float z)
        {
            for (int i = 0; i < BiodomeTemptPoints.GetLength(0); i++)
            {
                if (Dist(BiodomeTemptPoints[i, 0], BiodomeTemptPoints[i, 1], BiodomeTemptPoints[i, 2], x, y, z) <= BiodomeTemptDistance) return true;
            }
            return false;
        }

        // Kino: the secret-room powerup (zombie_theater_teleporter.gsc
        // eeroom_powerup_drop), 30% of secret-room teleports. A random one of
        // Nuke, Insta-Kill, Double Points, Carpenter, Fire Sale, Max Ammo,
        // Death Machine, from specific_powerup_drop: never from the cycle.
        // It spawns 40 units above one of these
        // "struct_random_powerup_post_teleport" points (zombie_theater map data).
        private static readonly float[,] KinoRoomDropPoints =
        {
            { -2600f, -1096f, 104f },
            { -2624f, 224f, 104f },
            { 1184f, 2632f, -320f },
            { 1984f, -2280f, 184f },
        };
        private const float KinoRoomDropDistance = 48f;

        private static bool AtKinoRoomDropPoint(float x, float y, float z)
        {
            for (int i = 0; i < KinoRoomDropPoints.GetLength(0); i++)
            {
                if (Dist(KinoRoomDropPoints[i, 0], KinoRoomDropPoints[i, 1], KinoRoomDropPoints[i, 2], x, y, z) <= KinoRoomDropDistance) return true;
            }
            return false;
        }

        // Call of the Dead: the Easter egg reward (consequences_will_never_be_the_same:
        // specific_powerup_drop "tesla" at the "consequence" struct, -424 1104 263
        // in the map data, spawned 40 units up). Same model as a Death Machine.
        private const float EggRewardX = -424f, EggRewardY = 1104f, EggRewardZ = 303f;
        private const float EggRewardDistance = 24f;
        private bool m_EggRewardSeen;

        // Per-round drop limit (_zombiemode_powerups: zombie_powerup_drop_max_per_round,
        // 4 on every map). powerup_round_start() resets the count each time
        // the round loop restarts, which on Moon also happens on every
        // teleport (to or from No Man's Land).
        private int m_LimitRound;
        private DateTime m_RoundResetAt = DateTime.MinValue;
        private int m_DropsSinceReset;
        public bool TeleportedThisRound { get; private set; }

        private DateTime m_ResetAt;

        private DateTime m_DeathMachineUntil = DateTime.MinValue;
        private DateTime m_NukeKillsUntil = DateTime.MinValue;
        private const double NukeKillSeconds = 20.0;
        private DateTime m_DeathMachineUnsureUntil = DateTime.MinValue;
        private bool m_KnowsFromStart;

        public DropCycleTracker Cycle { get; } = new DropCycleTracker();
        public bool PowerOn { get; private set; }

        // Call of the Dead: the last round George was seen on the map.
        private int m_GeorgeRound;

        // Can George give a Max Ammo in this round? (_zombiemode_ai_director:
        // once power is on, his first can come 1-3 rounds later; after one, the
        // next 4 or 5 rounds later.) This version can't see George on the map
        // (entity list), so every Max Ammo in such a round asks.
        private bool GeorgeMaxPossible(int round)
        {
            if (!PowerOn || round <= 0) return false;
            int last = Cycle.LastGeorgeRound;
            if (last > 0) return round >= last + 4;
            if (m_PowerRound > 0 && !PowerAtStart) return round > m_PowerRound;
            return true; // power round not seen (on at start, or joined late)
        }
        public string LastEvent { get; private set; } = "";

        public void Reset(string mapId, bool fromStartOfGame)
        {
            m_Powerups.Clear();
            m_RecentPerkBottles.Clear();
            m_GonePending.Clear();
            m_Electrified.Clear();
            m_GeorgeRound = 0;
            m_QedLive.Clear();
            m_Players.Clear();
            m_AstroAlive = false;
            m_LimitRound = 0;
            m_DropsSinceReset = 0;
            TeleportedThisRound = false;
            m_ResetAt = DateTime.UtcNow;
            m_EggRewardSeen = false;
            m_AstroLastRound = 0;
            m_AstroDiedRound = 0;
            m_LastTeleport = DateTime.MinValue;
            m_QedBursts.Clear();
            m_DeathMachineUntil = DateTime.MinValue;
            m_NukeKillsUntil = DateTime.MinValue;
            m_DeathMachineUnsureUntil = DateTime.MinValue;
            m_KnowsFromStart = fromStartOfGame;
            m_SpecialLastSeen = DateTime.MinValue;
            m_SpecialEnemyRounds.Clear();
            m_NormalEnemyRounds.Clear();
            m_SpecialMaxes = 0;
            m_SpecialMaxRound = -1;
            m_ThiefFireSaleRound = -1;
            m_ThiefDrops.Clear();
            m_AutoSpecialRounds.Clear();
            m_SpecialMaxRoundBefore = -1;
            m_MoonFirstTripDone = false;
            m_LastNextText.Clear();
            m_FiveLastCounted = null;
            m_LastAtTeleSpot = DateTime.MinValue;
            m_PowerRound = 0;
            m_StratPowerRoundPending = false;
            m_PowerRoundHigh = 0;
            m_ZombiesStarted = false;
            m_ShockKills.Clear();
            ShockedMaxQuestions.Clear();
            DropsWhileAsking.Clear();
            m_UnseenKillRounds.Clear();
            m_PerkRound = 0;
            m_PowerRoundPending = false;
            m_PerkRoundPending = false;
            m_QuickReviveBought = false;
            m_DeathMachineSeen = false;
            CarpenterListed = false;
            PowerAtStart = false;
            StratTester = false;
            m_PerkSeen = false;
            m_PerkChecked = false;
            m_Scanned = false;
            PowerOn = false;
            LastEvent = "";

            if (fromStartOfGame) Cycle.Reset(mapId);
            else Cycle.ResetUnknownHistory(mapId);
        }

        // What is allowed right now, per pool entry, from visible things.
        public bool DeathMachineHeld => DateTime.UtcNow < m_DeathMachineUntil || (DeathMachineOnScreen && m_ActiveDmIsCycle);
        // From the screen (DropHud): a Death Machine icon on. Only the cycle's
        // shows orange: George's (taken out of the cycle) doesn't.
        public bool DeathMachineOnScreen { get; set; }
        private bool m_ActiveDmIsCycle;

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
                        // One already on can stop a new one from dropping, but
                        // that skip is rare and the cycle corrects itself, so
                        // it isn't modelled: only "box never moved" counts.
                        if (box.EverMoved || StratTester) a[i] = DropCycleTracker.Allowed;
                        else a[i] = m_KnowsFromStart && box.WatchedFromStart ? DropCycleTracker.NotAllowed : DropCycleTracker.Unknown;
                        break;

                    case "minigun":
                        // Holding one can stop a new one from dropping, but that
                        // skip is rare and the cycle corrects itself, so it
                        // isn't modelled: only the before-power rule counts.
                        if (PowerOn || m_DeathMachineSeen) a[i] = DropCycleTracker.Allowed;
                        // Before power (minigun_no_drop): only in solo, and only once
                        // Quick Revive has been bought (its icon was seen).
                        else if (Math.Max(m_Players.Count, PlayersInGame) > 1) a[i] = DropCycleTracker.NotAllowed;
                        else if (m_QuickReviveBought) a[i] = DropCycleTracker.Allowed;
                        else a[i] = m_KnowsFromStart ? DropCycleTracker.NotAllowed : DropCycleTracker.Unknown;
                        break;

                    case "carpenter":
                        // Needs 5 fully torn-down windows when its turn comes.
                        // The app doesn't read the windows (a player can't see
                        // them all), so it stays unknown: a Carpenter dropping
                        // shows it was in the cycle, and a new cycle starting
                        // without one shows it was skipped.
                        a[i] = DropCycleTracker.Unknown;
                        break;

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
            if (round > 0) Cycle.CurrentRound = round;
            var now = DateTime.UtcNow;
            bool changed = false;

            // Power: perk machines switch to their "_on" model. Pack-a-Punch uses
            // an "_on" model from the start, and solo Quick Revive is on
            // without power, so neither counts.
            if (!PowerOn && entities.Any(e => { string m = names.Model(e.ModelIndex); return m.StartsWith("zombie_vending_") && m.EndsWith("_on") && !m.StartsWith("zombie_vending_packapunch") && !m.StartsWith("zombie_vending_revive"); }))
            {
                PowerOn = true;
                // On at the very start (round 1 or before the round is read):
                // the strat tester mod turns it on at launch.
                if (round <= 1 && m_KnowsFromStart) PowerAtStart = true;
                // The round power went on is only known if we saw it happen;
                // at the very start the round may not be readable yet.
                if (m_Scanned || m_KnowsFromStart) m_PowerRoundPending = true;
            }
            m_Scanned = true;
            if (m_PowerRoundPending && round > 0) { m_PowerRound = round; m_PowerRoundPending = false; }
            if (!m_ZombiesStarted)
            {
                if (PowerAtStart && round > 0) m_PowerRoundHigh = Math.Max(m_PowerRoundHigh, round);
                if (entities.Any(e => { string m = names.Model(e.ModelIndex); return m.StartsWith("c_zom_") && !m.Contains("george"); }))
                    m_ZombiesStarted = true;
            }
            if (m_PerkRoundPending && round > 0) { m_PerkRound = round; m_PerkRoundPending = false; }

            TrackSpecialEnemies(entities, names, mapId, round, now);

            // Call of the Dead: note the rounds George is on the map (alive).
            if (mapId == CotdMapId && round > 0 && entities.Any(e => e.Health > 0 && names.Model(e.ModelIndex).StartsWith("c_zom_george")))
                m_GeorgeRound = round;

            TrackQeds(entities, names, now);
            if (round > 0 && round != m_LimitRound)
            {
                m_LimitRound = round;
                m_DropsSinceReset = 0;
                m_RoundResetAt = now;
                Cycle.OnDropCountReset();
                TeleportedThisRound = false;
            }
            if (TrackTeleports(entities, now)) NoteTeleport(mapId, now);
            // Der Riese: someone at the teleporter drop's spot (for a Carpenter,
            // only seen once the boards are rebuilt, well after it's taken).
            if (mapId == "zombie_cod5_factory" && PlayerAt(44f, -526f, 1f, 110f)) m_LastAtTeleSpot = now;
            if (mapId == MoonMapId)
            {
                TrackAstronaut(entities, names, round);
            }

            m_LastBox = box;
            int[] allowed = AllowedNow(box);
            var present = new HashSet<int>();

            // Powerup entities this scan, to spot one deleted and respawned.
            var powerupNumbers = new HashSet<int>(entities.Where(e => PowerupModels.ContainsKey(names.Model(e.ModelIndex))).Select(e => e.Number));

            foreach (var ent in entities)
            {
                string model = names.Model(ent.ModelIndex);
                if (!PowerupModels.TryGetValue(model, out string powerup))
                {
                    continue;
                }

                present.Add(ent.Number);
                bool near = PlayerWithin(ent.X, ent.Y, ent.Z, NoticeDistance);
                if (m_Powerups.TryGetValue(ent.Number, out Seen known))
                {
                    // Already seen. It may move (a monkey carrying it) or change
                    // type (Shangri-La monkeys flip it, Moon's Hacker swaps it):
                    // the cycle only counts what it was when it first appeared.
                    known.Current = powerup;
                    known.LastX = ent.X; known.LastY = ent.Y; known.LastZ = ent.Z;
                    if (near && !known.Noticed) { known.Noticed = true; changed |= ApplyIfNoticed(known); }
                    continue;
                }

                var seen = new Seen
                {
                    Powerup = powerup, Current = powerup, X = ent.X, Y = ent.Y, Z = ent.Z,
                    Spawned = now, AllowedAtSpawn = allowed, Round = round,
                    LastX = ent.X, LastY = ent.Y, LastZ = ent.Z, Noticed = near,
                };
                m_Powerups[ent.Number] = seen;

                // Moon's Hacker on a "zombie" powerup: deleted and a new one
                // spawned right where it was. Not a new drop.
                // Only on Moon: elsewhere a drop picked up as the next one
                // spawns on the same spot (players standing in one place) must
                // not hide the new one.
                var replaced = mapId != MoonMapId ? null : m_Powerups.Where(kv => kv.Key != ent.Number && !powerupNumbers.Contains(kv.Key)
                    && Dist(kv.Value, seen) <= ReplacedDistance).Select(kv => kv.Value).FirstOrDefault();
                if (replaced != null)
                {
                    seen.Classified = true;
                    replaced.Classified = true;
                    LastEvent = Pretty(replaced.Current) + " hacked into " + Pretty(powerup) + " (not a new drop)";
                    changed = true;
                    continue;
                }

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

                // A Nuke picked up kills zombies one by one for a while
                // (nuke_powerup: 0.1-0.7 s apart), also with health + 666.
                if (gone.Current == "nuke" && (now - gone.Spawned).TotalSeconds < PickedUpBeforeSeconds)
                    m_NukeKillsUntil = now.AddSeconds(NukeKillSeconds);
                // Picked up: a player right where it was. Also any drop gone
                // well before its ~26 s timeout: someone picked it up, and a
                // pickup is seen and heard by everyone (announcer, HUD icon),
                // even if the player positions missed it.
                if (!gone.Noticed && PlayerWithin(gone.LastX, gone.LastY, gone.LastZ, PickupDistance)) gone.Noticed = true;
                if (!gone.Noticed && (now - gone.Spawned).TotalSeconds < PickedUpBeforeSeconds) gone.Noticed = true;
                if (!gone.Classified && NeedsPerkCheck(gone, mapId) && (now - gone.Spawned).TotalSeconds < GeorgePairSeconds)
                {
                    // Call of the Dead: a Death Machine look-alike picked up at
                    // once. George's death drop puts its perk bottle down a
                    // moment later, so wait for it before deciding.
                    m_GonePending.Add(Tuple.Create(gone, now));
                    continue;
                }
                changed |= FinishGone(gone, now, mapId);
            }

            foreach (var t in m_GonePending.Where(t => (now - t.Item1.Spawned).TotalSeconds >= GeorgePairSeconds).ToList())
            {
                m_GonePending.Remove(t);
                changed |= FinishGone(t.Item1, t.Item2, mapId);
            }

            foreach (var seen in m_Powerups.Values.Where(s => !s.Classified && (now - s.Spawned).TotalSeconds >= (NeedsPerkCheck(s, mapId) ? GeorgePairSeconds : ClassifyDelaySeconds)).ToList())
            {
                Classify(seen, mapId);
                changed |= ApplyIfNoticed(seen);
            }

            m_RecentPerkBottles.RemoveAll(p => (now - p.Spawned).TotalSeconds > 10);
            m_Unnoticed.RemoveAll(t => (now - t.Item2).TotalSeconds > 60);
            return changed;
        }

        // Call of the Dead: George's death drop (Death Machine / Wunderwaffe
        // model) only shows as his once its perk bottle appears beside it.
        private static bool NeedsPerkCheck(Seen seen, string mapId) => mapId == CotdMapId && seen.Powerup == "minigun";
        private readonly List<Tuple<Seen, DateTime>> m_GonePending = new List<Tuple<Seen, DateTime>>();

        // A powerup that went away: count it (if noticed) and note what its
        // pickup means.
        private bool FinishGone(Seen gone, DateTime goneAt, string mapId)
        {
            bool changed = false;
            if (!gone.Classified)
            {
                Classify(gone, mapId);
            }
            // A Death Machine picked up blocks another for 30 s. The
            // Wunderwaffe powerup (George's, the Easter egg's) uses the
            // same model (add_zombie_powerup "tesla", "zombie_pickup_minigun")
            // but doesn't turn the Death Machine on, so only a cycle one counts.
            if (gone.Current == "minigun" && gone.FromCycle)
            {
                double life = (goneAt - gone.Spawned).TotalSeconds;
                if (life < PickedUpBeforeSeconds) m_DeathMachineUntil = goneAt.AddSeconds(DeathMachineSeconds);
                else m_DeathMachineUnsureUntil = goneAt.AddSeconds(DeathMachineSeconds);
            }
            // George's death drop picked up: a real Death Machine also blocks
            // a cycle one for 30 s, a Wunderwaffe doesn't, and they look the
            // same, so a cycle Death Machine is unknown for that time.
            else if (gone.Current == "minigun" && mapId == CotdMapId && gone.Noticed
                && (goneAt - gone.Spawned).TotalSeconds < PickedUpBeforeSeconds)
            {
                var until = goneAt.AddSeconds(DeathMachineSeconds);
                if (until > m_DeathMachineUnsureUntil) m_DeathMachineUnsureUntil = until;
            }
            changed |= ApplyIfNoticed(gone); // not noticed: as if it never dropped
            if (!gone.Applied)
            {
                m_Unnoticed.Add(Tuple.Create(gone, goneAt));
                ShockLog?.Invoke("DROP-UNNOTICED " + gone.Powerup + " players=" + m_Players.Count
                    + " nearest=" + (m_Players.Count == 0 ? "none" : ((int)m_Players.Values.Min(p => Dist(p.X, p.Y, p.Z, gone.LastX, gone.LastY, gone.LastZ))).ToString()));
            }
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
                    Do(seen, () => LastEvent = Pretty(seen.Powerup) + " (not from the cycle)");
                    return true;
            }


            // Teleporter drops.
            bool afterTeleport = (seen.Spawned - m_LastTeleport).TotalSeconds <= TeleportDropSeconds && seen.Spawned >= m_LastTeleport;
            if (afterTeleport && mapId == "zombie_cod5_factory" && seen.Round > 10)
            {
                Do(seen, () => LastEvent = Pretty(seen.Powerup) + " from the teleporter (round 11+: not from the cycle)");
                return true;
            }
            // Kino: the secret-room powerup, by its fixed spots.
            if (mapId == "zombie_theater" && AtKinoRoomDropPoint(seen.X, seen.Y, seen.Z))
            {
                Do(seen, () => LastEvent = Pretty(seen.Powerup) + " in the secret room (not from the cycle)");
                return true;
            }
            if (mapId == "zombie_cosmodrome" && seen.Powerup == "double_points"
                && Math.Abs(seen.X - 1379f) < 100f && Math.Abs(seen.Y - 380.5f) < 100f)
            {
                Do(seen, () => LastEvent = "Double Points from the rocket (not from the cycle)");
                return true;
            }

            // Moon: the Biodome jump pad powerup (not from the cycle).
            if (mapId == MoonMapId && AtBiodomeTemptPoint(seen.X, seen.Y, seen.Z))
            {
                Do(seen, () => LastEvent = "Biodome jump pad powerup (not from the cycle)");
                return true;
            }

            // Moon: from the QED (spawned where it exploded).
            if (m_QedBursts.Any(q => Math.Abs((seen.Spawned - q.Item4).TotalSeconds) <= QedSeconds
                && Dist(q.Item1, q.Item2, q.Item3, seen.X, seen.Y, seen.Z) <= QedDistance))
            {
                Do(seen, () => LastEvent = Pretty(seen.Powerup) + " from the QED (not from the cycle)");
                return true;
            }

            // Anything that appears during a special round (or just after its
            // last enemy died) is a special drop.
            if (SpecialEnemy.TryGetValue(mapId ?? "", out string[] special) && seen.Round > 0
                && !m_NormalEnemyRounds.Contains(seen.Round)
                && m_SpecialLastSeen >= seen.Spawned.AddSeconds(-SpecialAfterSeconds))
            {
                if (seen.Powerup == "full_ammo")
                {
                    Do(seen, () => m_SpecialMaxes++);
                    Do(seen, () => LastEvent = "Max Ammo from the " + special[1] + " round (not from the cycle)");
                }
                else
                {
                    Do(seen, () => LastEvent = Pretty(seen.Powerup) + " from the " + special[1] + " round (not from the cycle)");
                }
                return true;
            }

            // A reward that comes with a perk bottle next to it: George's death
            // drop on Call of the Dead (Death Machine / Wunderwaffe), the end of
            // a monkey round on Ascension (Max Ammo).
            if ((seen.Powerup == "minigun" || seen.Powerup == "full_ammo") && m_RecentPerkBottles.Any(p =>
                Math.Abs((p.Spawned - seen.Spawned).TotalSeconds) <= GeorgePairSeconds && Dist(p, seen) <= GeorgePairDistance))
            {
                Do(seen, () => LastEvent = mapId == CotdMapId ? "George's weapon drop (not from the cycle)" : Pretty(seen.Powerup) + " reward (not from the cycle)");
                return true;
            }

            // The Easter egg Wunderwaffe, at its fixed spot (once a game).
            if (mapId == CotdMapId && seen.Powerup == "minigun" && !m_EggRewardSeen
                && Dist(EggRewardX, EggRewardY, EggRewardZ, seen.X, seen.Y, seen.Z) <= EggRewardDistance)
            {
                m_EggRewardSeen = true;
                Do(seen, () => LastEvent = "Easter egg Wunderwaffe (not from the cycle)");
                return true;
            }

            // Call of the Dead: a Max Ammo in a round George could give his
            // (power on, George on the map this round, at least 4 rounds since
            // his last) isn't counted yet: the player is asked. "Cycle max"
            // puts it into the cycle at its place in the order, "George max"
            // records it as George's. Any other Max Ammo is a cycle drop.
            if (mapId == CotdMapId && seen.Powerup == "full_ammo" && GeorgeMaxPossible(seen.Round))
            {
                Do(seen, () =>
                {
                    // Answered George for this round meanwhile: a cycle drop.
                    int lastGeorge = Cycle.LastGeorgeRound;
                    if (lastGeorge > 0 && Math.Abs(seen.Round - lastGeorge) < 4)
                    {
                        Cycle.OnDropAt(seen.Powerup, seen.AllowedAtSpawn, seen.Round, seen.Spawned, out bool used0, out _);
                        if (used0) m_DropsSinceReset++;
                        return;
                    }
                    ShockedMaxQuestions.Add(new ShockedMaxQuestion { Spawned = seen.Spawned, Round = seen.Round, Allowed = seen.AllowedAtSpawn, Reason = "with George on the map" });
                    LastEvent = "Max Ammo with George on the map: George max or cycle max?";
                });
                return true;
            }

            seen.FromCycle = true;
            Do(seen, () =>
            {
                // Counted at its place in the order (by when it spawned), so a
                // drop picked up late isn't read as coming after later drops.
                Cycle.OnDropAt(seen.Powerup, seen.AllowedAtSpawn, seen.Round, seen.Spawned, out bool used, out _);
                if (used) m_DropsSinceReset++;
                if (ShockedMaxQuestions.Count > 0) DropsWhileAsking.Add(Pretty(seen.Powerup));
                LastEvent = Pretty(seen.Powerup);
            });
            return true;
        }

        // ------------------------------------------------------------------
        // Without the entity list: a drop is known when it is picked up
        // (PickupWatcher), and power from a perk being bought.

        // Power is on. switchedNow: seen turning on this round (the power
        // switch's objective, or a perk bought); otherwise it was already on
        // when first read: at the very start that's the strat tester, later
        // the round it went on isn't known.
        public void NotePowerOn(int round, bool switchedNow)
        {
            if (PowerOn) return;
            PowerOn = true;
            if (switchedNow) { if (round > 0) m_PowerRound = round; }
            else if (m_KnowsFromStart && round <= 1) PowerAtStart = true;
            LastEvent = "Power on";
        }

        // A player within reach of a spot (feet up to a floor below the
        // floating drop, or above it).
        private bool PlayerAt(float x, float y, float z, float reach) =>
            m_Players.Values.Any(p =>
            {
                float dx = p.X - x, dy = p.Y - y, dz = p.Z - z;
                return dx * dx + dy * dy <= reach * reach && (float.IsNaN(z) || (dz > -120f && dz < 120f));
            });

        private const double MainframeDropSeconds = 30.0; // teleporter drop: spawned 2 s after a teleport, gone ~25 s later

        private string NotFromCycleByPlace(string powerup, string mapId, int round, DateTime now)
        {
            switch (mapId)
            {
                case "zombie_cod5_factory":
                    // The teleporter drop (special_powerup_drop at "teleporter_powerup",
                    // 44 -526: across the spawn room from the mainframe, by the
                    // Kar98k), 2 s after a teleport: rounds 1-10 the cycle's next
                    // drop, from round 11 a random one, not from the cycle.
                    // Linking a teleporter drops one too, with nobody teleporting.
                    if (round > 10 && PlayerAt(44f, -526f, 1f, 110f))
                        return Pretty(powerup) + " from the teleporter (round 11+: not from the cycle)";
                    break;
                case "zombie_theater":
                    for (int i = 0; i < KinoRoomDropPoints.GetLength(0); i++)
                        if (PlayerAt(KinoRoomDropPoints[i, 0], KinoRoomDropPoints[i, 1], KinoRoomDropPoints[i, 2], 110f))
                            return Pretty(powerup) + " in the secret room (not from the cycle)";
                    break;
                case "zombie_cosmodrome":
                    if (powerup == "double_points" && PlayerAt(1379f, 380.5f, float.NaN, 160f))
                        return "Double Points from the rocket (not from the cycle)";
                    break;
                case "zombie_moon":
                    for (int i = 0; i < BiodomeTemptPoints.GetLength(0); i++)
                        if (PlayerAt(BiodomeTemptPoints[i, 0], BiodomeTemptPoints[i, 1], BiodomeTemptPoints[i, 2], 80f))
                            return Pretty(powerup) + " from the Biodome jump pad (not from the cycle)";
                    break;
                case "zombie_coast":
                    if (powerup == "minigun" && !m_EggRewardSeen && PlayerAt(EggRewardX, EggRewardY, EggRewardZ, 110f))
                    {
                        m_EggRewardSeen = true;
                        return "Easter egg Wunderwaffe (not from the cycle)";
                    }
                    break;
            }
            return null;
        }

        // Call of the Dead: George's death drop is a Wunderwaffe or a Death
        // Machine with a free perk bottle next to it (director_death). A free
        // perk given within this long (27 s) of a Death Machine makes it George's;
        // with every player already on every perk the bottle gives nothing,
        // so then it asks.
        private const double GeorgeDropSeconds = 27.0;
        // George drops one Death Machine (or Wunderwaffe) per death, so one free
        // perk accounts for one Death Machine: a second one near it is the cycle's.
        private DateTime m_LastFreePerk = DateTime.MinValue;
        private bool m_FreePerkClaimed = true;
        private DateTime m_LastCycleDeathMachine = DateTime.MinValue;
        private DateTime m_LastGeorgeDm = DateTime.MinValue;
        public bool EveryoneHasAllPerks { get; set; }
        // The panel option: ask about a Death Machine when every player has
        // every perk. Off: it counts as the cycle's (George drops his
        // Wunderwaffe in most games).
        public bool AskGeorgeDeathMachine { get; set; }

        // The strat tester mod (perks handed out at spawn): power is on and
        // Fire Sale can drop before the box has ever moved.
        public void NoteStratTester(int round)
        {
            StratTester = true;
            NotePowerOn(round, false);
            // Power came on with the game: its first round is the power round
            // (George's first max unlocks 1-3 rounds after it).
            m_StratPowerRoundPending = true;
            NoteRoundForStratTester(round);
            LastEvent = "Strat tester: power on, Fire Sale allowed";
        }

        private bool m_StratPowerRoundPending;
        public void NoteRoundForStratTester(int round)
        {
            if (!m_StratPowerRoundPending || round <= 0) return;
            m_StratPowerRoundPending = false;
            if (m_PowerRound == 0) m_PowerRound = round;
        }

        // A Nuke counted from its white flash got no Nuke points after it:
        // the flash was something else. It comes back out of the cycle.
        public bool LastNukeCounted { get; set; }

        public void CancelNuke()
        {
            if (!LastNukeCounted) return;
            LastNukeCounted = false;
            if (!Cycle.RemoveLast("nuke", out bool used)) return;
            if (used && m_DropsSinceReset > 0) m_DropsSinceReset--;
            LastEvent = "White flash wasn't a Nuke (no Nuke points): taken back out";
        }

        // George's Wunderwaffe picked up (its perk bottle, if one came, is
        // accounted for: a Death Machine soon after isn't George's).
        public void NoteGeorgeWaffe()
        {
            m_FreePerkClaimed = true;
            m_LastGeorgeDm = DateTime.UtcNow;
            LastEvent = "George's Wunderwaffe (not from the cycle)";
        }

        public void NoteFreePerk(string mapId)
        {
            var now = DateTime.UtcNow;
            // The bottle gives every player a perk at once: one bottle.
            if ((now - m_LastFreePerk).TotalSeconds < 2.0) return;
            m_LastFreePerk = now;
            m_FreePerkClaimed = false;
            if (mapId != CotdMapId) return;
            // A Death Machine already counted just before: it was George's.
            if ((now - m_LastCycleDeathMachine).TotalSeconds <= GeorgeDropSeconds && Cycle.RemoveLast("minigun"))
            {
                m_LastCycleDeathMachine = DateTime.MinValue;
                m_FreePerkClaimed = true;
                m_LastGeorgeDm = now;
                m_ActiveDmIsCycle = false;
                if (m_DropsSinceReset > 0) m_DropsSinceReset--;
                LastEvent = "George's Death Machine (taken back out of the cycle: a free perk came with it)";
            }
        }

        private int m_SpecialMaxRound = -1;
        private int m_ThiefFireSaleRound = -1;
        private bool m_MoonFirstTripDone;
        private string m_FiveLastCounted;
        private DateTime m_ThiefMaxAt = DateTime.MinValue;
        private DateTime m_FiveLastCountedAt = DateTime.MinValue;
        private const double ThiefPairSeconds = 6.0;
        // A drop stays on the ground 26.5 s (powerup_timeout): the thief's
        // Fire Sale and Max Ammo, dropped together, can be picked up that far
        // apart (one left for a partner to reach a box first).
        private const double ThiefDropLifeSeconds = 24.0; // the player's choice (drops last 26.5 s)
        private DateTime m_LastAtTeleSpot = DateTime.MinValue;
        private const double SpecialMaxAfterSeconds = 90.0;

        // A powerup was picked up now. Same rules as for a drop seen on the
        // ground: a special round's Max Ammo isn't from the cycle; on Call of
        // the Dead a Max Ammo in a round George could give one asks; anything
        // else is a cycle drop.
        // msAgo: picked up that long ago (seen only later: picked up again
        // while the same drop was running); it goes in at that time.
        public void OnPickup(string powerup, string mapId, int round, BoxCycleTracker box, int msAgo = 0)
        {
            if (powerup == "minigun") m_DeathMachineSeen = true;
            var now = DateTime.UtcNow.AddMilliseconds(-msAgo);
            if (round > 0) Cycle.CurrentRound = round;

            // Drops that aren't from the cycle, by where they are: the player
            // picking it up stands at its spot, so a player at one of these
            // fixed spots when it's picked up means it came from there.
            if (mapId == CotdMapId && powerup == "minigun")
            {
                if (!m_FreePerkClaimed && (now - m_LastFreePerk).TotalSeconds <= GeorgeDropSeconds)
                {
                    m_FreePerkClaimed = true;
                    m_LastGeorgeDm = now;
                    m_ActiveDmIsCycle = false;
                    LastEvent = "George's Death Machine (a free perk came with it: not from the cycle)";
                    return;
                }
                if (AskGeorgeDeathMachine && EveryoneHasAllPerks && (now - m_LastGeorgeDm).TotalSeconds > GeorgeDropSeconds)
                {
                    ShockedMaxQuestions.Add(new ShockedMaxQuestion { Spawned = now, Round = round, Allowed = m_LastBox != null ? AllowedNow(m_LastBox) : Enumerable.Repeat(DropCycleTracker.Unknown, Cycle.Pool.Count).ToArray(), Reason = "picked up, everyone has every perk", Powerup = "minigun" });
                    m_ActiveDmIsCycle = false; // not orange until answered "cycle"
                    LastEvent = "Death Machine: George's or the cycle's?";
                    return;
                }
            }

            // Five's thief: the Bonfire Sale only ever comes from him, and the
            // Fire Sale he drops when killed in his round (or just after it)
            // isn't from the cycle either, like his Max Ammo.
            // Der Riese, round 11+: a Carpenter is seen late, so whether it was
            // the teleporter's can't be told by where the player is then.
            // Someone stood at the teleporter drop's spot shortly before: taken
            // as the teleporter's (the cycle sorts itself out if not).
            if (powerup == "carpenter" && mapId == "zombie_cod5_factory" && round > 10 && (now - m_LastAtTeleSpot).TotalSeconds <= 30)
            {
                m_LastAtTeleSpot = DateTime.MinValue; // one teleporter drop
                LastEvent = "Carpenter from the teleporter (not from the cycle)";
                return;
            }
            if (powerup == "bonfire_sale")
            {
                // Only the thief drops it (killed before he took a weapon):
                // this is a thief round, and a Max Ammo counted just before
                // was his too.
                if (mapId == "zombie_pentagon")
                {
                    NoteThiefRound(round);
                    m_ThiefFireSaleRound = LastSpecialRound(); // his sale this time (no Fire Sale from him)
                    if (IsSpecialRound(round) && m_FiveLastCounted == "full_ammo" && (now - m_FiveLastCountedAt).TotalSeconds <= ThiefPairSeconds && Cycle.RemoveLast("full_ammo"))
                    {
                        if (m_DropsSinceReset > 0) m_DropsSinceReset--;
                        NoteThiefDrop("full_ammo", round, m_FiveLastCountedAt, round);
                        m_FiveLastCounted = null;
                        ClaimSpecialMax(round);
                    }
                }
                LastEvent = "Bonfire Sale (from the thief: not from the cycle)";
                return;
            }
            // Five: the thief, when killed, drops a Fire Sale and a Max Ammo
            // together where he dies. Both picked up within a few seconds:
            // that was a thief round (even if it wasn't seen starting), and
            // neither is from the cycle (the first one counted comes back out).
            if (mapId == "zombie_pentagon" && (powerup == "fire_sale" || powerup == "full_ammo"))
            {
                string other = powerup == "fire_sale" ? "full_ammo" : "fire_sale";
                // (Not within 3 rounds of the last thief round: he can't come then.)
                if (m_FiveLastCounted == other && (now - m_FiveLastCountedAt).TotalSeconds <= ThiefPairSeconds
                    && (IsSpecialRound(round) || !SpecialTooSoon(round)) && Cycle.RemoveLast(other))
                {
                    if (m_DropsSinceReset > 0) m_DropsSinceReset--;
                    if (!IsSpecialRound(round)) NoteSpecialRound(round, true);
                    NoteThiefDrop(other, round, m_FiveLastCountedAt, round);
                    NoteThiefDrop(powerup, round, now, round);
                    m_FiveLastCounted = null;
                    ClaimSpecialMax(round);
                    m_ThiefFireSaleRound = round;
                    LastEvent = "Thief killed: his Fire Sale and Max Ammo (not from the cycle)";
                    return;
                }
            }
            // Five, once a thief round is known: the first Max Ammo picked up
            // after it is his, whenever (got away: the Max Ammo at his start;
            // killed: by where he died). A Fire Sale is his only when killed,
            // so only with his Max Ammo (up to 24 s apart: they both lie there
            // 26.5 s); any other
            // Fire Sale, like the next round's first drop, is the cycle's.
            if (mapId == "zombie_pentagon" && (powerup == "full_ammo" || powerup == "fire_sale"))
            {
                int lastThief = LastSpecialRound();
                if (lastThief > 0 && powerup == "full_ammo" && m_SpecialMaxRound != lastThief)
                {
                    m_ThiefMaxAt = now;
                    ClaimSpecialMax(lastThief);
                    NoteThiefDrop("full_ammo", round, now, lastThief);
                    LastEvent = "Max Ammo from the thief (not from the cycle)";
                    // His Fire Sale picked up first (both lie there up to 26.5 s):
                    // it comes back out of the cycle.
                    if (m_ThiefFireSaleRound != lastThief && m_FiveLastCounted == "fire_sale" && (now - m_FiveLastCountedAt).TotalSeconds <= ThiefDropLifeSeconds && Cycle.RemoveLast("fire_sale"))
                    {
                        if (m_DropsSinceReset > 0) m_DropsSinceReset--;
                        NoteThiefDrop("fire_sale", round, m_FiveLastCountedAt, lastThief);
                        m_ThiefFireSaleRound = lastThief;
                        m_FiveLastCounted = null;
                        LastEvent = "Thief's Max Ammo and Fire Sale (not from the cycle)";
                    }
                    return;
                }
                if (lastThief > 0 && powerup == "fire_sale" && m_ThiefFireSaleRound != lastThief
                    && m_SpecialMaxRound == lastThief && (now - m_ThiefMaxAt).TotalSeconds <= ThiefDropLifeSeconds)
                {
                    m_ThiefFireSaleRound = lastThief;
                    NoteThiefDrop("fire_sale", round, now, lastThief);
                    LastEvent = "Fire Sale from the thief (not from the cycle)";
                    return;
                }
            }

            // A Fire Sale before the box ever moved: only the strat tester mod
            // allows that; from then on Fire Sale isn't held back.
            if (powerup == "fire_sale" && !StratTester && box != null && !box.EverMoved && box.WatchedFromStart)
                StratTester = true;

            string notCycle = NotFromCycleByPlace(powerup, mapId, round, now);
            if (notCycle != null)
            {
                LastEvent = notCycle;
                return;
            }
            if (box != null) m_LastBox = box;
            int[] allowed = m_LastBox != null ? AllowedNow(m_LastBox) : Enumerable.Repeat(DropCycleTracker.Unknown, Cycle.Pool.Count).ToArray();

            // The special round's Max Ammo (dropped by the last enemy): the
            // first one during the special round or soon after it ends.
            if (powerup == "full_ammo" && mapId != "zombie_pentagon" && SpecialEnemy.TryGetValue(mapId ?? "", out string[] special))
            {
                int last = LastSpecialRound();
                if (last > 0 && last != m_SpecialMaxRound && (round == last || (round == last + 1 && (now - m_SpecialLastSeen).TotalSeconds <= SpecialMaxAfterSeconds)))
                {
                    m_SpecialMaxRound = last;
                    m_SpecialMaxes++;
                    LastEvent = "Max Ammo from the " + special[1] + " round (not from the cycle)";
                    return;
                }
            }

            if (mapId == CotdMapId && powerup == "full_ammo" && GeorgeMaxPossible(round))
            {
                int lastGeorge = Cycle.LastGeorgeRound;
                if (!(lastGeorge > 0 && Math.Abs(round - lastGeorge) < 4))
                {
                    ShockedMaxQuestions.Add(new ShockedMaxQuestion { Spawned = now, Round = round, Allowed = allowed, Reason = "picked up" });
                    LastEvent = "Max Ammo: George max or cycle max?";
                    return;
                }
            }

            // A Carpenter is only seen when its points come (up to 25 s after
            // it was picked up): its place among the drops just before isn't sure.
            Cycle.LastRecovery = null;
            Cycle.OnDropAt(powerup, allowed, round, now, out bool used, out _, powerup == "carpenter" ? DropCycleTracker.LateCarpenterSeconds : 0);
            // In the first 10 s of a new round it may be the last round's drop:
            // it doesn't use one of this round's drops.
            bool carriedOver = m_RoundResetAt != DateTime.MinValue && (now - m_RoundResetAt).TotalSeconds >= 0 && (now - m_RoundResetAt).TotalSeconds < DropCycleTracker.CarryOverSeconds;
            if (used && !carriedOver) m_DropsSinceReset++;
            if (Cycle.LastRecovery != null) LastEvent = Pretty(powerup) + ": " + Cycle.LastRecovery;
            if (powerup == "minigun") { m_LastCycleDeathMachine = now; m_ActiveDmIsCycle = true; }
            if (mapId == "zombie_pentagon" && (powerup == "fire_sale" || powerup == "full_ammo")) { m_FiveLastCounted = powerup; m_FiveLastCountedAt = now; }
            if (powerup == "carpenter") CarpenterListed = true;
            if (ShockedMaxQuestions.Count > 0) DropsWhileAsking.Add(Pretty(powerup));
            LastEvent = Pretty(powerup);
        }

        // Without the entity list (SpecialRoundSignals, the panel button).
        // Five: something only the thief does (took a weapon, dropped a
        // Bonfire Sale): this round is a thief round.
        public bool NoteThiefRound(int round)
        {
            if (round <= 0 || IsSpecialRound(round) || SpecialTooSoon(round)) return false;
            NoteSpecialRound(round, true);
            return true;
        }

        // Special rounds come at least 4 rounds apart (the game's 4 or 5), so
        // the tracker never records one by itself in the 3 rounds after the
        // last. (The player's - / + still can.)
        public bool SpecialTooSoon(int round)
        {
            int last = LastSpecialRound();
            return last > 0 && round > last && round <= last + 3;
        }

        // Five, a round over that the tracker took for a thief round by
        // itself, watched from its start: a thief round has no zombies, so
        // more than one kill means it wasn't one. It comes back off, and the
        // drops taken as his go back into the cycle in their place.
        public bool UndoThiefRound(int round)
        {
            if (!IsSpecialRound(round) || !m_AutoSpecialRounds.Contains(round)) return false;
            m_AutoSpecialRounds.Remove(round);
            m_SpecialEnemyRounds.Remove(round);
            m_NormalEnemyRounds.Add(round);
            m_SpecialLastSeen = DateTime.MinValue;
            if (m_SpecialMaxRound == round)
            {
                m_SpecialMaxRound = m_SpecialMaxRoundBefore;
                if (m_SpecialMaxes > 0) m_SpecialMaxes--;
            }
            if (m_ThiefFireSaleRound == round) m_ThiefFireSaleRound = -1;
            foreach (var d in m_ThiefDrops.Where(d => d.ThiefRound == round).OrderBy(d => d.At).ToList())
            {
                Cycle.OnDropAt(d.Powerup, d.Allowed, d.Round, d.At, out bool used, out _);
                if (used) m_DropsSinceReset++;
                m_ThiefDrops.Remove(d);
            }
            LastEvent = "Round " + round + " wasn't a thief round (more than one kill): taken back off";
            return true;
        }

        // A drop left out of the cycle as the thief's, kept in case his
        // round turns out not to be a thief round.
        private class ThiefDrop { public string Powerup; public int Round; public DateTime At; public int ThiefRound; public int[] Allowed; }
        private readonly List<ThiefDrop> m_ThiefDrops = new List<ThiefDrop>();
        private readonly HashSet<int> m_AutoSpecialRounds = new HashSet<int>();
        private int m_SpecialMaxRoundBefore = -1;

        private void NoteThiefDrop(string powerup, int round, DateTime at, int thiefRound)
        {
            int[] allowed = m_LastBox != null ? AllowedNow(m_LastBox) : Enumerable.Repeat(DropCycleTracker.Unknown, Cycle.Pool.Count).ToArray();
            m_ThiefDrops.Add(new ThiefDrop { Powerup = powerup, Round = round, At = at, ThiefRound = thiefRound, Allowed = allowed });
        }

        private void ClaimSpecialMax(int specialRound)
        {
            if (m_SpecialMaxRound != specialRound) { m_SpecialMaxRoundBefore = m_SpecialMaxRound; m_SpecialMaxes++; }
            m_SpecialMaxRound = specialRound;
        }

        // Five: a round over with at most one kill (the thief, or none if he
        // got away; a thief round has no zombies). Marked as a thief round
        // now that it's over, and its Max Ammo, if one was counted in the
        // cycle, comes back out.
        public bool NoteThiefRoundOver(int round)
        {
            if (round <= 0 || !PowerOn || IsSpecialRound(round) || SpecialTooSoon(round)) return false;
            NoteSpecialRound(round);
            var max = Cycle.History().LastOrDefault(h => h.Powerup == "full_ammo" && h.Round == round && h.Kind == "cycle");
            if (max != null && Cycle.RemoveAt(max.Index, out _))
            {
                ClaimSpecialMax(round);
            }
            LastEvent = "Round " + round + " was a thief round (one kill or none)";
            return true;
        }

        public bool HasSpecialRounds(string mapId) => SpecialEnemy.ContainsKey(mapId ?? "");
        public bool IsSpecialRound(int round) => m_SpecialEnemyRounds.Contains(round) && !m_NormalEnemyRounds.Contains(round);

        // auto: the tracker took it for one by itself (on Five it must then
        // pass the end-of-round kill check).
        public void NoteSpecialRound(int round, bool auto = false)
        {
            if (round <= 0) return;
            if (auto) m_AutoSpecialRounds.Add(round); else m_AutoSpecialRounds.Remove(round);
            m_SpecialLastSeen = DateTime.UtcNow;
            m_SpecialEnemyRounds.Add(round);
            m_NormalEnemyRounds.Remove(round);
        }

        // A special round put on a round just before the chalk moved on.
        public void MoveSpecialRound(int from, int to)
        {
            if (!m_SpecialEnemyRounds.Remove(from)) return;
            if (m_AutoSpecialRounds.Remove(from)) m_AutoSpecialRounds.Add(to);
            m_SpecialEnemyRounds.Add(to);
            m_NormalEnemyRounds.Remove(to);
            if (from > 0) m_NormalEnemyRounds.Add(from);
        }

        public void NoteNormalRound(int round)
        {
            if (round > 0 && !m_SpecialEnemyRounds.Contains(round)) m_NormalEnemyRounds.Add(round);
        }

        // - / + next to "Last <kind> round": the last special round was a round
        // earlier or later (e.g. it wasn't marked in time). With none marked
        // yet, - marks the round before this one.
        public bool ShiftLastSpecial(int delta, int currentRound)
        {
            if (currentRound <= 0 || delta == 0) return false;
            int last = LastSpecialRound();
            int target = last > 0 ? last + delta : (delta < 0 ? currentRound + delta + 1 : currentRound);
            if (target < 1 || target > currentRound || target == last) return false;
            int before = 0;
            foreach (int r in m_SpecialEnemyRounds)
                if (r != last && !m_NormalEnemyRounds.Contains(r) && r > before && r < (last > 0 ? last : int.MaxValue)) before = r;
            if (target <= before) return false;
            if (last > 0)
            {
                m_SpecialEnemyRounds.Remove(last);
                m_NormalEnemyRounds.Add(last);
            }
            m_SpecialEnemyRounds.Add(target);
            m_NormalEnemyRounds.Remove(target);
            if (target != currentRound) m_SpecialLastSeen = DateTime.MinValue;
            return true;
        }

        // The panel button: this round was (or wasn't) a special round.
        public void ToggleSpecialRound(int round)
        {
            if (round <= 0) return;
            if (IsSpecialRound(round))
            {
                m_SpecialEnemyRounds.Remove(round);
                m_NormalEnemyRounds.Add(round);
                m_SpecialLastSeen = DateTime.MinValue;
            }
            else NoteSpecialRound(round);
        }

        private void TrackSpecialEnemies(List<T5Entity> entities, T5NameCache names, string mapId, int round, DateTime now)
        {
            if (!SpecialEnemy.TryGetValue(mapId ?? "", out string[] special))
            {
                return;
            }

            foreach (var ent in entities)
            {
                if (ent.Hidden || ent.Number < MaxPlayers) continue; // not players
                string model = names.Model(ent.ModelIndex);
                // Living ones only: corpses have no health left. The actor
                // pointer alone let last round's zombie corpses count as
                // normal zombies in a dog round, and could miss the dogs.
                if (model.StartsWith(special[0]))
                {
                    if (ent.Health <= 0) continue;
                    m_SpecialLastSeen = now;
                    if (round > 0) m_SpecialEnemyRounds.Add(round);
                }
                else if (round > 0 && ent.ActorPointer != 0 && ent.Health > 0)
                {
                    m_NormalEnemyRounds.Add(round);
                }
            }
        }

        // Solo: Quick Revive bought at least once (level.solo_lives_given > 0;
        // its icon goes when it is used, the purchase still counts).
        private bool m_QuickReviveBought;
        public bool CarpenterListed { get; private set; }
        // Carpenters toggle (all maps): on, Carpenter is a normal cycle drop;
        // off, it is treated as never dropping (skipped every cycle) and one
        // that does drop is only added when the player clicks its icon.
        public bool PowerAtStart { get; private set; }   // power was on from the first round
        public bool StratTester { get; private set; }    // strat tester mod: Fire Sale before any box move

        // Double-click on a drop chip: the newest counted drop of that kind
        // was not from the cycle.
        public bool RemoveDrop(string powerup)
        {
            if (!Cycle.RemoveLast(powerup, out bool used)) return false;
            if (used && m_DropsSinceReset > 0) m_DropsSinceReset--;
            if (powerup == "carpenter") CarpenterListed = Cycle.HasCounted("carpenter");
            LastEvent = Pretty(powerup) + " removed (not from the cycle)";
            return true;
        }

        // Fixes from the drop history (right-click / double-click on an entry).
        public void RemoveHistory(int index)
        {
            if (!Cycle.RemoveAt(index, out bool used)) return;
            if (used && m_DropsSinceReset > 0) m_DropsSinceReset--;
            CarpenterListed = Cycle.HasCounted("carpenter");
            LastEvent = "drop removed from the history";
        }

        public void InsertHistory(int index, string powerup)
        {
            if (!Cycle.InsertBefore(index, powerup, out bool used)) return;
            if (used) m_DropsSinceReset++;
            if (powerup == "carpenter") CarpenterListed = true;
            LastEvent = Pretty(powerup) + " added to the history (missed)";
        }

        public void MarkGeorgeHistory(int index)
        {
            if (!Cycle.MarkGeorgeAt(index, out bool used))
            {
                LastEvent = "George max already marked within 3 rounds: nothing changed";
                return;
            }
            if (used && m_DropsSinceReset > 0) m_DropsSinceReset--;
            LastEvent = "George max marked from the history";
        }

        // Shocked-zombie Max Ammos waiting for the player's answer.
        // Reason: "from a shocked zombie". Spawned: when it dropped, so a "Cycle max" answer goes back to its
        // place in the order; Allowed: what could drop when it spawned.
        public class ShockedMaxQuestion { public DateTime Spawned; public int Round; public int[] Allowed; public string Reason; public string Powerup = "full_ammo"; public DateTime OtherTime; }
        public readonly List<ShockedMaxQuestion> ShockedMaxQuestions = new List<ShockedMaxQuestion>();
        // Call of the Dead: drops counted while a question is open, in order.
        // The icons wait for the answer; these are listed under them.
        public readonly List<string> DropsWhileAsking = new List<string>();

        // The player's answer for the oldest question.
        // Id of the question shown now (when its Max Ammo spawned), so an
        // answer sent from a linked partner's tracker can only answer the
        // question it was clicked for.
        public string CurrentQuestionId => ShockedMaxQuestions.Count == 0 ? "" : ShockedMaxQuestions[0].Spawned.Ticks.ToString();

        public void AnswerShockedMax(bool george)
        {
            if (ShockedMaxQuestions.Count == 0) return;
            var q = ShockedMaxQuestions[0];
            ShockedMaxQuestions.RemoveAt(0);
            if (ShockedMaxQuestions.Count == 0) DropsWhileAsking.Clear();
            if (q.Powerup == "carpenter_tele")
            {
                // First button: the teleporter's (not from the cycle).
                if (george) LastEvent = "Carpenter from the teleporter (not from the cycle)";
                else
                {
                    Cycle.OnDropAt("carpenter", q.Allowed, q.Round, q.Spawned, out bool usedCarp, out _);
                    if (usedCarp) m_DropsSinceReset++;
                    CarpenterListed = true;
                    LastEvent = "Carpenter counted as a cycle drop";
                }
                return;
            }
            if (q.Powerup == "minigun")
            {
                if (george)
                {
                    m_LastGeorgeDm = q.Spawned;
                    LastEvent = "George's Death Machine (not from the cycle)";
                    // George drops only one: any other Death Machine asked about
                    // from the same death is the cycle's.
                    var others = ShockedMaxQuestions.Where(o => o.Powerup == "minigun" && Math.Abs((o.Spawned - q.Spawned).TotalSeconds) <= GeorgeDropSeconds).ToList();
                    foreach (var o in others)
                    {
                        ShockedMaxQuestions.Remove(o);
                        Cycle.OnDropAt("minigun", o.Allowed, o.Round, o.Spawned, out bool usedOther, out _);
                        if (usedOther) m_DropsSinceReset++;
                    }
                    if (others.Count > 0) LastEvent = "George's Death Machine; the other one counted as a cycle drop";
                    if (ShockedMaxQuestions.Count == 0) DropsWhileAsking.Clear();
                }
                else
                {
                    Cycle.OnDropAt("minigun", q.Allowed, q.Round, q.Spawned, out bool usedDm, out _);
                    if (usedDm) m_DropsSinceReset++;
                    m_ActiveDmIsCycle = true;
                    LastEvent = "Death Machine (round " + q.Round + ") counted as a cycle drop";
                }
                return;
            }
            if (george)
            {
                Cycle.ConfirmGeorgeMax(q.Round);
                LastEvent = "George max (round " + q.Round + ")";
                // Other open questions within 3 rounds of it can't be George's.
                foreach (var other in ShockedMaxQuestions.Where(o => Math.Abs(o.Round - q.Round) < 4).ToList())
                {
                    ShockedMaxQuestions.Remove(other);
                    Cycle.OnDropAt("full_ammo", other.Allowed, other.Round, other.Spawned, out bool usedOther, out _);
                    if (usedOther) m_DropsSinceReset++;
                }
                if (ShockedMaxQuestions.Count == 0) DropsWhileAsking.Clear();
                return;
            }
            // Cycle max: into the cycle at its place in the order.
            Cycle.OnDropAt("full_ammo", q.Allowed, q.Round, q.Spawned, out bool used, out _);
            if (used) m_DropsSinceReset++;
            LastEvent = "Max Ammo (round " + q.Round + ") counted as a cycle drop";
        }

        // "George max" button: the player knows a Max Ammo was George's.
        public void MarkGeorgeMax(int round)
        {
            int r = Cycle.MarkGeorgeMax(round, out bool used);
            if (r < 0)
            {
                LastEvent = "George max already marked (round " + (-r) + "): nothing changed";
                return;
            }
            if (used && m_DropsSinceReset > 0) m_DropsSinceReset--;
            LastEvent = "George max marked" + (r > 0 ? " (round " + r + ")" : "");
        }  // a Carpenter drop was noticed
        public void NoteQuickRevive(bool icon) { if (icon) m_QuickReviveBought = true; }

        // A Death Machine was picked up (or marked): it can drop, whatever the
        // power or Quick Revive checks said.
        private bool m_DeathMachineSeen;
        public void NoteDeathMachine() { m_DeathMachineSeen = true; }

        // Players in the game, from their points (this version has no entities).
        public int PlayersInGame { get; set; }

        // From the HUD reader: whether someone has a perk icon now.
        public void NotePerk(bool perkIcon, int round)
        {
            if (perkIcon && !m_PerkSeen)
            {
                m_PerkSeen = true;
                // The round is only known if we saw it happen.
                if (m_PerkChecked || m_KnowsFromStart) m_PerkRoundPending = true;
            }
            m_PerkChecked = true;
        }

        // For the game history file: "Dog rounds: 6, 11, 15" (rounds the
        // special enemies were seen, which every player sees too), or null
        // on a map without special rounds.
        public string SpecialRoundsLine(string mapId)
        {
            if (!SpecialEnemy.TryGetValue(mapId ?? "", out string[] special)) return null;
            var rounds = m_SpecialEnemyRounds.Where(r => !m_NormalEnemyRounds.Contains(r)).OrderBy(r => r).ToList();
            string kind = char.ToUpper(special[1][0]) + special[1].Substring(1) + " rounds: ";
            return kind + (rounds.Count == 0 ? "none yet" : string.Join(", ", rounds));
        }

        public int LastSpecialRound()
        {
            int last = 0;
            foreach (int r in m_SpecialEnemyRounds)
            {
                if (!m_NormalEnemyRounds.Contains(r) && r > last) last = r;
            }
            return last;
        }

        // "Special rounds" line: what a player counting by hand would know.
        public class SpecialSection
        {
            public string Title = "";
            public string Count = ""; // shown on the title line, on the right
            public List<KeyValuePair<string, string>> Rows = new List<KeyValuePair<string, string>>();
            public string Note = "";
        }

        // The special-round section for the panel (same facts as SpecialSummary).
        public SpecialSection BuildSpecial(string mapId, int round)
        {
            var s = new SpecialSection();
            if (mapId == CotdMapId)
            {
                int count = Cycle.GeorgeMaxCount;
                int lastRound = Math.Max(0, Cycle.LastGeorgeRound);
                s.Title = "George";
                s.Rows.Add(new KeyValuePair<string, string>("Last George max", count == 0 ? "none" : lastRound > 0 ? "round " + lastRound : "unknown"));
                s.Rows.Add(new KeyValuePair<string, string>("Next George max", NextGeorgeMax(lastRound, round)));
                s.Count = count == 1 ? "1 GM" : count + " GM's"; // the whole game's count
                return s;
            }

            // Moon: no Astronaut section (removed on request).
            if (mapId == MoonMapId)
            {
                return null;
            }

            if (!SpecialEnemy.TryGetValue(mapId ?? "", out string[] special))
            {
                return null;
            }
            int last = LastSpecialRound();
            string kind = special[1];
            s.Title = char.ToUpper(kind[0]) + kind.Substring(1) + " rounds";
            s.Rows.Add(new KeyValuePair<string, string>("Last " + kind + " round", last > 0 ? "round " + last : m_KnowsFromStart ? "none" : "unknown"));
            s.Rows.Add(new KeyValuePair<string, string>("Next " + kind + " round", NextSpecial(kind, last, round)));
            s.Count = m_SpecialMaxes == 1 ? "1 max" : m_SpecialMaxes + " maxes"; // on the title line
            return s;
        }

        // Moon panel state.
        // Moon "Drops left" − / + buttons: a drop the player saw or heard but
        // can't mark (or one counted that wasn't from the cycle).
        public void AdjustDropsLeft(string mapId, int change) =>
            m_DropsSinceReset = Math.Max(0, Math.Min(DropLimit(mapId), m_DropsSinceReset - change));

        public int DropsLeft(string mapId) => Math.Max(0, DropLimit(mapId) - m_DropsSinceReset);
        public static int DropLimit(string mapId) => 4;

        public string SpecialSummary(string mapId, int round)
        {
            if (mapId == CotdMapId)
            {
                int count = Cycle.GeorgeMaxCount;
                int lastRound = Math.Max(0, Cycle.LastGeorgeRound);
                string text = "Special rounds (George)  ·  last: ";
                text += count == 0 ? "none" : lastRound > 0 ? "round " + lastRound : "unknown";
                text += "  ·  next: " + NextGeorgeMax(lastRound, round) + "  ·  maxes: " + count;
                int undecided = Cycle.UndecidedMaxes;
                if (undecided > 0) text += " (" + undecided + " not known yet)";
                return text;
            }

            if (mapId == MoonMapId)
            {
                return AstronautSummary(round);
            }

            if (!SpecialEnemy.TryGetValue(mapId ?? "", out string[] special))
            {
                return "";
            }

            int last = LastSpecialRound();
            return "Special rounds (" + special[1] + "s)  ·  last: " + (last > 0 ? "round " + last : m_KnowsFromStart ? "none" : "unknown")
                + "  ·  next: " + NextSpecial(special[1], last, round)
                + "  ·  maxes: " + m_SpecialMaxes;
        }

        // _zombiemode_ai_director.gsc director_max_ammo_watcher: George's Max
        // Ammo unlocks 1-3 rounds after power, then 4 or 5 rounds after the
        // round of his last one, and stays unlocked until it drops. Each
        // electrified kill while unlocked rolls 10%, +5% per miss, so it
        // always drops within 19 such kills (zombie_drop_max_ammo); it comes
        // later only if not enough electrified zombies die that round.
        private string NextGeorgeMax(int lastConfirmed, int round)
        {
            // director_max_ammo_watcher: the first one unlocks 1-3 rounds after
            // power, each later one 4 or 5 rounds after the last. Once
            // unlocked it stays unlocked until it drops, and every shocked
            // kill rolls for it (10%, +5% per miss), so from the last possible
            // unlock round on it is certain to come from shocked kills.
            if (lastConfirmed == 0 && !PowerOn) return "1, 2, 3+ rounds after power";
            var options = GeorgeUnlockRounds(lastConfirmed);
            if (options == null || options.Count == 0) return "unknown until the first one";

            if (round > 0 && round >= options[options.Count - 1]) return "guaranteed from shocked kills";
            if (round > 0 && round >= options[0]) return "possible this round";
            if (options.Count > 3) return "round " + options[0] + " to " + options[options.Count - 1] + "+";
            return "round " + string.Join(", ", options) + "+";
        }

        // When the round began (chalk changed) and how long its special-round
        // signals are waited for (BoxCyclePanel); someone holding a perk now.
        public DateTime RoundStartedAt { get; set; } = DateTime.MinValue;
        public double RoundDecideSeconds { get; set; } = 5;
        public bool AnyPerkNow { get; set; }
        public bool IsNormalRound(int round) => m_NormalEnemyRounds.Contains(round);
        private readonly Dictionary<string, string> m_LastNextText = new Dictionary<string, string>();

        // While a new round's signals are still awaited, the line stays as it
        // was (no "possible this round" flash before it turns out normal).
        private string NextSpecial(string kind, int last, int round)
        {
            string text = NextSpecialText(kind, last, round);
            bool undecided = round > 0 && !m_NormalEnemyRounds.Contains(round) && !IsSpecialRound(round)
                && (DateTime.UtcNow - RoundStartedAt).TotalSeconds < RoundDecideSeconds;
            if (undecided && m_LastNextText.TryGetValue(kind, out string before)) return before;
            m_LastNextText[kind] = text;
            return text;
        }

        private string NextSpecialText(string kind, int last, int round)
        {
            if (round > 0 && last == round && !m_NormalEnemyRounds.Contains(round) && (DateTime.UtcNow - m_SpecialLastSeen).TotalSeconds < SpecialAfterSeconds)
            {
                return "now";
            }

            var options = new List<int>();
            string note = "";
            if (last > 0)
            {
                options.Add(last + 4); options.Add(last + 5);
            }
            else if (kind == "dog")
            {
                if (!m_KnowsFromStart) return "unknown until the first one";
                options.Add(5); options.Add(6); options.Add(7);
            }
            else
            {
                // First monkey / thief round: the rule until it is met, then
                // the rounds (monkeys: counted from power and the first perk).
                if (kind == "monkey")
                {
                    if (!PowerOn || !m_PerkSeen) return "1-3 rounds after power is on and perk is purchased";
                    if (m_PowerRound == 0 || m_PerkRound == 0) return "unknown until the first one";
                    int from = Math.Max(m_PowerRound, m_PerkRound);
                    options.Add(from + 1); options.Add(from + 2); options.Add(from + 3);
                }
                else
                {
                    if (!PowerOn) return "1-3 rounds after power";
                    if (m_PowerRound == 0) return "unknown until the first one";
                    options.Add(m_PowerRound + 1); options.Add(m_PowerRound + 2); options.Add(m_PowerRound + 3);
                }
            }

            // Rounds already played without one are out.
            if (round > 0)
            {
                int floor = m_NormalEnemyRounds.Contains(round) ? round + 1 : round;
                options.RemoveAll(o => o < floor);
                // Monkeys only come when someone has a perk at the round's
                // start (monkey_player_has_perk); without one the round is put
                // off by one, again and again: the next round then, perks allowing.
                if (options.Count == 0 && kind == "monkey") options.Add(floor);
                if (options.Count == 0) return "unknown";
            }

            // Special rounds come on one of a fixed set of rounds (4 or 5
            // after the last one), so no "+": once the earlier ones have
            // passed as normal rounds, the last one is certain.
            if (round > 0)
            {
                bool roundIsNormal = m_NormalEnemyRounds.Contains(round);
                if (roundIsNormal && options.Count == 1 && options[0] == round + 1)
                    return kind == "monkey" && !AnyPerkNow ? "possible next round (someone needs a perk)" : "guaranteed next round" + note;
                if (options[0] == round + 1) return "possible next round" + note;
                if (options[0] == round) return "possible this round" + note;
            }
            return "round " + string.Join(", ", options) + note;
        }

        // Electrified zombies, and how many died (George's Max Ammo rolls on
        // each). The flag is cleared on death (actor_killed_override), or by
        // a Human Gun hit, which leaves the zombie alive and does not roll.
        private void TrackAstronaut(List<T5Entity> entities, T5NameCache names, int round)
        {
            bool alive = entities.Any(e => e.ActorPointer != 0 && !e.Hidden && names.Model(e.ModelIndex) == AstronautModel);
            if (alive && round > 0) m_AstroLastRound = round;
            if (m_AstroAlive && !alive && round > 0) m_AstroDiedRound = round;
            m_AstroAlive = alive;
        }

        private string AstronautSummary(int round)
        {
            string last = m_AstroLastRound > 0 ? "round " + m_AstroLastRound : m_KnowsFromStart ? "none" : "unknown";
            string next;
            if (m_AstroAlive) next = "now";
            else if (m_AstroDiedRound > 0)
            {
                int a = m_AstroDiedRound + 1, b = m_AstroDiedRound + 2;
                next = round >= b ? "possible this round" : round == a ? "possible this round, or round " + b + "+" : "round " + a + ", " + b + "+";
            }
            else if (m_KnowsFromStart) next = "round 1, 2, 3+ (on the Moon only)";
            else next = "unknown until the first one";
            return "Astronaut  ·  last: " + last + "  ·  next: " + next + "  ·  spawns after 25-75% of the round's zombies";
        }

        // Player entities are numbers 0-3 (clients), with no AI actor.
        // A teleport, seen from a player's position jumping or (Moon) the fog
        // switching between No Man's Land and the Moon. Both can see the same
        // one: a second within a few seconds is the same teleport.
        private const double SameTeleportSeconds = 5.0;

        public void NoteTeleport(string mapId, DateTime now)
        {
            bool same = (now - m_LastTeleport).TotalSeconds < SameTeleportSeconds;
            m_LastTeleport = now;
            if (same || mapId != MoonMapId) return;
            // The game starts on No Man's Land: the first trip to the Moon
            // doesn't reset the drop limit (watched from the start only; joined
            // later, there's no telling which trip is the first).
            if (m_KnowsFromStart && !m_MoonFirstTripDone)
            {
                m_MoonFirstTripDone = true;
                return;
            }
            m_DropsSinceReset = 0;      // the round loop restarts: 4 more drops
            m_RoundResetAt = DateTime.MinValue;
            Cycle.OnDropCountReset(newRound: false);
            TeleportedThisRound = true;
        }

        private bool TrackTeleports(List<T5Entity> entities, DateTime now)
        {
            bool teleported = false;
            foreach (var e in entities)
            {
                // Entities 0-3 are always the players (MAX_CLIENTS = 4). Their
                // actor field isn't always 0, so go by the number alone.
                if (e.Number >= MaxPlayers) continue;
                if (m_Players.TryGetValue(e.Number, out T5Entity before)
                    && Dist(before.X, before.Y, before.Z, e.X, e.Y, e.Z) > TeleportJump)
                {
                    teleported = true;
                }
                m_Players[e.Number] = e;
            }
            return teleported;
        }


        private void TrackQeds(List<T5Entity> entities, T5NameCache names, DateTime now)
        {
            var live = new HashSet<int>();
            foreach (var e in entities)
            {
                if (names.Model(e.ModelIndex).IndexOf("quantum", StringComparison.OrdinalIgnoreCase) < 0) continue;
                live.Add(e.Number);
                m_QedLive[e.Number] = e;
            }
            foreach (int number in m_QedLive.Keys.Where(k => !live.Contains(k)).ToList())
            {
                var q = m_QedLive[number];
                m_QedBursts.Add(Tuple.Create(q.X, q.Y, q.Z, now));
                m_QedLive.Remove(number);
            }
            m_QedBursts.RemoveAll(q => (now - q.Item4).TotalSeconds > 10);
        }

        private void TrackElectrified(List<T5Entity> entities, T5NameCache names, DateTime now, int round)
        {
            var live = new Dictionary<int, T5Entity>();
            foreach (var ent in entities)
            {
                if (ent.Number < MaxPlayers) continue; // never a player
                live[ent.Number] = ent;
                // Shocked: the electric hum George's shock starts
                // (zombie_set_electric_buff: playloopsound
                // "zmb_electric_zombie_loop", sound 202). The shock test showed
                // every shocked zombie gets it at the moment of the shock,
                // while the client-flag bit only showed on about 1 in 10, so
                // the hum is the signal; the flag bit still counts too.
                int flags = ent.ClientFlags;
                // Backup for a zombie shocked and killed between two scans
                // (the hum never seen): its flags read exactly 4. Nuke kills
                // (health -666) carry bit 4 among other bits (12), so they
                // don't match.
                bool flagOnly = (flags & 0xFFFF) == ElectrifiedBit;
                if (ent.LoopSound != ShockLoopSound && !flagOnly) continue;

                if (!m_Electrified.TryGetValue(ent.Number, out Electrified z) || z.Done)
                {
                    // A zombie (not George, not a perk machine or other prop
                    // whose field happens to have this bit), seen shocked
                    // while alive. Flung bodies show the bit too once they're
                    // dead, but those were never George's shocked zombies.
                    string body = names.Model(ent.ModelIndex);
                    if (!body.StartsWith("c_zom_") || body.Contains("george")) continue;
                    // Dead already: only the flag backup (killed the moment it
                    // was shocked); a body still humming is one we saw alive.
                    if (ent.Health <= 0 && !flagOnly) continue;
                    z = new Electrified();
                    m_Electrified[ent.Number] = z;
                    ShockLog?.Invoke("SHOCK-ON ent=" + ent.Number + " health=" + ent.Health + " loop=" + ent.LoopSound + " flags=" + flags + " model=" + body);
                }
                z.X = ent.X; z.Y = ent.Y; z.Z = ent.Z;
                z.LastSeen = now;
                if ((flags & FlungBit) != 0 && !z.Flung)
                {
                    z.Flung = true;
                    ShockLog?.Invoke("SHOCK-FLUNG ent=" + ent.Number);
                }
                z.ClearedAt = null;
            }

            foreach (var kv in m_Electrified)
            {
                var z = kv.Value;
                if (z.Done) continue;

                bool present = live.TryGetValue(kv.Key, out T5Entity e);
                bool stillShocked = z.LastSeen == now;
                if (present && stillShocked) continue; // still shocked

                // The Human Gun turns the zombie into a human (a human body
                // model): no death, no roll.
                string model = present ? names.Model(e.ModelIndex) : "";
                if (present && (model.Contains("ciaagent") || model.Contains("head_human")))
                {
                    z.Done = true;
                    ShockLog?.Invoke("SHOCK-HUMANGUN ent=" + kv.Key);
                    continue;
                }

                // The flag is cleared when it dies (zombie_clear_electric_buff,
                // its actor_killed_override), or it's gone: a shocked kill.
                z.Done = true;
                // The Wunderwaffe kills with DoDamage(health + 666), leaving
                // exactly -666 (tesla_damage in _zombiemode_weap_tesla.gsc),
                // and its kills never give cycle drops (zombie_death_animscript
                // returns before zombie_death_points for enemy_killed_by_tesla).
                // A Nuke kills the same way but its kills can drop, so not
                // while a Nuke is still killing zombies.
                if (present && e.Health == -666 && now >= m_NukeKillsUntil) z.Wunderwaffe = true;
                if (round > 0)
                {
                    m_ShockKills.TryGetValue(round, out int n);
                    m_ShockKills[round] = n + 1;
                    // No player near where it died: a George max from it
                    // could have gone unseen, so the 19-kill rule is off
                    // from this round on (until a George max resets it).
                    if (!PlayerWithin(z.X, z.Y, z.Z, ShockKillSeenDistance)) m_UnseenKillRounds.Add(round);
                }
                ShockLog?.Invoke("SHOCK-KILL ent=" + kv.Key + " round=" + round + " health=" + (present ? e.Health.ToString() : "gone")
                    + (PlayerWithin(z.X, z.Y, z.Z, ShockKillSeenDistance) ? "" : " unseen"));
            }

            foreach (int key in m_Electrified.Where(kv => kv.Value.Done && (now - kv.Value.LastSeen).TotalSeconds > 5).Select(kv => kv.Key).ToList())
            {
                m_Electrified.Remove(key);
            }
        }

        // George's Max Ammo: rolls 10%, +5% per miss, on each electrified kill
        // while unlocked, so the 19th such kill always drops it.
        private const int GeorgeCertainKills = 19;
        // Debug: shocked-zombie events for the entity log.
        public static Action<string> ShockLog;
        private readonly Dictionary<int, int> m_ShockKills = new Dictionary<int, int>();

        private int ShockKillsSince(int fromRound) => m_ShockKills.Where(kv => kv.Key >= fromRound).Sum(kv => kv.Value);

        // Rounds with a shocked kill no player was near. Any such kill since
        // George's max could unlock turns the 19-kill rule off: his max may
        // have dropped there unseen, and then the count proves nothing.
        private readonly HashSet<int> m_UnseenKillRounds = new HashSet<int>();
        // How near a player must be to a shocked kill for it to count as seen.
        private const float ShockKillSeenDistance = 1000f;
        private bool KillRuleUsable(int fromRound) => !m_UnseenKillRounds.Any(r => r >= fromRound);

        // Rounds George's Max Ammo can unlock on, from the rules; null if not known.
        private List<int> GeorgeUnlockRounds(int lastConfirmed)
        {
            if (lastConfirmed > 0) return new List<int> { lastConfirmed + 4, lastConfirmed + 5 };
            if (!PowerOn || m_PowerRound == 0) return null;
            int high = Math.Max(m_PowerRound, m_PowerRoundHigh);
            var rounds = new List<int>();
            for (int r = m_PowerRound + 1; r <= high + 3; r++) rounds.Add(r);
            return rounds;
        }

        // Unlock rounds still possible: one is ruled out once 19 electrified
        // kills since it came with no Max Ammo that could be George's.
        private List<int> GeorgeUnlockRoundsLeft(int lastConfirmed, out bool shockedMaxOpen, int leaveOut = 0)
        {
            shockedMaxOpen = false;
            var rounds = GeorgeUnlockRounds(lastConfirmed);
            if (rounds == null) return null;

            int earliest = rounds[0];
            shockedMaxOpen = Cycle.UncertainMaxRounds.Any(r => r >= earliest) || Cycle.UnknowableMaxRounds.Any(r => r >= earliest);
            if (shockedMaxOpen || !KillRuleUsable(earliest)) return rounds;
            return rounds.Where(u => ShockKillsSince(u) - leaveOut < GeorgeCertainKills).ToList();
        }

        private int LastGeorgeRound()
        {
            return Math.Max(0, Cycle.LastGeorgeRound);
        }

        // A shocked-zombie Max Ammo on this round cannot be George's: before power, or
        // before any round his max can unlock on (by the rules and the 19-kill
        // limit), with no undecided shocked-zombie Max Ammo that could change that.
        private bool GeorgeMaxImpossible(int round)
        {
            if (!PowerOn) return true;
            if (round <= 0) return false;
            // Leave out the kill that dropped it: on the 19th, it is George's.
            var left = GeorgeUnlockRoundsLeft(LastGeorgeRound(), out bool shockedMaxOpen, leaveOut: 1);
            if (left == null || shockedMaxOpen || left.Count == 0) return false;
            return left[0] > round;
        }

        // An undecided shocked-zombie Max Ammo: if it had been the cycle's, George's max
        // would still be waiting and 19 shocked kills since it unlocked would
        // have forced it. When that many have died with no other shocked-zombie Max
        // Ammo, it can only have been George's. Returns true if it decided one.
        private bool DecideShockedMaxByKills()
        {
            var unlock = GeorgeUnlockRounds(LastGeorgeRound());
            if (unlock == null) return false;
            // Every undecided shocked-zombie Max Ammo (still open, or one the cycle can
            // never settle) since the earliest unlock round. Exactly one, or
            // the kills can't say which.
            var candidates = Cycle.UncertainMaxRounds.Where(r => r >= unlock[0])
                .Concat(Cycle.UnknowableMaxRounds.Where(r => r >= unlock[0])).ToList();
            if (candidates.Count != 1 || Cycle.UncertainMaxRounds.Any(r => r < unlock[0])) return false;
            int round = candidates[0];
            if (!KillRuleUsable(unlock[0])) return false;
            if (!unlock.All(u => ShockKillsSince(u) >= GeorgeCertainKills)) return false;

            if (Cycle.DecideMaybe(round, george: true))
            {
                LastEvent = "the shocked-zombie Max Ammo on round " + round + " was George's (19 shocked kills since with no other)";
                return true;
            }
            return false;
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
                case "carpenter_tele": return "Carpenter";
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

        public static DependencyProperty ShowDropCycleProperty = DependencyProperty.Register("ShowDropCycle", typeof(bool), typeof(MainWindow), new PropertyMetadata(true, SaveApplicationConfig));
        public static DependencyProperty DropCycleStatusProperty = DependencyProperty.Register("DropCycleStatus", typeof(string), typeof(MainWindow), new PropertyMetadata("waiting for Black Ops 1"));
        public static DependencyProperty DropCycleEntriesProperty = DependencyProperty.Register("DropCycleEntries", typeof(ObservableCollection<CycleEntry>), typeof(MainWindow), new PropertyMetadata(new ObservableCollection<CycleEntry>()));
        public static DependencyProperty DropCycleLastProperty = DependencyProperty.Register("DropCycleLast", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
        public static DependencyProperty ShowMoonProperty = DependencyProperty.Register("ShowMoon", typeof(bool), typeof(MainWindow), new PropertyMetadata(false));
        public static DependencyProperty MoonTeleportedProperty = DependencyProperty.Register("MoonTeleported", typeof(bool), typeof(MainWindow), new PropertyMetadata(false));
        public static DependencyProperty MoonDropsProperty = DependencyProperty.Register("MoonDrops", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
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
        private List<CycleEntry> m_FrozenDropEntries;
        private string m_FrozenDropTitle, m_FrozenDropStatus;

        private void ToggleShowDropCycle(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) ShowDropCycle = menuItem.IsChecked;
        }

        // Clicking a drop chip: "I saw this drop, too far away to count".
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDoubleClickTime();
        private System.Windows.Threading.DispatcherTimer m_ChipClickTimer;

        // Click: a drop nobody was near (waits out the double-click time).
        // Double-click: the newest counted drop of that kind was not from the cycle.
        private void DropChipClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!(sender is FrameworkElement el && el.DataContext is CycleEntry chip && chip.Clickable && chip.Key != null)) return;
            e.Handled = true; // not a window drag
            string key = chip.Key;
            m_ChipClickTimer?.Stop();
            m_ChipClickTimer = null;
            if (e.ClickCount >= 2)
            {
                RemoveDropClicked(key);
                return;
            }
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(GetDoubleClickTime()) };
            t.Tick += (s, a) => { t.Stop(); if (m_ChipClickTimer == t) { m_ChipClickTimer = null; MarkDropSeen(key); } };
            m_ChipClickTimer = t;
            t.Start();
        }

        private void RemoveDropClicked(string powerup)
        {
            if (IsShowingHostData) { SendToHost("DO dropremove " + powerup); return; }
            // Not on the UI thread: the scan thread can hold this lock while it waits for the UI.
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                if (!m_Drops.RemoveDrop(powerup)) return;
                m_DropCycleShown = null;
                m_SpecialShown = null;
                PublishDropCycle(m_CycleMapId);
            } });
        }

        // "Special round" on the special rounds panel: marks this round as a
        // special round (dogs, monkeys, thief), or unmarks it.
        private void SpecialRoundClick(object sender, RoutedEventArgs e) => ToggleSpecialRound();

        private void ToggleSpecialRound()
        {
            if (IsShowingHostData) { SendToHost("DO special"); return; }
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                m_Drops.ToggleSpecialRound(m_Round);
                m_SpecialShown = null;
                PublishDropCycle(m_CycleMapId);
            } });
        }

        // - / + on a row: "Last George max" moves the last George max a round,
        // "Last <kind> round" moves the last special round.
        private void GeorgeRoundMinusClick(object sender, RoutedEventArgs e) => RowShift(sender, -1);
        private void GeorgeRoundPlusClick(object sender, RoutedEventArgs e) => RowShift(sender, +1);

        private void RowShift(object sender, int delta)
        {
            string label = (sender as FrameworkElement)?.DataContext is StatRow row ? row.Label ?? "" : "";
            if (label.StartsWith("Last George")) ShiftGeorgeRound(delta);
            else if (label.StartsWith("Last ")) ShiftSpecialRound(delta);
        }

        private void ShiftSpecialRound(int delta)
        {
            if (IsShowingHostData) { SendToHost("DO specialshift " + delta); return; }
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                if (!m_Drops.ShiftLastSpecial(delta, m_Round)) return;
                m_SpecialShown = null;
                PublishDropCycle(m_CycleMapId);
            } });
        }

        private void ShiftGeorgeRound(int delta)
        {
            if (IsShowingHostData) { SendToHost("DO george " + delta); return; }
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                // No George max yet: either button marks one on this round
                // (taking this round's Max Ammo out of the cycle); then - / +
                // move it.
                if (m_Drops.Cycle.GeorgeMaxCount == 0) { if (m_Round <= 0) return; m_Drops.MarkGeorgeMax(m_Round); }
                else if (!m_Drops.Cycle.ShiftLastGeorge(delta)) return;
                m_DropCycleShown = null;
                m_SpecialShown = null;
                PublishDropCycle(m_CycleMapId);
            } });
        }

        private void DropsLeftMinusClick(object sender, RoutedEventArgs e) => AdjustDropsLeft(-1);
        private void DropsLeftPlusClick(object sender, RoutedEventArgs e) => AdjustDropsLeft(+1);

        private void AdjustDropsLeft(int change)
        {
            if (IsShowingHostData) { SendToHost("DO dropsleft " + change); return; }
            // Not on the UI thread: the scan thread can hold this lock while it waits for the UI.
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                m_Drops.AdjustDropsLeft(m_CycleMapId, change);
                m_DropCycleShown = null;
                m_MoonShown = null;
                PublishDropCycle(m_CycleMapId);
            } });
        }

        public static DependencyProperty DropsWhileAskingProperty = DependencyProperty.Register("DropsWhileAsking", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
        public static DependencyProperty ShockedMaxQuestionProperty = DependencyProperty.Register("ShockedMaxQuestion", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
        public static DependencyProperty QuestionGeorgeTextProperty = DependencyProperty.Register("QuestionGeorgeText", typeof(string), typeof(MainWindow), new PropertyMetadata("George max"));
        public static DependencyProperty QuestionCycleTextProperty = DependencyProperty.Register("QuestionCycleText", typeof(string), typeof(MainWindow), new PropertyMetadata("Cycle max"));
        public static DependencyProperty QuestionHintTextProperty = DependencyProperty.Register("QuestionHintText", typeof(string), typeof(MainWindow), new PropertyMetadata("Was it George's?"));
        private static string QuestionHint(string kind) => kind == "carpenter_tele" ? "" : "Was it George's?";

        // The two answers, by what the question is about.
        private static void QuestionButtonTexts(string kind, out string first, out string second)
        {
            switch (kind)
            {
                case "minigun": first = "George's"; second = "Cycle drop"; break;
                case "carpenter_tele": first = "Teleporter"; second = "Cycle drop"; break;
                default: first = "George max"; second = "Cycle max"; break;
            }
        }

        private void SetQuestionButtons(string kind)
        {
            QuestionButtonTexts(kind, out string g, out string c);
            m_QuestionKind = kind;
            Dispatcher.BeginInvoke(new Action(() => { SetValue(QuestionGeorgeTextProperty, g); SetValue(QuestionCycleTextProperty, c); SetValue(QuestionHintTextProperty, QuestionHint(kind)); }));
        }
        private string m_QuestionKind = "full_ammo";

        // Answer to "George max or cycle max?" for a shocked-zombie Max Ammo.
        private void ShockedMaxGeorgeClick(object sender, RoutedEventArgs e) => AnswerShockedMax(true);
        private void ShockedMaxCycleClick(object sender, RoutedEventArgs e) => AnswerShockedMax(false);

        // From a linked partner: answer only if it's still the same question.
        private void AnswerShockedMaxFromPartner(bool george, string questionId)
        {
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                if (string.IsNullOrEmpty(questionId) || m_Drops.CurrentQuestionId != questionId) return;
                m_Drops.AnswerShockedMax(george);
                m_DropCycleShown = null;
                m_SpecialShown = null;
                PublishDropCycle(m_CycleMapId);
            } });
        }

        private string m_PartnerQuestionId = "";
        // Link: the host's powerup list (comma-separated), so a partner's
        // history menu offers the host's drops; and whether its - / + shows.
        private volatile string m_LinkPool = "";
        private volatile bool m_LinkGeorgeAdjust;
        private volatile string m_ShownQuestionId = "";

        private void AnswerShockedMax(bool george)
        {
            // Showing a linked host's tracker: the answer goes to the host,
            // whose tracker applies it and sends the update to everyone.
            if (IsShowingHostData)
            {
                SendAnswerToHost(george, m_PartnerQuestionId);
                return;
            }
            // Not on the UI thread: the scan thread can hold this lock while it waits for the UI.
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                m_Drops.AnswerShockedMax(george);
                m_DropCycleShown = null;
                m_SpecialShown = null;
                PublishDropCycle(m_CycleMapId);
            } });
        }


        private void MarkDropSeen(string powerup)
        {
            if (IsShowingHostData) { SendToHost("DO dropseen " + powerup); return; }
            // Not on the UI thread: the scan thread can hold this lock while it waits for the UI.
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                // This version sees drops only when picked up: a Max Ammo you mark
                // is handled like one picked up (special round's, or the George
                // question on Call of the Dead).
                if (powerup == "full_ammo" || (powerup == "minigun" && m_CycleMapId == "zombie_coast")) m_Drops.OnPickup(powerup, m_CycleMapId, m_Round, m_BoxCycle);
                else m_Drops.MarkSeen(powerup);
                m_DropCycleShown = null;
                m_SpecialShown = null;
                PublishDropCycle(m_CycleMapId);
            } });
        }

        private void UndoLastDropClick(object sender, RoutedEventArgs e)
        {
            // Not on the UI thread: the scan thread can hold this lock while it waits for the UI.
            System.Threading.Tasks.Task.Run(() => { lock (m_DropsLock) {
                string last = m_Drops.Cycle.LastDrop;
                if (m_Drops.Cycle.Undo())
                {
                    DropCycleLast = "undid " + DropWatcher.Pretty(last);
                    m_DropCycleShown = null;
                    PublishDropCycle(m_CycleMapId);
                }
            } });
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

        private void NoteQuickRevive(bool icon)
        {
            lock (m_DropsLock)
            {
                m_Drops.NoteQuickRevive(icon);
            }
        }

        private void NotePerkIcon(bool perkIcon, int round)
        {
            lock (m_DropsLock)
            {
                m_Drops.NotePerk(perkIcon, round);
            }
        }

        private void ResetDropCycle(string mapId, bool fromStartOfGame)
        {
            lock (m_DropsLock)
            {
                m_Drops.Reset(mapId, fromStartOfGame);
                m_DropCycleShown = null;
                StartHistoryFile(mapId);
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
            var allowedNow = m_Drops.AllowedNow(m_BoxCycle);
            m_LinkPool = string.Join(",", m_Drops.Cycle.Pool);
            var view = m_Drops.Cycle.View(allowedNow, out string newCycle);
            string status = newCycle == "YES" ? "next drop starts a new cycle"
                : newCycle == "CARP_OR_NEW" ? "next drop is a Carpenter or starts a new cycle"
                : newCycle == "MAYBE" ? "next drop may start a new cycle"
                : "next drop is from this cycle";

            var entries = new List<CycleEntry>();
            foreach (var kv in view)
            {
                // Carpenter: red once one has dropped this cycle; until then
                // faded green, as it may or may not come (the game skips it
                // with fewer than 5 windows torn down).
                if (kv.Key == "carpenter")
                {
                    var carp = DropChip("carpenter", kv.Value == DropCycleTracker.DropState.Used ? "used" : "next");
                    if (kv.Value != DropCycleTracker.DropState.Used) carp.Opacity = 0.5;
                    entries.Add(carp);
                    continue;
                }
                // Orange whenever it's active (a Death Machine held, a Fire
                // Sale on), whatever the cycle says; otherwise its cycle colour.
                bool active = (kv.Key == "minigun" && m_Drops.DeathMachineHeld)
                    || (kv.Key == "fire_sale" && (m_BoxCycle.FireSale || m_DropHud.FireSaleOn));
                if (active) { entries.Add(DropChip(kv.Key, "later")); continue; }
                // Death Machine before it can drop (power, or Quick Revive in
                // solo) and Fire Sale before the box has moved: greyed out.
                int idx = m_Drops.Cycle.IndexOf(kv.Key);
                if ((kv.Key == "minigun" || kv.Key == "fire_sale") && idx >= 0 && idx < allowedNow.Length
                    && allowedNow[idx] != DropCycleTracker.Allowed && kv.Value != DropCycleTracker.DropState.Used)
                {
                    entries.Add(DropChip(kv.Key, "notyet"));
                    continue;
                }
                entries.Add(DropChip(kv.Key, kv.Value == DropCycleTracker.DropState.Used ? "used" : "next"));
            }

            // Fixed order: Max Ammo, Insta-Kill, Nuke, Double Points, Death
            // Machine, Fire Sale, Carpenter (anything else after).
            string[] order = { "full_ammo", "insta_kill", "nuke", "double_points", "minigun", "fire_sale", "carpenter" };
            entries = entries.OrderBy(e => { int o = Array.IndexOf(order, e.Key); return o < 0 ? order.Length : o; }).ToList();

            string last = m_Drops.LastEvent.Length > 0 ? "Last: " + m_Drops.LastEvent : "";
            string dropTitle = newCycle == "YES" ? "Next drop: new cycle" : newCycle == "CARP_OR_NEW" ? "Next drop: Carpenter or new cycle" : newCycle == "MAYBE" ? "Next drop: may start a new cycle" : "Next drop: this cycle";
            int seen = m_Drops.Cycle.DropsSeen;
            string dropCount = seen == 1 ? "1 drop seen" : seen + " drops seen";

            // These change every second or so (timers): always refresh them.
            PublishSpecial(mapId);
            PublishMoon(mapId);

            // Special rounds and their Max Ammos (George's on Call of the Dead
            // only once the drops have proven them, never guessed).
            string george = m_Drops.SpecialSummary(mapId, m_Round);

            bool moon = mapId == "zombie_moon";
            bool teleported = moon && m_Drops.TeleportedThisRound;
            string moonDrops = moon ? m_Drops.MoonDropsText(mapId) : "";

            var questions = m_Drops.ShockedMaxQuestions;
            string questionId = m_Drops.CurrentQuestionId;
            // Call of the Dead: while a George max question is open the icons
            // and title stay as they were; drops since are listed under them
            // in grey, and everything updates once it's answered.
            string whileAsking = "";
            if (questions.Count > 0 && m_FrozenDropEntries != null)
            {
                entries = m_FrozenDropEntries;
                dropTitle = m_FrozenDropTitle;
                status = m_FrozenDropStatus;
                if (m_Drops.DropsWhileAsking.Count > 0)
                    whileAsking = "Since then: " + string.Join(", ", m_Drops.DropsWhileAsking);
            }
            else if (questions.Count == 0)
            {
                m_FrozenDropEntries = entries;
                m_FrozenDropTitle = dropTitle;
                m_FrozenDropStatus = status;
            }
            string qkind = questions.Count > 0 ? questions[0].Powerup : "full_ammo";
            string question = questions.Count == 0 ? ""
                : DropWatcher.Pretty(qkind) + " " + questions[0].Reason + " (round " + questions[0].Round + ")" + (questions.Count > 1 ? " · " + (questions.Count - 1) + " more after this" : "");
            SetQuestionButtons(qkind);

            string signature = status + "|" + last + "|" + dropCount + "|" + george + "|" + question + "|" + whileAsking + "|" + dropTitle + "|" + moon + teleported + moonDrops + "|" + string.Join(",", entries.Select(e => e.Name + ":" + StateCode(e)));
            if (signature == m_DropCycleShown)
            {
                return;
            }
            m_DropCycleShown = signature;

            DropCycleStatus = status;
            DropCycleLast = last;
            SetOnUi(DropTitleProperty, dropTitle);
            SetOnUi(DropCountProperty, dropCount);
            DropCycleGeorge = george;
            Dispatcher.Invoke(() =>
            {
                SetValue(ShockedMaxQuestionProperty, question);
                m_ShownQuestionId = questionId;
                SetValue(DropsWhileAskingProperty, whileAsking);
                SetValue(ShowMoonProperty, moon);
                SetValue(MoonTeleportedProperty, teleported);
                SetValue(MoonDropsProperty, moonDrops);
            });
            DropCycleEntries = new ObservableCollection<CycleEntry>(LayoutDropChips(entries));
            PublishDropHistory();
        }

        private static string StateCode(CycleEntry e) => e.Kind;

        // The drop chips on one line: Carpenter only once one has dropped this
        // cycle, as a small icon at the end; the others share the line,
        // larger with fewer of them.
        // ChipExtra: padding, border and gap around an icon; a few pixels
        // spare for layout rounding.
        private const double DropLineWidth = 384 - 6, ChipExtra = 20, SmallCarpenter = 26;
        private static string DropPowerupOf(string pretty)
        {
            foreach (var p in new[] { "full_ammo", "insta_kill", "double_points", "nuke", "carpenter", "fire_sale", "minigun" })
                if (DropWatcher.Pretty(p) == pretty) return p;
            return null;
        }

        public static List<CycleEntry> LayoutDropChips(IEnumerable<CycleEntry> chips)
        {
            var list = chips.ToList();
            var carp = list.FirstOrDefault(c => c.Key == "carpenter" || c.Name == "Carpenter");
            list.RemoveAll(c => c.Key == "carpenter" || c.Name == "Carpenter");
            bool showCarp = carp != null && carp.Kind == "used";
            int n = Math.Max(1, list.Count);
            double room = DropLineWidth - (showCarp ? SmallCarpenter + ChipExtra : 0) - 2;
            double size = Math.Max(28, Math.Min(46, Math.Floor(room / n) - ChipExtra));
            foreach (var c in list) { c.IconSize = size; c.ChipFontSize = Math.Min(18, 14 * size / 28); }
            if (showCarp)
            {
                carp.IconSize = SmallCarpenter;
                carp.ChipFontSize = 11;
                carp.Opacity = 1.0;
                list.Add(carp);
            }
            return list;
        }

        private static CycleEntry DropChip(string powerup, string kind)
        {
            var chip = CycleEntry.Chip(DropWatcher.Pretty(powerup), kind);
            chip.Key = powerup;
            chip.Clickable = true;
            chip.Icon = CycleEntry.DropIcon(powerup);
            return chip;
        }

        // Link sharing (called from TrackerLink)
        private void AddDropCycleToSnapshot(Action<string, string> add)
        {
            add("drop_cycle.status", (string)GetValue(DropCycleStatusProperty));
            add("drop_cycle.last", (string)GetValue(DropCycleLastProperty));
            add("drop_cycle.george", (string)GetValue(DropCycleGeorgeProperty));
            add("drop_cycle.question", (string)GetValue(ShockedMaxQuestionProperty));
            add("drop_cycle.question_kind", m_QuestionKind);
            add("drop_cycle.pool", m_LinkPool);
            add("ui.george_adjust", ((ObservableCollection<StatRow>)GetValue(SpecialRowsProperty)).Any(r => r.Adjustable) ? "1" : "0");
            add("hist.drops", EncodeDropHistory((ObservableCollection<HistoryRow>)GetValue(DropHistoryRowsProperty)));
            add("hist.box", EncodeChips((ObservableCollection<CycleEntry>)GetValue(BoxHistoryEntriesProperty)));
            add("drop_cycle.question_id", m_ShownQuestionId);
            add("drop_cycle.while_asking", (string)GetValue(DropsWhileAskingProperty));
            add("moon.show", (bool)GetValue(ShowMoonProperty) ? "1" : "0");
            add("moon.teleported", (bool)GetValue(MoonTeleportedProperty) ? "1" : "0");
            add("moon.drops", (string)GetValue(MoonDropsProperty));
            var entries = (ObservableCollection<CycleEntry>)GetValue(DropCycleEntriesProperty);
            add("drop_cycle.drops", EncodeChips(entries));
            AddPanelsToSnapshot(add);
        }

        private void ApplyDropCycleFromSnapshot(Dictionary<string, string> values)
        {
            if (!values.TryGetValue("drop_cycle.status", out string status))
            {
                return;
            }

            var entries = DecodeChips(values.TryGetValue("drop_cycle.drops", out string drops) ? drops : "");

            SetValue(DropCycleStatusProperty, status);
            SetValue(DropCycleLastProperty, values.TryGetValue("drop_cycle.last", out string last) ? last : "");
            SetValue(DropCycleGeorgeProperty, values.TryGetValue("drop_cycle.george", out string george) ? george : "");
            SetValue(ShockedMaxQuestionProperty, values.TryGetValue("drop_cycle.question", out string question) ? question : "");
            string qkind = values.TryGetValue("drop_cycle.question_kind", out string qk) ? qk : "full_ammo";
            QuestionButtonTexts(qkind, out string qg, out string qc);
            SetValue(QuestionHintTextProperty, QuestionHint(qkind));
            SetValue(QuestionGeorgeTextProperty, qg);
            SetValue(QuestionCycleTextProperty, qc);
            m_LinkPool = values.TryGetValue("drop_cycle.pool", out string pool) ? pool : "";
            m_LinkGeorgeAdjust = values.TryGetValue("ui.george_adjust", out string ga) && ga == "1";
            SetValue(DropHistoryRowsProperty, new ObservableCollection<HistoryRow>(DecodeDropHistory(values.TryGetValue("hist.drops", out string hd) ? hd : "")));
            SetValue(ShowDropHistoryProperty, ((ObservableCollection<HistoryRow>)GetValue(DropHistoryRowsProperty)).Count > 0);
            var boxHist = DecodeChips(values.TryGetValue("hist.box", out string hb) ? hb : "");
            SetValue(BoxHistoryEntriesProperty, new ObservableCollection<CycleEntry>(boxHist));
            SetValue(ShowBoxHistoryProperty, boxHist.Count > 0);
            m_PartnerQuestionId = values.TryGetValue("drop_cycle.question_id", out string qid) ? qid : "";
            SetValue(DropsWhileAskingProperty, values.TryGetValue("drop_cycle.while_asking", out string asking) ? asking : "");
            SetValue(ShowMoonProperty, values.TryGetValue("moon.show", out string ms) && ms == "1");
            SetValue(MoonTeleportedProperty, values.TryGetValue("moon.teleported", out string mt) && mt == "1");
            SetValue(MoonDropsProperty, values.TryGetValue("moon.drops", out string md) ? md : "");
            foreach (var c in entries) { string p = DropPowerupOf(c.Name); if (p != null) { c.Key = p; c.Icon = CycleEntry.DropIcon(p); } }
            SetValue(DropCycleEntriesProperty, new ObservableCollection<CycleEntry>(LayoutDropChips(entries)));
            ApplyPanelsFromSnapshot(values);
        }
    }
}
