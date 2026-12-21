using System;
using System.Collections.Generic;

namespace BoxAverageTracker
{
    // Drops and power without the entity list, from the players' own data:
    //  - Max Ammo: its "Max Ammo!" text appearing on the HUD (see
    //    MaxAmmoTextAppeared).
    //  - Power: a perk other than Quick Revive bought (its exact price paid
    //    while standing at that perk machine) means power is on (perk machines
    //    need it; solo Quick Revive doesn't).
    //  - Power (main signal): a player presses Use at the power switch (the
    //    switch is free and only turns the power on). Position from the
    //    player's client data (BoxHitWatcher), the Use button from the same
    //    data: gclient[0] at 0x01C08B40 (level.clients) (0x1D28 each), buttons +0x1C2C and
    //    the ones pressed since last frame +0x1C14, Use = bit 28 or 26
    //    (Scr_UseButtonPressed 0x589170). Switch positions from the map files.
    //  - Perks owned: each player's perks, 2 bits a perk, in their client data
    //    at gclient + 0x4FC (Scr_HasPerk 0x7D90B0); perk order from the
    //    game's perk name list, Quick Revive = 8. Catches perks from bottles
    //    too (Call of the Dead's George / free perk), which the solo Death
    //    Machine rule counts (give_perk: solo_lives_given).
    // The other drops (insta, double points, Fire Sale, Death Machine, Nuke,
    // Carpenter) come with the HUD log; until then they are marked by hand.
    public class PickupWatcher
    {
        private const int PointsAddress = 0x01C0A6C8;
        private const int ClientStride = 0x1D28;
        // Player 1's reserve ammo (before the weapon list at 0x01C08EFC) and
        // the weapon list (9 slots of weapon id + clip, 8 bytes each).
        private const int ReserveAmmo = 0x01C08E80, ReserveAmmoSize = 0x7C;
        private const int WeaponList = 0x01C08EFC, WeaponSlots = 9;

        private const double PaidWithinSeconds = 2.0;
        private const double RoundStartQuietSeconds = 6.0;
        private const double MaxAmmoGapSeconds = 4.0;

        private struct PerkMachine { public float X, Y, Z; public int Cost; public bool QuickRevive; }

        // Perk machines, from the map files' perk triggers (Ascension: an
        // earlier test log). Quick Revive costs 500 solo (1500 in co-op) and
        // works without power; the others need power.
        private static readonly Dictionary<string, PerkMachine[]> Perks = new Dictionary<string, PerkMachine[]>
        {
            { "zombie_coast", new[] {
                P(-2535, -1447, 408, 2000),  // Double Tap
                P(1526, -2651, 152, 2500),   // Juggernog
                P(1260, 1567, 42, 3000),     // Speed Cola
                P(15, 1064, 903, 1500),      // Deadshot
                P(306, 3546, 59, 2000),      // Stamin-Up
                P(-344, 874, 414, 2000),     // PhD
                Q(-1055, 545, 32) } },       // Quick Revive
            { "zombie_theater", new[] {
                P(1269, 143, 29, 3000), P(-1730, -375, 39, 2000), P(-328, -490, 53, 2500), Q(527, -1261, 106),
                P(1208, -369, 320, 4000) } },  // Mule Kick: where it was bought in the Kino test
            { "zombie_cod5_factory", new[] {
                P(-364, -794, 111, 3000), P(673, -1421, 180, 2500), P(-365, -1076, 230, 2000), Q(-485, -2067, 182) } },
            { "zombie_moon", new[] {
                P(14281, -15033, -573, 2500), P(14279, -15033, -573, 3000), P(674, 2236, -329, 2000),
                P(2142, 6043, 54, 1500), P(-262, 8344, 27, 2000), P(1599, 3808, -293, 2000), Q(17, -154, 23) } },
            { "zombie_cosmodrome", new[] {
                P(-63, 791, -304, 2500), P(620, -119, -161, 2000), P(-2314, 2372, -84, 2000),
                P(889, 1237, 350, 3000), P(421, 1359, 55, 4000), Q(-183, 833, -486) } },
        };

