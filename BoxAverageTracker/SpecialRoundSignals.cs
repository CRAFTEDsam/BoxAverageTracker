using System;
using System.Collections.Generic;

namespace BoxAverageTracker
{
    // Special rounds without the entity list, from what changes on the
    // player's own side when one starts:
    //  1. Fog (main signal): every dog round on Kino, Der Riese and Shi No
    //     Numa, and every monkey round on Ascension, sets its own fog on each
    //     player's screen (the maps' client scripts, setVolFog). The fog the
    //     host's screen was last given is read from the renderer's fog slot,
    //     and matched against each map's special-round fog.
    //       R_SetVolFog 0x6ED370: per local client 0x0396E664 + n * 0x194,
    //       the scripted fog's values stored at +0x58 .. +0x9C.
    //  2. Melee range (backup): dog rounds set the ai_meleeRange setting
    //     (_zombiemode_ai_dogs.gsc dog_round_start) to 120 on Kino, 130 on
    //     Der Riese, 100 elsewhere; afterwards it is 100. So on Kino and Der
    //     Riese it is exact; on Shi No Numa only the first dog round shows
    //     (64 before it, 100 for good after).
    //       Dvar pointer at 0x01BF13CC (registered at 0x7E1AF9), value +0x18.
    //  3. The "Special round" button on the panel (manual, e.g. Five's thief
    //     rounds, which only change the screen tint).
    // Nothing here reads the entity list or the name lists.
    public class SpecialRoundSignals
    {
        private const int FogStateAddress = 0x0396E664;
        private const int FogSlotOffset = 0x50, FogSlotSize = 0x50;
        private const int MeleeRangeDvarPointer = 0x01BF13CC;
        private const int DvarValueOffset = 0x18;

        // Each map's special-round fog (start distance, halfway distance,
        // colour r, g, b), from its client script.
        private static readonly Dictionary<string, float[]> SpecialFog = new Dictionary<string, float[]>
        {
            { "zombie_theater",      new[] { 0f, 302.622f, 0.458824f, 0.556863f, 0.619608f } },   // zombie_theater_fx.csc dog_start
            { "zombie_cod5_factory", new[] { 229f, 200f, 0.011765f, 0.015686f, 0.023529f } },    // dog_start as read in the game (the script's colour is stored darker)
            { "zombie_cod5_sumpf",   new[] { 1622.47f, 0f, 0.478431f, 0.623529f, 0.572549f } },   // dog round fog as read in the game (Shi No Numa test)
            { "zombie_cosmodrome",   new[] { 335.113f, 512.821f, 0.231373f, 0.176471f, 0.254902f } }, // zombie_cosmodrome.csc set_fog("monkey")
        };

        // Moon: No Man's Land's fog (zombie_moon.csc, before and after the
        // Earth is destroyed). Any other fog on Moon is the Moon itself.
        private static readonly float[][] NoMansLandFog =
        {
            new[] { 1662.13f, 18604.1f, 0.764706f, 0.505882f, 0.231373f },
            new[] { 2146.77f, 14890.1f, 0.819608f, 0.34902f, 0.176471f },
        };

        // Moon: true on No Man's Land, false on the Moon, null if unreadable.
        public static bool? MoonOnNoMansLand()
        {
            byte[] slot = T5Entities.ReadBytes(FogStateAddress + FogSlotOffset, FogSlotSize);
            if (slot == null) return null;
            foreach (var fog in NoMansLandFog) if (Matches(slot, fog)) return true;
            // A fog that's all zeros isn't set yet.
            bool any = false;
            for (int o = 0; o + 4 <= slot.Length; o += 4) if (BitConverter.ToSingle(slot, o) != 0f) { any = true; break; }
            return any ? (bool?)false : null;
        }

        private float m_LastMelee = float.NaN;

        public void Reset()
        {
            m_LastMelee = float.NaN;
        }

        // True while a special round shows on the host's screen or settings
        // (on Shi No Numa's melee backup: at the moment the first one starts).
        public bool SpecialNow(string mapId)
        {
            bool fog = FogMatches(mapId);
            bool melee = MeleeSaysSpecial(mapId);
            bool vision = mapId == "zombie_pentagon" && (NakedVision() ?? "").Contains("electrician");
            return fog || melee || vision;
        }

        // The player's own screen: the vision set the game is showing (the
        // name the game compares against in its visionsetnaked, cg + 0xC90A8).
        // Five's thief round switches it to "zombie_pentagon_electrician"
        // (zombie_pentagon.csc, on "vis4"); no other round does.
        private const int CgPointer = 0x02FF5354, NakedVisionOffset = 0xC90A8;
        public static string NakedVision()
        {
            int cg = BoxTracker.ReadInt(CgPointer);
            if (cg == 0) return null;
            byte[] b = T5Entities.ReadBytes(cg + NakedVisionOffset, 64);
            if (b == null) return null;
            int n = Array.IndexOf(b, (byte)0);
            if (n < 0) n = b.Length;
            for (int i = 0; i < n; i++) if (b[i] < 32 || b[i] > 126) return null;
            return System.Text.Encoding.ASCII.GetString(b, 0, n);
        }

        private static bool FogMatches(string mapId)
        {
            if (mapId == null || !SpecialFog.TryGetValue(mapId, out float[] want)) return false;
            byte[] slot = T5Entities.ReadBytes(FogStateAddress + FogSlotOffset, FogSlotSize);
            return slot != null && Matches(slot, want);
        }

        private static bool Matches(byte[] slot, float[] want)
        {
            var have = new List<float>();
            for (int o = 0; o + 4 <= slot.Length; o += 4) have.Add(BitConverter.ToSingle(slot, o));
            // The start distance and colour must be there (they tell it apart
            // from the map's others). The halfway distance is stored
            // converted, so it isn't compared (the Kino, Ascension and Moon
            // tests: 302.622 read as 344.622, 512.821 as 539.71).
            for (int k = 0; k < want.Length; k++)
            {
                float w = want[k];
                if (k == 1 || w == 0f) continue; // a zero matches too much
                bool found = false;
                foreach (float h in have)
                {
                    if (Math.Abs(h - w) <= Math.Max(0.0005f, Math.Abs(w) * 0.0005f)) { found = true; break; }
                }
                if (!found) return false;
            }
            return true;
        }

        private bool MeleeSaysSpecial(string mapId)
        {
            int dvar = BoxTracker.ReadInt(MeleeRangeDvarPointer);
            if (dvar == 0) return false;
            byte[] v = T5Entities.ReadBytes(dvar + DvarValueOffset, 4);
            if (v == null) return false;
            float value = BitConverter.ToSingle(v, 0);
            if (float.IsNaN(value) || value < 0 || value > 1000) return false;
            float last = m_LastMelee;
            m_LastMelee = value;
            switch (mapId)
            {
                case "zombie_theater": return Math.Abs(value - 120f) < 0.5f;
                case "zombie_cod5_factory": return Math.Abs(value - 130f) < 0.5f;
                case "zombie_cod5_sumpf":
                    // Only the first dog round: 64 until it starts, 100 for
                    // good after; the change itself marks that round.
                    return !float.IsNaN(last) && last < 99f && Math.Abs(value - 100f) < 0.5f;
                default: return false;
            }
        }
    }
}
