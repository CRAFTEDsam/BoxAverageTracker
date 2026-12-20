using System;
using System.Collections.Generic;

namespace BoxAverageTracker
{
    // Drops and power without the entity list, from the players' own data:
    //  - Max Ammo: every held weapon's reserve ammo refills at once
    //    (_zombiemode_powerups.gsc full_ammo_powerup). Seen as a player's
    //    reserve ammo going up with no weapon changed and nothing paid for
    //    (buying ammo off the wall costs points), and not at the start of a
    //    round (grenades refill then).
    //  - Power: a perk other than Quick Revive bought (its exact price paid
    //    while standing at that perk machine) means power is on (perk machines
    //    need it; solo Quick Revive doesn't).
    //  - Power (main signal): the power switch marks the map's objective 8
    //    "done" (Objective_State(8, "done") in Kino, Five, Ascension, Call of
    //    the Dead and Moon's power scripts). Objective states are kept at
    //    0x01C0418C, 0x30 bytes each, state first (Scr_Objective_State
    //    0x7F6D50; "empty", "active", "invisible", "done" = 3, ...).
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

        private struct PerkMachine { public float X, Y, Z; public int Cost; }

        // Perk machines (not Quick Revive), from the map files' perk triggers.
        private static readonly Dictionary<string, PerkMachine[]> Perks = new Dictionary<string, PerkMachine[]>
        {
            { "zombie_coast", new[] {
                P(-2535, -1447, 408, 2000),  // Double Tap
                P(1526, -2651, 152, 2500),   // Juggernog
                P(1260, 1567, 42, 3000),     // Speed Cola
                P(15, 1064, 903, 1500),      // Deadshot
                P(306, 3546, 59, 2000),      // Stamin-Up
                P(-344, 874, 414, 2000) } }, // PhD
            { "zombie_theater", new[] {
                P(1269, 143, 29, 3000), P(-1730, -375, 39, 2000), P(-328, -490, 53, 2500) } },
            { "zombie_cod5_factory", new[] {
                P(-364, -794, 111, 3000), P(673, -1421, 180, 2500), P(-365, -1076, 230, 2000) } },
            { "zombie_moon", new[] {
                P(14281, -15033, -573, 2500), P(14279, -15033, -573, 3000), P(674, 2236, -329, 2000),
                P(2142, 6043, 54, 1500), P(-262, 8344, 27, 2000), P(1599, 3808, -293, 2000) } },
        };

        private static PerkMachine P(float x, float y, float z, int cost) => new PerkMachine { X = x, Y = y, Z = z, Cost = cost };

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
            m_LastMaxAmmo = DateTime.MinValue;
            m_Round = 0;
            m_LastObjective = -1;
        }

        public struct Result { public bool MaxAmmo; public bool PowerOn; public bool PowerSwitchedNow; }

        private const int ObjectiveStates = 0x01C0418C, ObjectiveSize = 0x30, PowerObjective = 8, ObjectiveDone = 3;
        private static readonly HashSet<string> PowerObjectiveMaps = new HashSet<string> { "zombie_theater", "zombie_pentagon", "zombie_cosmodrome", "zombie_coast", "zombie_moon" };
        private int m_LastObjective = -1;

        public Result Tick(string mapId, int round, BoxHitWatcher positions)
        {
            var result = new Result();
            var now = DateTime.UtcNow;

            if (mapId != null && PowerObjectiveMaps.Contains(mapId))
            {
                int state = BoxTracker.ReadInt(ObjectiveStates + PowerObjective * ObjectiveSize);
                if (state == ObjectiveDone)
                {
                    result.PowerOn = true;
                    // Seen flipping (it was readable and not done before).
                    result.PowerSwitchedNow = m_LastObjective >= 0 && m_LastObjective != ObjectiveDone;
                }
                if (state >= 0 && state <= 5) m_LastObjective = state;
            }
            if (round != m_Round) { m_Round = round; m_RoundChangedAt = now; }

            for (int p = 0; p < 4; p++)
            {
                int points = BoxTracker.ReadInt(PointsAddress + p * ClientStride);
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
                    m_PaidAt[p] = DateTime.MinValue;
                    m_WeaponChangedAt[p] = DateTime.MinValue;
                    continue;
                }

                int spent = m_Points[p] - points;
                m_Points[p] = points;
                if (spent > 0)
                {
                    m_PaidAt[p] = now;
                    if (PerkBoughtAt(mapId, p, spent, positions)) { result.PowerOn = true; result.PowerSwitchedNow = true; }
                }

                bool sameWeapons = weapons == m_Weapons[p];
                if (!sameWeapons) m_WeaponChangedAt[p] = now;
                long gained = reserve - m_Reserve[p];
                m_Reserve[p] = reserve; m_Weapons[p] = weapons;

                if (gained > 0 && sameWeapons
                    && (now - m_WeaponChangedAt[p]).TotalSeconds > WeaponChangeQuietSeconds
                    && (now - m_PaidAt[p]).TotalSeconds > PaidWithinSeconds
                    && (now - m_RoundChangedAt).TotalSeconds > RoundStartQuietSeconds
                    && (now - m_LastMaxAmmo).TotalSeconds > MaxAmmoGapSeconds)
                {
                    // Nothing paid and no weapon changed: a Max Ammo (in co-op
                    // every player refills at once; one is enough).
                    m_LastMaxAmmo = now;
                    result.MaxAmmo = true;
                }
            }
            return result;
        }

        private static bool PerkBoughtAt(string mapId, int player, int spent, BoxHitWatcher positions)
        {
            if (mapId == null || !Perks.TryGetValue(mapId, out PerkMachine[] machines)) return false;
            if (positions == null || !positions.TryPosition(player, out float x, out float y, out float z)) return false;
            foreach (var m in machines)
            {
                if (m.Cost != spent) continue;
                float dx = m.X - x, dy = m.Y - y;
                if (dx * dx + dy * dy <= 140f * 140f && Math.Abs(m.Z - z) <= 160f) return true;
            }
            return false;
        }
    }
}