        private static PerkMachine P(float x, float y, float z, int cost) => new PerkMachine { X = x, Y = y, Z = z, Cost = cost };
        private static PerkMachine Q(float x, float y, float z) => new PerkMachine { X = x, Y = y, Z = z, Cost = 500, QuickRevive = true };

        private readonly int[] m_Points = new int[4];
        private readonly bool[] m_Known = new bool[4];
        private readonly DateTime[] m_PaidAt = new DateTime[4];
        private readonly long[] m_Reserve = new long[4];
        private readonly string[] m_Weapons = new string[4];
        private readonly DateTime[] m_WeaponChangedAt = new DateTime[4];
        private const double WeaponChangeQuietSeconds = 2.0;
        private DateTime m_LastMaxAmmo = DateTime.MinValue;
        private DateTime m_RoundChangedAt = DateTime.MinValue;
        private int m_Round;

        public void Reset()
        {
            Array.Clear(m_Known, 0, 4);
            Array.Clear(m_PerkBits, 0, 4);
            for (int p = 0; p < 4; p++) { m_PerkPaidAt[p] = DateTime.MinValue; m_PerkLostAt[p] = DateTime.MinValue; m_PaidAt[p] = DateTime.MinValue; m_WeaponChangedAt[p] = DateTime.MinValue; }
            m_RoundChangedAt = DateTime.MinValue;
            m_LastMaxAmmo = DateTime.MinValue;
            m_Round = 0;
            m_HudSeenOnce = false;
            m_MaxTextShown.Clear();
        }

        // Players in the game: a player's points are never 0 once they are in
        // (everyone starts with 500).
        public int PlayersInGame { get; private set; }

        public struct Result
        {
            public bool MaxAmmo, PowerOn, PowerSwitchedNow, QuickRevive, PerkBought, AnyPerk;
            // A perk given for free (no perk paid for): a free perk bottle
            // (on Call of the Dead only George's death drop gives those).
            public bool FreePerk;
            // Every living player has every perk on this map (a free perk
            // bottle then gives nothing, so it can't be seen).
            public bool EveryoneHasAllPerks;
            // Perks handed out in the first seconds of a game (nobody can buy
            // one that fast): the strat tester mod, which also turns the
            // power on at the start.
            public bool SpawnPerks;
            // A weapon gone from a player's hands with nothing paid and no
            // down (Five: the thief took it).
            public bool WeaponTaken;
        }

        // Each map's perks (game perk order: Stamin-Up 0, Speed Cola 3, PhD 6,
        // Juggernog 7, Quick Revive 8, Double Tap 10, Deadshot 13, Mule Kick 14).
        private static readonly Dictionary<string, int[]> MapPerks = new Dictionary<string, int[]>
        {
            { "zombie_coast", new[] { 0, 3, 6, 7, 8, 10, 13, 14 } },
        };
        private readonly int[] m_PerkBits = new int[4];
        private readonly int[] m_Downs = new int[4];
        private readonly DateTime[] m_DownAt = new DateTime[4];
        private const int DownsOffset = 0x1C; // points + 0x1C (T5.cs downs)
        private readonly DateTime[] m_PerkPaidAt = new DateTime[4];
        private readonly DateTime[] m_PerkLostAt = new DateTime[4];
        private const double PerkLossSeconds = 60.0;
        private const int SpawnPerkMs = 20000;
        private const double PerkDrinkSeconds = 8.0; // paying, then the perk arrives after the drink

        private const int PerksOffset = 0x4FC, QuickReviveBits = 3 << (8 * 2);

