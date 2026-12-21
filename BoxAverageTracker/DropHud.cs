using System;
using System.Collections.Generic;

namespace BoxAverageTracker
{
    // Drops picked up, from what the player sees on screen (no entity list):
    //  - Double Points, Insta-Kill, Fire Sale, Bonfire Sale: their icon at the bottom of
    //    the screen (_zombiemode_powerups.gsc Power_up_hud: x = -44, -4, 36, 116)
    //    turns on. It flashes in its last 10 seconds; picking the same drop
    //    up again then makes it stay on.
    //  - Death Machine (and Call of the Dead's George Wunderwaffe): the
    //    player's weapon icon (solo_power_up_hud, x = 76). The Wunderwaffe
    //    shows the same icon; it is told apart by the weapon it gives.
    //  - Nuke: its white flash the moment it's picked up (backup: its points).
    //  - Carpenter and Nuke: their points popup (ScorePopups): Carpenter
    //    gives every player 200, Nuke 400 (both doubled with Double Points).
    //    No kill gives that much (at most 130, 260 doubled).
    //  - Max Ammo: its text (PickupWatcher).
    // Read raw from the HUD, like the chalk.
    public class DropHud
    {
        private const int HudElemAddress = 0x01A565A8, HudElemSize = 0x84, HudElemCount = 1024;
        private const int OffsetType = 0x6E, OffsetAlpha = 0x1B;
        private const byte TypeMaterial = 4;

        private static readonly Dictionary<int, string> IconAt = new Dictionary<int, string>
        {
            { -44, "double_points" }, { -4, "insta_kill" }, { 36, "fire_sale" }, { 76, "weapon" },
            { 116, "bonfire_sale" }, // Five: only the thief drops it
        };

        private class Icon { public bool On; public int OnSince, OffSince = -100000, LastOff = -100000; public bool Counted; }
        private readonly Dictionary<int, Icon> m_Icons = new Dictionary<int, Icon>();
        private readonly Dictionary<string, int> m_LastPickup = new Dictionary<string, int>();
        private const int PointsAddress = 0x01C0A6C8;
        private readonly int[] m_Points = new int[4], m_Kills = new int[4];
        private readonly bool[] m_PointsKnown = new bool[4];
        private readonly int[] m_Candidate = new int[4];
        private readonly Dictionary<string, List<int>> m_Payouts = new Dictionary<string, List<int>>();
        private readonly HashSet<int> m_Flashes = new HashSet<int>(), m_Materials = new HashSet<int>();
        private int m_NukeFlashAt = -100000;
        private bool m_NukeUnconfirmed;
        private const int NukeConfirmMs = 15000;
        private int m_DoublePointsAt = -100000, m_DoublePointsIconAt = -100000;
        private int m_FireSaleIconAt = -100000, m_WeaponIconOnAt = -100000, m_Now;
        private string m_LastWeapon = "";
        private const int FlashAfterMs = 20000;

        // Active now: the icon is on, or was a moment ago (it flashes in its
        // last seconds, off for up to 0.38 s at a time).
        public bool FireSaleOn => m_Now - m_FireSaleIconAt <= 700;
        // A Death Machine running (not George's Wunderwaffe).
        public bool DeathMachineOn => m_Now - m_WeaponIconOnAt <= 700 && m_LastWeapon == "minigun";
        private bool m_First = true;

        // George's Wunderwaffe on Call of the Dead (tesla_gun_powerup_zm):
        // the weapon number seen when it was picked up in the CotD test.
        private const int CotdGeorgeWunderwaffe = 85;
        private const int WeaponList = 0x01C08EFC, ClientStride = 0x1D28, WeaponSlots = 9;

        public void Reset()
        {
            m_Icons.Clear();
            Array.Clear(m_PointsKnown, 0, 4);
            Array.Clear(m_Candidate, 0, 4);
            m_Payouts.Clear();
            m_Flashes.Clear();
            m_Materials.Clear();
            m_NukeFlashAt = -100000;
            m_NukeUnconfirmed = false;
            m_LastPickup.Clear();
            m_DoublePointsAt = m_DoublePointsIconAt = m_FireSaleIconAt = m_WeaponIconOnAt = -100000;
            m_LastWeapon = "";
            m_WeaponIconAt = -1;
            m_First = true;
        }

        public bool DoublePointsOn(int time) => time - m_DoublePointsAt <= 30500;

