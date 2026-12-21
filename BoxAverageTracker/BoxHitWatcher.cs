using System;
using System.Collections.Generic;
using System.Linq;

namespace BoxAverageTracker
{
    // Follows the box without the entity list, from the game's points popups
    // (ScorePopups: the exact price, -950, even if kills land at the same
    // time), whose points changed, and that player's position (_zombiemode_weapons.gsc treasure_chest_think):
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
            Array.Clear(m_Change, 0, 4);
            Array.Clear(m_LastPaid, 0, 4);
            for (int p = 0; p < 4; p++) m_LastPaidAt[p] = DateTime.MinValue;
            for (int p = 0; p < 4; p++) m_ChangedAt[p] = DateTime.MinValue;
            // The learned offset stays: it is the same on every map.
        }

        // Reads every player's points once and returns what happened.
        // gameTime: the game's own clock (ms). Waits are timed on it, so a
        // paused game (solo) doesn't count as time passing.
        // The price, less any points for hits or a kill read in the same tick
        // (10 a hit, up to 130 for a kill). Only a fallback now: the game's
        // own points popup gives the exact price.
        public static bool PaidAbout(int spent, int cost) => spent <= cost && spent >= cost - 130 && (cost - spent) % 10 == 0;

        // Each player's points changes in the last moments, to tell whose
        // popup it is (in co-op every player's popups are on the host).
        private readonly DateTime[] m_ChangedAt = new DateTime[4];
        private readonly int[] m_Kills = new int[4];
        // The last price counted per player, so a popup and Evelyn's rule
        // seeing the same hit (in the same or the next read) count it once.
        private readonly DateTime[] m_LastPaidAt = new DateTime[4];
        private readonly int[] m_LastPaid = new int[4];
        private const double SameEventSeconds = 1.5;
        private readonly int[] m_Change = new int[4];
        private const double ChangeWindowSeconds = 0.6;

        // The player whose points just changed by about this much (a popup's
        // value; hits and kills in the same moment may add up to a few
        // hundred). Solo: the one player. -1 if nobody fits.
        public int WhoChanged(int value, DateTime now)
        {
            int present = 0, only = -1, best = -1, bestDiff = int.MaxValue;
            for (int p = 0; p < 4; p++)
            {
                if (BoxTracker.ReadInt(PointsAddress + p * ClientStride) == 0) continue;
                present++; only = p;
                if ((now - m_ChangedAt[p]).TotalSeconds > ChangeWindowSeconds) continue;
                if (Math.Sign(m_Change[p]) != Math.Sign(value)) continue;
                int diff = Math.Abs(m_Change[p] - value);
                if (diff <= 400 && diff < bestDiff) { best = p; bestDiff = diff; }
            }
            if (best >= 0) return best;
            return present == 1 ? only : -1;
        }

        // gameTime: the game's own clock (ms). Waits are timed on it, so a
        // paused game (solo) doesn't count as time passing.
        // popups: the points popups that appeared this tick (ScorePopups).
        public List<BoxEvent> Tick(string mapId, int gameTime, List<int> popups)
        {
            var events = new List<BoxEvent>();
            var now = PickupWatcher.GameClock(gameTime);
            bool moon = mapId == "zombie_moon";
            var backupHit = new int[4];      // Evelyn's rule's price, 0 if none
            var backupTeddy = new bool[4];
            for (int p = 0; p < 4; p++)
            {
                int points = BoxTracker.ReadInt(PointsAddress + p * ClientStride);
                int kills = BoxTracker.ReadInt(PointsAddress + p * ClientStride + 4);
                if (!m_Known[p])
                {
                    m_Known[p] = true;
                    m_Points[p] = points;
                    m_Kills[p] = kills;
                    continue;
                }
                int delta = points - m_Points[p], killed = kills - m_Kills[p];
                m_Points[p] = points;
                m_Kills[p] = kills;
                // Evelyn's rule (her box counter), kept as a backup for when
                // a popup is missed: 920-950 taken, or 880-900 with one kill,
                // or 10 (Fire Sale); Moon: 600 / 1200. Teddy: exactly 950
                // back with no kill.
                int spent = -delta;
                if ((spent >= 920 && spent <= 950) || (spent >= 880 && spent <= 900 && killed == 1)) backupHit[p] = BoxCost;
                else if (spent == FireSaleCost) backupHit[p] = FireSaleCost;
                else if (moon && (spent == SummonCost || spent == RespinCost)) backupHit[p] = spent;
                if (delta == BoxCost && killed == 0 && !moon) backupTeddy[p] = true;
                if (delta != 0)
                {
                    // Changes close together add up (a hit and its kill).
                    if ((now - m_ChangedAt[p]).TotalSeconds > ChangeWindowSeconds || Math.Sign(delta) != Math.Sign(m_Change[p])) m_Change[p] = 0;
                    m_Change[p] += delta;
                    m_ChangedAt[p] = now;
                }
                var pending = m_Pending[p];
                if (pending != null && (now - pending.At).TotalSeconds > TeddyMaxSeconds) m_Pending[p] = null;
            }

            var counted = new bool[4];
            foreach (int value in popups ?? new List<int>())
            {
                if (value == -SummonCost || value == -BoxCost || value == -FireSaleCost || value == -RespinCost)
                {
                    int p = WhoChanged(value, now);
                    if (p < 0) continue;
                    counted[p] = true;
                    if ((now - m_LastPaidAt[p]).TotalSeconds < SameEventSeconds && m_LastPaid[p] == -value) continue; // the backup already had it
                    m_LastPaidAt[p] = now; m_LastPaid[p] = -value;
                    var pending = m_Pending[p];
                    if (value == -RespinCost)
                    {
                        if (pending != null) { pending.Respun = true; pending.At = now; } // the +950 that may follow is the second re-spin hack
                        continue;
                    }
                    string spot = Locate(mapId, p);
                    if (spot == null) continue; // paid for something else
                    if (value == -SummonCost)
                    {
                        events.Add(new BoxEvent { Kind = Kind.Summon, Player = p, Spot = spot });
                        continue;
                    }
                    bool fireSale = value == -FireSaleCost;
                    events.Add(new BoxEvent { Kind = fireSale ? Kind.FireSaleHit : Kind.Hit, Player = p, Spot = spot });
                    m_Pending[p] = fireSale ? null : new Pending { Spot = spot, At = now };
                }
                else if (value == BoxCost)
                {
                    // The teddy bear's refund, to the player who hit the box.
                    int p = WhoChanged(value, now);
                    if (p < 0 || m_Pending[p] == null)
                        for (int q = 0; q < 4; q++) if (m_Pending[q] != null && !m_Pending[q].Respun) { p = q; break; }
                    if (p < 0) continue;
                    var pending = m_Pending[p];
                    if (pending == null || pending.Respun || (now - pending.At).TotalSeconds < TeddyMinSeconds) continue;
                    events.Add(new BoxEvent { Kind = Kind.Teddy, Player = p, Spot = pending.Spot });
                    m_Pending[p] = null;
                    backupTeddy[p] = false;
                }
            }

            // The backup: Evelyn's rule caught something no popup showed (a
            // popup seen for it in the last moment, or the next, counts once).
            for (int p = 0; p < 4; p++)
            {
                if (backupHit[p] != 0 && !counted[p] && !((now - m_LastPaidAt[p]).TotalSeconds < SameEventSeconds && m_LastPaid[p] == backupHit[p]))
                {
                    m_LastPaidAt[p] = now; m_LastPaid[p] = backupHit[p];
                    var pending = m_Pending[p];
                    if (backupHit[p] == RespinCost) { if (pending != null) { pending.Respun = true; pending.At = now; } continue; }
                    string spot = Locate(mapId, p);
                    if (spot == null) continue;
                    if (backupHit[p] == SummonCost) { events.Add(new BoxEvent { Kind = Kind.Summon, Player = p, Spot = spot }); continue; }
                    bool fireSale = backupHit[p] == FireSaleCost;
                    events.Add(new BoxEvent { Kind = fireSale ? Kind.FireSaleHit : Kind.Hit, Player = p, Spot = spot });
                    m_Pending[p] = fireSale ? null : new Pending { Spot = spot, At = now };
                }
                if (backupTeddy[p] && m_Pending[p] != null && !m_Pending[p].Respun && (now - m_Pending[p].At).TotalSeconds >= TeddyMinSeconds)
                {
                    events.Add(new BoxEvent { Kind = Kind.Teddy, Player = p, Spot = m_Pending[p].Spot });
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