        // Max Ammo: the game shows its "Max Ammo!" text on a new HUD element
        // (_zombiemode_powerups.gsc full_ammo_on_hud: createFontString(
        // "objective", 2), centred at the top, y = timer offset - 2 intervals:
        // 290, or 220 where the offset is 280). Nothing else in the game makes
        // a text like it. Read raw (no names), like the chalk.
        private const int HudElemAddress = 0x01A565A8, HudElemSize = 0x84, HudElemCount = 1024;
        private readonly HashSet<int> m_MaxTextShown = new HashSet<int>();

        private bool MaxAmmoTextAppeared()
        {
            byte[] block = T5Entities.ReadBytes(HudElemAddress, HudElemSize * HudElemCount);
            if (block == null) return false;
            bool appeared = false;
            var now = new HashSet<int>();
            for (int i = 0; i < HudElemCount; i++)
            {
                int o = i * HudElemSize;
                if (block[o + 0x6E] != 1) continue; // text
                float x = BitConverter.ToSingle(block, o), y = BitConverter.ToSingle(block, o + 4), scale = BitConverter.ToSingle(block, o + 0x0C);
                if (Math.Abs(scale - 2f) > 0.01f || Math.Abs(x) > 0.5f) continue;
                if (Math.Abs(y - 290f) > 0.5f && Math.Abs(y - 220f) > 0.5f) continue;
                now.Add(i);
                if (!m_MaxTextShown.Contains(i)) appeared = true;
            }
            m_MaxTextShown.Clear();
            m_MaxTextShown.UnionWith(now);
            // The first look only learns what is already on screen.
            bool first = !m_HudSeenOnce;
            m_HudSeenOnce = true;
            return appeared && !first;
        }
        private bool m_HudSeenOnce;

        private static int PerkCount(int bits)
        {
            int n = 0;
            for (int i = 0; i < 16; i++) if (((bits >> (i * 2)) & 3) != 0) n++;
            return n;
        }

        private const int ClientData = 0x01C08B40, ButtonsOffset = 0x1C2C, PressedOffset = 0x1C14;
        private const int UseButtons = (1 << 28) | (1 << 26);
        private const float SwitchReach = 110f, SwitchHeight = 120f;

        // Power switch triggers (use_elec_switch / use_power_switch), from the
        // map files. Five, Ascension and Verruckt to be added.
        private static readonly Dictionary<string, float[]> PowerSwitch = new Dictionary<string, float[]>
        {
            { "zombie_theater", new[] { -488f, 1246f, 34f } },
            { "zombie_moon", new[] { 48f, 3191f, -537f } },
            { "zombie_coast", new[] { -706f, -959f, 665f } },
            { "zombie_cod5_factory", new[] { 532f, -1764f, 104f } },
            // Where the player stood flipping it in the test log.
            { "zombie_pentagon", new[] { -1170f, 4251f, -713f } },
            { "zombie_cosmodrome", new[] { -465f, 924f, 222f } },
            { "zombie_cod5_asylum", new[] { -316f, -221f, 226f } },
        };

        // The game's clock as a time: the waits below (the perk drink, paying
        // just before, Max Ammo gaps) are game time, so pausing a solo game
        // (to type a note, say) doesn't make a paid perk look free.
        public static DateTime GameClock(int gameTime) => new DateTime(2000, 1, 1).AddMilliseconds(Math.Max(0, gameTime));

