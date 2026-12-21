using System;
using System.Collections.Generic;

namespace BoxAverageTracker
{
    // Box hits and teddy bears for the box averages and weapon counts
    // (Evelyn's counter). On Black Ops 1 the game's own points popup decides
    // (ScorePopups: -950 for a hit, -10 in a Fire Sale, +950 for a teddy
    // bear, and Moon's -600 / -1200, which her rule counts as hits too),
    // exact even when kills land in the same moment. Her rule stays as the
    // backup: whichever sees a hit first counts it, and the other seeing the
    // same hit a moment later doesn't count it again.
    public class BoxCountPopups
    {
        private readonly ScorePopups m_Popups = new ScorePopups();
        private readonly int[] m_LastHitAt = { int.MinValue / 2, int.MinValue / 2, int.MinValue / 2, int.MinValue / 2 };
        private readonly int[] m_LastTeddyAt = { int.MinValue / 2, int.MinValue / 2, int.MinValue / 2, int.MinValue / 2 };
        private readonly int[] m_LastChange = new int[4];
        private readonly int[] m_LastChangeAt = { int.MinValue / 2, int.MinValue / 2, int.MinValue / 2, int.MinValue / 2 };
        private const int SameEventMs = 1500, ChangeWindowMs = 600;

        public void Reset()
        {
            m_Popups.Reset();
            for (int p = 0; p < 4; p++) { m_LastHitAt[p] = m_LastTeddyAt[p] = m_LastChangeAt[p] = int.MinValue / 2; m_LastChange[p] = 0; }
        }

        // prev / now: each player's points before and now. ruleHit /
        // ruleTeddy: Evelyn's rule, per player (changed in place to the
        // combined answer). time: game time (ms).
        public void Combine(bool readPopups, string mapId, int[] prev, int[] now, bool[] ruleHit, bool[] ruleTeddy, int time)
        {
            if (time < Max(m_LastChangeAt)) Reset(); // new game
            for (int p = 0; p < 4; p++)
            {
                int d = now[p] - prev[p];
                if (d == 0) continue;
                if (time - m_LastChangeAt[p] > ChangeWindowMs || Math.Sign(d) != Math.Sign(m_LastChange[p])) m_LastChange[p] = 0;
                m_LastChange[p] += d;
                m_LastChangeAt[p] = time;
            }

            var popupHit = new bool[4];
            var popupTeddy = new bool[4];
            if (readPopups)
            {
                m_Popups.Scan();
                bool moon = mapId == "zombie_moon";
                foreach (int v in m_Popups.New)
                {
                    bool hit = v == -950 || v == -10 || (moon && (v == -600 || v == -1200));
                    bool teddy = v == 950 && !moon;
                    if (!hit && !teddy) continue;
                    int p = Who(v, now, time);
                    if (p < 0) continue;
                    if (hit) popupHit[p] = true; else popupTeddy[p] = true;
                }
            }

            for (int p = 0; p < 4; p++)
            {
                bool hit = popupHit[p] || ruleHit[p];
                ruleHit[p] = hit && time - m_LastHitAt[p] > SameEventMs;
                if (hit) m_LastHitAt[p] = time;
                bool teddy = popupTeddy[p] || ruleTeddy[p];
                ruleTeddy[p] = teddy && time - m_LastTeddyAt[p] > SameEventMs;
                if (teddy) m_LastTeddyAt[p] = time;
            }
        }

        // The player whose points just changed by about the popup's value;
        // with one player in the game, that player.
        private int Who(int value, int[] points, int time)
        {
            int present = 0, only = -1, best = -1, bestDiff = int.MaxValue;
            for (int p = 0; p < 4; p++)
            {
                if (points[p] == 0) continue;
                present++; only = p;
                if (time - m_LastChangeAt[p] > ChangeWindowMs || Math.Sign(m_LastChange[p]) != Math.Sign(value)) continue;
                int diff = Math.Abs(m_LastChange[p] - value);
                if (diff <= 400 && diff < bestDiff) { best = p; bestDiff = diff; }
            }
            return best >= 0 ? best : present == 1 ? only : -1;
        }

        private static int Max(int[] a) { int m = int.MinValue; foreach (int x in a) if (x > m) m = x; return m; }
    }
}