        // Drops picked up since the last call: "double_points", "insta_kill",
        // "fire_sale", "minigun", "tesla" (George's Wunderwaffe), "carpenter",
        // "nuke". time: game time (ms). "kind|ms": picked up that many ms ago
        // (seen only later).
        public List<string> Tick(string mapId, int time, List<int> popups)
        {
            var found = new List<string>();
            m_Now = time;
            byte[] block = T5Entities.ReadBytes(HudElemAddress, HudElemSize * HudElemCount);
            if (block == null) return found;
            var seen = new HashSet<int>();
            var flashes = new HashSet<int>();
            var materials = new HashSet<int>();
            for (int i = 0; i < HudElemCount; i++)
            {
                int o = i * HudElemSize;
                if (block[o + OffsetType] != TypeMaterial) continue;
                materials.Add(i);
                // The Nuke's white flash (nuke_flash: a full-screen "white",
                // 640 x 480, fading to 0.8): seen the moment it's picked up,
                // before its points come.
                if (BitConverter.ToInt32(block, o) == 0 && BitConverter.ToInt32(block, o + 4) == 0
                    && block[o + 0x18] == 0xFF && block[o + 0x19] == 0xFF && block[o + 0x1A] == 0xFF && block[o + 0x1B] == 0xCC && block[o + 0x1F] == 0
                    && BitConverter.ToUInt16(block, o + 0x54) == 640 && BitConverter.ToUInt16(block, o + 0x56) == 480)
                {
                    flashes.Add(i);
                    // A new element (another full-screen overlay that is always
                    // there can pass through the same look while it fades).
                    if (!m_Flashes.Contains(i) && !m_Materials.Contains(i) && !m_First) { m_NukeFlashAt = time; m_NukeUnconfirmed = true; Add(found, "nuke", time, mapId); }
                    continue;
                }
                float x = BitConverter.ToSingle(block, o);
                if (float.IsNaN(x) || Math.Abs(x - Math.Round(x)) > 0.01) continue;
                if (!IconAt.TryGetValue((int)Math.Round(x), out string kind)) continue;
                seen.Add(i);
                bool on = block[o + OffsetAlpha] > 0;
                if (on && kind == "double_points") m_DoublePointsIconAt = time;
                if (on && kind == "fire_sale") m_FireSaleIconAt = time;
                if (on && kind == "weapon") m_WeaponIconOnAt = time;
                if (!m_Icons.TryGetValue(i, out Icon icon))
                {
                    // The icons wait off-screen until first used: the first
                    // time one moves to its place switched on is a pickup.
                    icon = new Icon { On = on, OnSince = time, OffSince = time, Counted = true };
                    m_Icons[i] = icon;
                    if (on && !m_First) Add(found, kind, time, mapId);
                    continue;
                }
                if (on && !icon.On)
                {
                    // Off for a while before: a new pickup. A short off is
                    // the flashing of its last seconds.
                    icon.On = true; icon.OnSince = time; icon.Counted = false;
                    if (!m_First && time - icon.OffSince >= 1000) { icon.Counted = true; Add(found, kind, time, mapId); }
                }
                else if (!on && icon.On)
                {
                    // The first flash: 10 s left, so it was last picked up 20 s
                    // ago (all four last 30 s). If the one we counted was longer
                    // ago, the same drop was picked up again while it was
                    // running (that keeps the icon on, so it isn't seen then):
                    // count it, 20 s back.
                    if (!m_First && time - icon.OnSince >= 5000)
                    {
                        string k = kind == "weapon" ? m_LastWeapon : kind;
                        if (k != "" && k != "tesla" && m_LastPickup.TryGetValue(k, out int last) && time - last > 22500)
                        {
                            m_LastPickup[k] = time - FlashAfterMs;
                            found.Add(k + "|" + FlashAfterMs);
                        }
                    }
                    icon.On = false; icon.OffSince = icon.LastOff = time;
                }
                // Picked up again while flashing: it stays on.
                if (icon.On && !icon.Counted && time - icon.OnSince >= 1200 && time - icon.LastOff <= 3000)
                {
                    icon.Counted = true;
                    if (!m_First) Add(found, kind, time, mapId);
                }
                if (icon.On && !icon.Counted && time - icon.OnSince >= 1200) icon.Counted = true;
            }
            foreach (int i in new List<int>(m_Icons.Keys)) if (!seen.Contains(i)) m_Icons.Remove(i);
            m_Flashes.Clear();
            m_Flashes.UnionWith(flashes);
            m_Materials.Clear();
            m_Materials.UnionWith(materials);

            if (m_WeaponIconAt >= 0)
            {
                if (AnyPlayerHolds(CotdGeorgeWunderwaffe)) { m_WeaponIconAt = -1; Add(found, "tesla", time, mapId); }
                else if (time - m_WeaponIconAt >= 1000) { m_WeaponIconAt = -1; Add(found, "minigun", time, mapId); }
            }

            // Carpenter and Nuke from the points they give (every player gets
            // them: one is enough).
            // Double Points on: picked up in the last 30 s, or its icon on
            // screen now or flashing a moment ago (also when the tracker
            // started after it was picked up).
            bool doubled = DoublePointsOn(time) || time - m_DoublePointsIconAt <= 1000;
            var given = new List<int>(popups ?? new List<int>());
            // Backup: the points themselves, for a Carpenter or Nuke whose
            // popup didn't show. A crowd of kills can add up to 200 or 400
            // in one read too (the CotD test: 4 or 8 kills of 50), and the
            // kill count can lag the points by a read, so only when no popup
            // at all showed in this read or the next, and no kill was counted
            // in either.
            bool noPopups = popups == null || popups.Count == 0;
            for (int p = 0; p < 4; p++)
            {
                int points = BoxTracker.ReadInt(PointsAddress + p * ClientStride);
                int kills = BoxTracker.ReadInt(PointsAddress + p * ClientStride + 4);
                if (m_Candidate[p] != 0)
                {
                    if (noPopups && kills == m_Kills[p]) given.Add(m_Candidate[p]);
                    m_Candidate[p] = 0;
                }
                if (m_PointsKnown[p] && kills == m_Kills[p] && noPopups)
                {
                    int d = points - m_Points[p];
                    if (d == 200 || d == 400 || d == 800) m_Candidate[p] = d; // decided next read
                }
                m_Points[p] = points; m_Kills[p] = kills; m_PointsKnown[p] = true;
            }
            int players = 0;
            for (int p = 0; p < 4; p++) if (m_PointsKnown[p] && m_Points[p] != 0) players++;
            foreach (int v in given)
            {
                // The Nuke's own points (400, 800 with Double Points) after its
                // flash: it was a Nuke.
                if ((v == 400 || v == 800) && time - m_NukeFlashAt <= NukeConfirmMs) { m_NukeUnconfirmed = false; continue; }
                // 800: only a Nuke with Double Points gives that.
                string kind = v == 800 ? "nuke" : v == 400 ? (doubled ? "carpenter" : "nuke") : v == 200 && !doubled ? "carpenter" : null;
                if (kind == null) continue;

                // Every player gets the points at once: a group of that many
                // is one drop. Two Carpenters picked up close together finish
                // together (the Der Riese test: 200 twice, a second apart).
                if (!m_Payouts.TryGetValue(kind, out var times)) m_Payouts[kind] = times = new List<int>();
                times.RemoveAll(t => time - t > 1500);
                times.Add(time);
                if ((times.Count - 1) % Math.Max(1, players) == 0) { m_LastPickup[kind] = time; found.Add(kind); }
            }
            // A white flash with no Nuke points after it: something else (a
            // glitch, a dive) made it. Take that Nuke back out.
            if (m_NukeUnconfirmed && time - m_NukeFlashAt > NukeConfirmMs)
            {
                m_NukeUnconfirmed = false;
                found.Add("nuke_cancel");
            }
            m_First = false;
            return found;
        }

        // The weapon icon: which weapon it is may show a moment later.
        private int m_WeaponIconAt = -1;

        private void Add(List<string> found, string kind, int time, string mapId)
        {
            if (kind == "weapon")
            {
                if (mapId != "zombie_coast") kind = "minigun";
                else if (AnyPlayerHolds(CotdGeorgeWunderwaffe)) kind = "tesla";
                else { m_WeaponIconAt = time; return; } // decided next ticks
            }
            if (kind == "double_points") m_DoublePointsAt = time;
            if (kind == "minigun" || kind == "tesla") m_LastWeapon = kind;
            // Every player's popup / icon for the same drop: count it once.
            if (m_LastPickup.TryGetValue(kind, out int at) && time - at < 3000) return;
            m_LastPickup[kind] = time;
            found.Add(kind);
        }

        private static bool AnyPlayerHolds(int weapon)
        {
            for (int p = 0; p < 4; p++)
            {
                byte[] list = T5Entities.ReadBytes(WeaponList + p * ClientStride, WeaponSlots * 8);
                if (list == null) continue;
                for (int s = 0; s < WeaponSlots; s++) if (BitConverter.ToInt32(list, s * 8) == weapon) return true;
            }
            return false;
        }
    }
}