        public Result Tick(string mapId, int round, BoxHitWatcher positions, int gameTime, List<int> popups)
        {
            var result = new Result();
            var now = GameClock(gameTime);

            if (mapId != null && PowerSwitch.TryGetValue(mapId, out float[] sw))
            {
                for (int p = 0; p < 4; p++)
                {
                    int held = BoxTracker.ReadInt(ClientData + p * ClientStride + ButtonsOffset);
                    int pressed = BoxTracker.ReadInt(ClientData + p * ClientStride + PressedOffset);
                    if (((held | pressed) & UseButtons) == 0) continue;
                    if (positions == null || !positions.TryPosition(p, out float x, out float y, out float z)) continue;
                    float dx = x - sw[0], dy = y - sw[1];
                    if (dx * dx + dy * dy <= SwitchReach * SwitchReach && Math.Abs(z - sw[2]) <= SwitchHeight)
                    {
                        result.PowerOn = true;
                        result.PowerSwitchedNow = true;
                    }
                }
            }
            if (round != m_Round) { m_Round = round; m_RoundChangedAt = now; }

            int present = 0;
            bool allPerksSeen = true, anyAlive = false;
            for (int p = 0; p < 4; p++)
            {
                int points = BoxTracker.ReadInt(PointsAddress + p * ClientStride);
                if (points != 0) present++;
                if (points != 0)
                {
                    int perks = BoxTracker.ReadInt(ClientData + p * ClientStride + PerksOffset);
                    if (perks != 0) result.AnyPerk = true;
                    if ((perks & QuickReviveBits) != 0) result.QuickRevive = true;
                    int had = PerkCount(m_PerkBits[p]), has = PerkCount(perks);
                    if (m_Known[p] && has < had) m_PerkLostAt[p] = now;
                    // A free perk bottle gives one perk; perks coming back
                    // after going down (several, or soon after losing them)
                    // are not a bottle.
                    if (m_Known[p] && has > had && gameTime < SpawnPerkMs && (now - m_PerkPaidAt[p]).TotalSeconds > PerkDrinkSeconds)
                        result.SpawnPerks = true;
                    else if (m_Known[p] && has == had + 1 && (now - m_PerkPaidAt[p]).TotalSeconds > PerkDrinkSeconds
                        && (now - m_PerkLostAt[p]).TotalSeconds > PerkLossSeconds)
                        result.FreePerk = true;
                    m_PerkBits[p] = perks;
                    if (mapId != null && MapPerks.TryGetValue(mapId, out int[] all))
                    {
                        bool hasAll = true;
                        foreach (int i in all) if (((perks >> (i * 2)) & 3) == 0) { hasAll = false; break; }
                        allPerksSeen = allPerksSeen && hasAll;
                        anyAlive = true;
                    }
                }
                byte[] ammo = T5Entities.ReadBytes(ReserveAmmo + p * ClientStride, ReserveAmmoSize);
                byte[] list = T5Entities.ReadBytes(WeaponList + p * ClientStride, WeaponSlots * 8);
                if (ammo == null || list == null) continue;
                long reserve = 0;
                for (int o = 0; o + 4 <= ammo.Length; o += 4) reserve += Math.Max(0, BitConverter.ToInt32(ammo, o));
                var ids = new System.Text.StringBuilder();
                for (int s = 0; s < WeaponSlots; s++) ids.Append(BitConverter.ToInt32(list, s * 8)).Append(',');
                string weapons = ids.ToString();

                if (!m_Known[p])
                {
                    m_Known[p] = true;
                    m_Points[p] = points; m_Reserve[p] = reserve; m_Weapons[p] = weapons;
                    m_Downs[p] = BoxTracker.ReadInt(PointsAddress + p * ClientStride + DownsOffset);
                    m_PaidAt[p] = DateTime.MinValue;
                    m_WeaponChangedAt[p] = DateTime.MinValue;
                    continue;
                }

                int spent = m_Points[p] - points;
                m_Points[p] = points;
                if (spent > 0)
                {
                    m_PaidAt[p] = now;
                    if (spent >= 370) m_PerkPaidAt[p] = now; // perhaps a perk (500 or more, less any kill points)
                    // Backup for a purchase with no points popup (solo Quick
                    // Revive showed none in the CotD test): the price taken.
                    switch (PerkBoughtAt(mapId, p, spent, positions))
                    {
                        case 1: result.PerkBought = true; result.PowerOn = true; result.PowerSwitchedNow = true; break;
                        case 2: result.PerkBought = true; result.QuickRevive = true; break;
                    }
                }

                int downs = BoxTracker.ReadInt(PointsAddress + p * ClientStride + DownsOffset);
                // The thief takes the gun in hand: its slot (one of the first
                // three, the guns) empties and nothing else changes; he gives
                // it back when killed. Not on going down or paying (PaP takes
                // the gun for a moment too).
                if (downs != m_Downs[p]) m_DownAt[p] = now;
                m_Downs[p] = downs;
                var nowIds = weapons.Split(',');
                var beforeIds = (m_Weapons[p] ?? "").Split(',');
                if (nowIds.Length == beforeIds.Length && (now - m_PaidAt[p]).TotalSeconds > 3.0 && (now - m_DownAt[p]).TotalSeconds > 10.0)
                {
                    int emptied = 0, changed = 0;
                    for (int s2 = 0; s2 < nowIds.Length; s2++)
                    {
                        if (nowIds[s2] == beforeIds[s2]) continue;
                        changed++;
                        if (s2 < 3 && nowIds[s2] == "0" && beforeIds[s2] != "0") emptied++;
                    }
                    if (emptied == 1 && changed == 1) result.WeaponTaken = true;
                }
                bool sameWeapons = weapons == m_Weapons[p];
                if (!sameWeapons) m_WeaponChangedAt[p] = now;
                long gained = reserve - m_Reserve[p];
                m_Reserve[p] = reserve; m_Weapons[p] = weapons;


            }
            // Perks bought: the points popup gives the exact price.
            foreach (int value in popups ?? new List<int>())
            {
                if (value > -500 || positions == null) continue;
                int p = positions.WhoChanged(value, now);
                if (p < 0) continue;
                m_PerkPaidAt[p] = now;
                switch (PerkBoughtAt(mapId, p, -value, positions))
                {
                    case 1: result.PerkBought = true; result.PowerOn = true; result.PowerSwitchedNow = true; break;
                    case 2: result.PerkBought = true; result.QuickRevive = true; break;
                }
            }

            if (MaxAmmoTextAppeared() && (now - m_LastMaxAmmo).TotalSeconds > MaxAmmoGapSeconds)
            {
                m_LastMaxAmmo = now;
                result.MaxAmmo = true;
            }
            PlayersInGame = present;
            result.EveryoneHasAllPerks = anyAlive && allPerksSeen;
            return result;
        }

