using System;
using System.Collections.Generic;
using System.Globalization;

namespace BoxAverageTracker
{
    // Call of the Dead: where the lighthouse beam can't be seen. Built from
    // walked recordings (tools/blind-areas): the map is cut into Cell-sized
    // squares, and each blind square holds the height ranges that are blind
    // there (each walked floor, from half a player below it to 2.5 players
    // above it, cut off at the floor above). A player counts as inside when
    // their feet are in a blind square and within one of its ranges.
    public static partial class CotdBlindGrid
    {
        private static readonly Dictionary<long, int[]> Cells = Load();

        public static bool HasData => Cells.Count > 0;

        public static bool Contains(float x, float y, float z)
        {
            int cx = (int)Math.Floor(x / Cell), cy = (int)Math.Floor(y / Cell);
            if (!Cells.TryGetValue(Key(cx, cy), out int[] ranges)) return false;
            for (int i = 0; i + 1 < ranges.Length; i += 2)
            {
                if (z >= ranges[i] && z <= ranges[i + 1]) return true;
            }
            return false;
        }

        private static long Key(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;

        // "cy:cx0-cx1=z0~z1/z0~z1;..."
        private static Dictionary<long, int[]> Load()
        {
            var cells = new Dictionary<long, int[]>();
            try
            {
                var inv = CultureInfo.InvariantCulture;
                foreach (string run in Data.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int colon = run.IndexOf(':'), eq = run.IndexOf('=');
                    int cy = int.Parse(run.Substring(0, colon), inv);
                    string xs = run.Substring(colon + 1, eq - colon - 1);
                    int dash = xs.IndexOf('-', 1); // a negative start has its own '-'
                    int cx0 = int.Parse(xs.Substring(0, dash), inv), cx1 = int.Parse(xs.Substring(dash + 1), inv);
                    var ranges = new List<int>();
                    foreach (string r in run.Substring(eq + 1).Split('/'))
                    {
                        int t = r.IndexOf('~');
                        ranges.Add(int.Parse(r.Substring(0, t), inv));
                        ranges.Add(int.Parse(r.Substring(t + 1), inv));
                    }
                    int[] arr = ranges.ToArray();
                    for (int cx = cx0; cx <= cx1; cx++) cells[Key(cx, cy)] = arr;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex); // bad data: fall back to the distance rule
                cells.Clear();
            }
            return cells;
        }
    }
}
