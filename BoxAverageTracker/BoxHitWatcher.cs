using System;
using System.Collections.Generic;
using System.Linq;

namespace BoxAverageTracker
{
    // Follows the box without the entity list, from what every player's
    // points and position show (_zombiemode_weapons.gsc treasure_chest_think):
    //  - a box hit takes exactly the box's cost (950) from the player who
    //    used it (10 during a fire sale);
    //  - the teddy bear gives that cost back to the same player a few seconds
    //    later (after the weapons stop cycling), and the box leaves; never
    //    during a fire sale.
    // Where: the paying player's position at that moment, matched to the
    // nearest spot in BoxSpotPositions.
    //
    // The player's position is read from their own client data (not the
    // entity list). Its exact place in that block is learned from the hits
    // themselves: at a hit the player stands at a box, so the three numbers in
    // the block that land next to a known box spot are their position. The
    // first hits already agree on the spot; after a couple of hits the one
    // place that keeps matching is used.
    public class BoxHitWatcher
    {
        public const int BoxCost = 950;
        public const int FireSaleCost = 10;

        // Player 1's points; each next player's data is ClientStride later.
        private const int PointsAddress = 0x01C0A6C8;
        private const int ClientStride = 0x1D28;
        // Player 1's client data (one ClientStride long, ending at the points).
        private const int ClientBlock = 0x01C089A0;

        private const double TeddyMinSeconds = 2.0, TeddyMaxSeconds = 12.0;
        private const float SpotDistance = 200f, SpotHeight = 160f;

        // Moon's Hacker (_zombiemode_hackables_box.gsc): summoning the box to
        // an empty spot costs 1200; re-spinning the weapon in the box costs
        // 600, and re-spinning that again gives 950 back (not a teddy bear).
        public const int SummonCost = 1200, RespinCost = 600;

        public enum Kind { Hit, FireSaleHit, Teddy, Summon }

        public struct BoxEvent
        {
            public Kind Kind;
            public int Player;
            public string Spot;
        }

        private class Pending { public string Spot; public DateTime At; public bool Respun; }

        private readonly int[] m_Points = new int[4];
        private readonly bool[] m_Known = new bool[4];
        private readonly Pending[] m_Pending = new Pending[4];
        // Offsets in the client data whose numbers matched the hit's box.
        private readonly Dictionary<int, int> m_Votes = new Dictionary<int, int>();

        public int LearnedOffset => m_Votes.Count == 0 ? -1 : m_Votes.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First().Key;

        // Where the position sits in the client data, once learned (two box
        // hits agreed). Kept in PlayerPosition.txt next to the tracker, so it
        // works from the start next time (it is the same in every game).
        private static readonly string OffsetFile = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PlayerPosition.txt");
        private int m_SavedOffset = -1;

        public BoxHitWatcher()
        {
            try
            {
                if (System.IO.File.Exists(OffsetFile) && int.TryParse(System.IO.File.ReadAllText(OffsetFile).Trim(), out int o) && o >= 0 && o + 12 <= ClientStride)
                {
                    m_Votes[o] = 2;
                    m_SavedOffset = o;
                }
            }
            catch (Exception ex) { Console.WriteLine(ex); }
        }

        private int KnownOffset
        {
            get
            {
                if (m_Votes.Count == 0) return -1;
                var best = m_Votes.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First();
                return best.Value >= 2 ? best.Key : -1;
            }
        }

        // A player's position (feet), once the place is known.
        public bool TryPosition(int player, out float x, out float y, out float z)
        {
            x = y = z = 0;
            int o = KnownOffset;
            if (o < 0) return false;
            byte[] b = T5Entities.ReadBytes(ClientBlock + player * ClientStride + o, 12);
            if (b == null) return false;
            x = BitConverter.ToSingle(b, 0); y = BitConverter.ToSingle(b, 4); z = BitConverter.ToSingle(b, 8);
            return !(float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z)) && !(x == 0 && y == 0);
        }

        // The players in the game (points not 0), with their positions from
        // their own client data, shaped like entities 0-3 so the drop watcher
        // can follow teleports with them. Empty until the position is known.
        public List<T5Entity> PlayerPositions()
        {
            var list = new List<T5Entity>();
            for (int p = 0; p < 4; p++)
            {
                if (BoxTracker.ReadInt(PointsAddress + p * ClientStride) == 0) continue;
                if (!TryPosition(p, out float x, out float y, out float z)) continue;
                list.Add(new T5Entity { Number = p, X = x, Y = y, Z = z, Health = 100 });
            }
            return list;
        }

