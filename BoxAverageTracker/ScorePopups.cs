using System;
using System.Collections.Generic;

namespace BoxAverageTracker
{
    // The game's own points popups: every time a player's points change, a
    // small number (fontScale 8, value = the exact change, e.g. -950, +950,
    // -2500, +10) appears next to their score (_zombiemode_score.gsc). A
    // purchase's popup shows its exact price even when kills or hits land in
    // the same moment (the Kino test: points fell by 930 or 940 for a box
    // hit, but the popup said -950). Read raw from the HUD, like the chalk.
    public class ScorePopups
    {
        private const int HudElemAddress = 0x01A565A8, HudElemSize = 0x84, HudElemCount = 1024;
        private const int OffsetType = 0x6E, OffsetFontScale = 0x0C, OffsetValue = 0x3C, OffsetStart = 0x30;
        private const byte TypeValue = 2;

        private readonly Dictionary<int, long> m_Seen = new Dictionary<int, long>();
        private bool m_First = true;

        // Values of the popups that appeared since the last call.
        public List<int> New { get; } = new List<int>();

        public void Reset()
        {
            m_Seen.Clear();
            m_First = true;
            New.Clear();
        }

        public void Scan()
        {
            New.Clear();
            byte[] block = T5Entities.ReadBytes(HudElemAddress, HudElemSize * HudElemCount);
            if (block == null) return;
            var now = new HashSet<int>();
            for (int i = 0; i < HudElemCount; i++)
            {
                int o = i * HudElemSize;
                if (block[o + OffsetType] != TypeValue) continue;
                if (Math.Abs(BitConverter.ToSingle(block, o + OffsetFontScale) - 8f) > 0.01f) continue;
                float v = BitConverter.ToSingle(block, o + OffsetValue);
                if (float.IsNaN(v) || Math.Abs(v) > 100000) continue;
                int value = (int)Math.Round(v);
                // An element is reused for later popups: its value and start
                // time together say whether this is a new one.
                long sig = ((long)BitConverter.ToInt32(block, o + OffsetStart) << 32) ^ (uint)value;
                now.Add(i);
                if (m_Seen.TryGetValue(i, out long old) && old == sig) continue;
                m_Seen[i] = sig;
                if (!m_First) New.Add(value);
            }
            foreach (int i in new List<int>(m_Seen.Keys)) if (!now.Contains(i)) m_Seen.Remove(i);
            m_First = false;
        }
    }
}
