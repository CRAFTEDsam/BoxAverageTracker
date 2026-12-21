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
    // entity list): their playerState origin.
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
        // The player's position (playerState origin) in their client data:
        // gclient + 0x24, just before the velocity at gclient + 0x30 that the
        // game's own getvelocity() reads. gclient[0] is at 0x01C08B40 (the
        // address the game stores in level.clients), 0x1A0 into the block.
        public const int PositionOffset = 0x1A0 + 0x24;
        public int LearnedOffset => PositionOffset;

        // A player's position (feet), once the place is known.
        public bool TryPosition(int player, out float x, out float y, out float z)
        {
            x = y = z = 0;
            int o = PositionOffset;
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


        public void Reset()
        {
            Array.Clear(m_Known, 0, 4);
            Array.Clear(m_Pending, 0, 4);
            // The learned offset stays: it is the same on every map.
        }

        // Reads every player's points once and returns what happened.
        // gameTime: the game's own clock (ms). Waits are timed on it, so a
        // paused game (solo) doesn't count as time passing.
        // The price, less any points for hits or a kill read in the same tick
        // (10 a hit, up to 130 for a kill; seen in the Kino test: 940, 930).
        public static bool PaidAbout(int spent, int cost) => spent <= cost && spent >= cost - 130 && (cost - spent) % 10 == 0;

        public List<BoxEvent> Tick(string mapId, int gameTime)
        {
            var events = new List<BoxEvent>();
            var now = PickupWatcher.GameClock(gameTime);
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

                if (PaidAbout(-delta, BoxCost) || delta == -FireSaleCost)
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
            if (BoxSpotPositions.For(mapId).Count == 0) return null;
            if (!TryPosition(player, out float x, out float y, out float z)) return null;
            var s = BoxSpotPositions.Nearest(mapId, x, y, z, SpotDistance, SpotHeight);
            return s.HasValue ? s.Value.Name : null;
        }
    }
}