        private void SaveOffset()
        {
            int o = KnownOffset;
            if (o < 0 || o == m_SavedOffset) return;
            m_SavedOffset = o;
            try { System.IO.File.WriteAllText(OffsetFile, o.ToString()); } catch (Exception ex) { Console.WriteLine(ex); }
        }

        public void Reset()
        {
            Array.Clear(m_Known, 0, 4);
            Array.Clear(m_Pending, 0, 4);
            // The learned offset stays: it is the same on every map.
        }

        // Reads every player's points once and returns what happened.
        public List<BoxEvent> Tick(string mapId)
        {
            var events = new List<BoxEvent>();
            var now = DateTime.UtcNow;
            for (int p = 0; p < 4; p++)
            {
                int points = BoxTracker.ReadInt(PointsAddress + p * ClientStride);
                if (!m_Known[p])
                {
                    m_Known[p] = true;
                    m_Points[p] = points;
                    continue;
                }
                int delta = points - m_Points[p];
                m_Points[p] = points;

                var pending = m_Pending[p];
                if (pending != null && (now - pending.At).TotalSeconds > TeddyMaxSeconds) m_Pending[p] = pending = null;
                if (delta == 0) continue;

                if (delta == -SummonCost)
                {
                    string summoned = Locate(mapId, p);
                    if (summoned != null) events.Add(new BoxEvent { Kind = Kind.Summon, Player = p, Spot = summoned });
                    continue;
                }
                if (delta == -RespinCost && pending != null)
                {
                    pending.Respun = true; // the +950 that may follow is the second re-spin hack
                    pending.At = now;
                    continue;
                }

                if (delta == -BoxCost || delta == -FireSaleCost)
                {
                    string spot = Locate(mapId, p);
                    if (spot == null) continue; // paid for something else
                    bool fireSale = delta == -FireSaleCost;
                    events.Add(new BoxEvent { Kind = fireSale ? Kind.FireSaleHit : Kind.Hit, Player = p, Spot = spot });
                    m_Pending[p] = fireSale ? null : new Pending { Spot = spot, At = now };
                    continue;
                }

                // The teddy bear's refund: the cost back, possibly with a kill
                // or two counted in the same read.
                if (pending != null && !pending.Respun && delta >= BoxCost && delta - BoxCost <= 260 && (delta - BoxCost) % 10 == 0
                    && (now - pending.At).TotalSeconds >= TeddyMinSeconds)
                {
                    events.Add(new BoxEvent { Kind = Kind.Teddy, Player = p, Spot = pending.Spot });
                    m_Pending[p] = null;
                }
            }
            return events;
        }

        // The box spot the player is standing at, from their client data.
        private string Locate(string mapId, int player)
        {
            var spots = BoxSpotPositions.For(mapId);
            if (spots.Count == 0) return null;
            byte[] block = T5Entities.ReadBytes(ClientBlock + player * ClientStride, ClientStride);
            if (block == null) return null;

            // Every place in the block holding three numbers right at a box spot.
            var matches = new Dictionary<int, string>();
            for (int o = 0; o + 12 <= block.Length; o += 4)
            {
                float x = BitConverter.ToSingle(block, o), y = BitConverter.ToSingle(block, o + 4), z = BitConverter.ToSingle(block, o + 8);
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z) || Math.Abs(x) > 50000 || Math.Abs(y) > 50000 || Math.Abs(z) > 50000) continue;
                if (x == 0 && y == 0) continue;
                var s = BoxSpotPositions.Nearest(mapId, x, y, z, SpotDistance, SpotHeight);
                if (s.HasValue) matches[o] = s.Value.Name;
            }
            if (matches.Count == 0) return null;

            // A place that matched at earlier hits decides; else the spot most
            // places agree on.
            string spot = null;
            var learned = m_Votes.Where(kv => kv.Value >= 2 && matches.ContainsKey(kv.Key)).OrderByDescending(kv => kv.Value).Select(kv => kv.Key).ToList();
            if (learned.Count > 0) spot = matches[learned[0]];
            else if (m_Votes.Any(kv => kv.Value >= 2)) return null; // the known place isn't at a box: not a box hit
            else spot = matches.GroupBy(kv => kv.Value).OrderByDescending(g => g.Count()).First().Key;

            foreach (var kv in matches)
            {
                if (kv.Value != spot) continue;
                m_Votes.TryGetValue(kv.Key, out int v);
                m_Votes[kv.Key] = v + 1;
            }
            SaveOffset();
            return spot;
        }
    }
}