        // 0: not a perk; 1: a perk that needs power (co-op Quick Revive
        // included); 2: solo Quick Revive.
        // Moon's No Man's Land (Juggernog and Speed Cola there work without the
        // power and have nothing to do with it): far out at x > 10000.
        private static bool IsMoonNoMansLand(int player, BoxHitWatcher positions) =>
            positions.TryPosition(player, out float x, out _, out _) && x > 10000f;

        private static int PerkBoughtAt(string mapId, int player, int spent, BoxHitWatcher positions)
        {
            if (mapId == null || !Perks.TryGetValue(mapId, out PerkMachine[] machines)) return 0;
            if (mapId == "zombie_moon" && positions != null && IsMoonNoMansLand(player, positions)) return 0;
            if (positions == null || !positions.TryPosition(player, out float x, out float y, out float z)) return 0;
            foreach (var m in machines)
            {
                // The price, less hit or kill points read in the same tick
                // (Speed Cola showed up as 2990 in the Kino test).
                bool price = m.QuickRevive ? BoxHitWatcher.PaidAbout(spent, 500) || BoxHitWatcher.PaidAbout(spent, 1500) : BoxHitWatcher.PaidAbout(spent, m.Cost);
                if (!price) continue;
                float dx = m.X - x, dy = m.Y - y;
                if (dx * dx + dy * dy <= 140f * 140f && Math.Abs(m.Z - z) <= 160f)
                {
                    // Co-op Quick Revive (1500) can only be bought once power
                    // is on, like the other perks; solo (500) works without it.
                    if (m.QuickRevive && spent > 1000) return 1;
                    return m.QuickRevive ? 2 : 1;
                }
            }
            return 0;
        }
    }
}
