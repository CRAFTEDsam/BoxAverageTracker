using System;
using System.Collections.Generic;
using System.Linq;

namespace BoxAverageTracker
{
    // Debug only (runs with "Debug: log entities" on Call of the Dead).
    //
    // Finds where a shocked ("electrified") zombie is marked in memory. The
    // game sets client flag 2 on the zombie and starts a looping electric
    // sound (zombie_set_electric_buff in _zombiemode_ai_director.gsc), and
    // clears the flag when it dies. Both should show up as a field that
    // switches on and off on many zombies around George.
    //
    // For every living zombie it watches each 4-byte field of its entity
    // (0x34C bytes) and of its AI data (0x400 bytes), counts fields whose
    // bit 2 turns on / off, and fields that go from 0 to the same small
    // value on several zombies, and writes the best candidates to the log
    // every 20 seconds. Read-only, like everything else.
    public class ShockProbe
    {
        private const int EntitySize = 0x34C, ActorSize = 0x400;
        private const int OffsetActor = 0x13C, OffsetInUse = 0xDD, OffsetModel = 0x154;
        private readonly T5NameCache m_Names = new T5NameCache();

        private class Seen { public int Actor; public DateTime First; public byte[] Ent; public byte[] Act; }
        private class Count { public int On, Off, Changes; }

        private readonly Dictionary<int, Seen> m_Last = new Dictionary<int, Seen>();
        private readonly Dictionary<string, Count> m_Bit = new Dictionary<string, Count>();
        private readonly Dictionary<string, int> m_ToValue = new Dictionary<string, int>();
        private DateTime m_LastSummary = DateTime.UtcNow;
        private readonly Action<string> m_Log;

        public ShockProbe(Action<string> log) { m_Log = log; }

        public void Reset()
        {
            m_Last.Clear(); m_Bit.Clear(); m_ToValue.Clear(); m_Names.Clear();
        }

        public void Scan()
        {
            int count = BoxTracker.ReadInt(T5Entities.EntityCountAddress);
            if (count <= 0 || count > T5Entities.MaxEntities) return;
            byte[] block = T5Entities.ReadBytes(T5Entities.EntityListAddress, count * EntitySize);
            if (block == null) return;

            var now = DateTime.UtcNow;
            var alive = new HashSet<int>();
            for (int i = 4; i < count; i++) // 0-3 are the players
            {
                int o = i * EntitySize;
                if (block[o + OffsetInUse] == 0) continue;
                // Zombies by their body model (c_zom_*), not by the AI pointer.
                string model = m_Names.Model(BitConverter.ToUInt16(block, o + OffsetModel));
                if (!model.StartsWith("c_zom_") || model.Contains("george")) continue;
                int actor = BitConverter.ToInt32(block, o + OffsetActor);
                byte[] act = actor != 0 ? T5Entities.ReadBytes(actor, ActorSize) : null;
                if (act == null) act = new byte[ActorSize];
                byte[] ent = new byte[EntitySize];
                Array.Copy(block, o, ent, 0, EntitySize);
                alive.Add(i);

                if (m_Last.TryGetValue(i, out Seen before) && before.Actor == actor)
                {
                    // Skip a zombie's first 2 s: spawning sets lots of fields.
                    if ((now - before.First).TotalSeconds > 2)
                    {
                        Compare("ent", before.Ent, ent);
                        Compare("ai", before.Act, act);
                    }
                    before.Ent = ent; before.Act = act;
                }
                else
                {
                    m_Last[i] = new Seen { Actor = actor, First = now, Ent = ent, Act = act };
                }
            }
            foreach (int gone in m_Last.Keys.Where(k => !alive.Contains(k)).ToList()) m_Last.Remove(gone);

            if ((now - m_LastSummary).TotalSeconds >= 20)
            {
                m_LastSummary = now;
                Summary();
            }
        }

        private void Compare(string region, byte[] a, byte[] b)
        {
            for (int off = 0; off + 4 <= a.Length; off += 4)
            {
                int x = BitConverter.ToInt32(a, off), y = BitConverter.ToInt32(b, off);
                if (x == y) continue;
                string key = region + "+0x" + off.ToString("X3");
                if (!m_Bit.TryGetValue(key, out Count c)) m_Bit[key] = c = new Count();
                c.Changes++;
                if ((x & 4) == 0 && (y & 4) != 0) c.On++;
                if ((x & 4) != 0 && (y & 4) == 0) c.Off++;
                if (x == 0 && y > 0 && y < 0x10000)
                {
                    string vk = key + " 0->" + y;
                    m_ToValue.TryGetValue(vk, out int n);
                    m_ToValue[vk] = n + 1;
                }
            }
        }

        public void Summary()
        {
            var bits = m_Bit.Where(kv => kv.Value.On >= 2 && kv.Value.Changes <= 6 * (kv.Value.On + kv.Value.Off))
                .OrderByDescending(kv => kv.Value.On + kv.Value.Off).Take(12).ToList();
            m_Log("PROBE-SUMMARY bit 2 on/off candidates: " + (bits.Count == 0 ? "none yet" : ""));
            foreach (var kv in bits)
                m_Log("PROBE bit2 " + kv.Key + " on=" + kv.Value.On + " off=" + kv.Value.Off + " changes=" + kv.Value.Changes);
            foreach (var kv in m_ToValue.Where(kv => kv.Value >= 4).OrderByDescending(kv => kv.Value).Take(8))
                m_Log("PROBE set " + kv.Key + " times=" + kv.Value);
        }
    }
}
