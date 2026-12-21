using System;
using System.Collections.Generic;

namespace BoxAverageTracker
{
    // Fixed box spot positions per map, for the version without the entity
    // list: a box hit is placed at the spot nearest the player who paid.
    // Taken once, ahead of time, from the map files (Kino, Der Riese, Moon,
    // Call of the Dead: the box triggers' origins) and from earlier test logs
    // (Ascension, Shangri-La: the box next to each spot's rubble marker).
    // Nothing here is read from the game while it runs.
    // Still missing: Five, Verruckt, Shi No Numa (to be recorded by walking
    // to each box). Nacht has one box that never moves.
    public static class BoxSpotPositions
    {
        public struct Spot
        {
            public readonly string Name;
            public readonly float X, Y, Z;
            public Spot(string name, float x, float y, float z) { Name = name; X = x; Y = y; Z = z; }
        }

        private static readonly Dictionary<string, Spot[]> Spots = new Dictionary<string, Spot[]>
        {
            { "zombie_theater", new[] {
                new Spot("Mule",            901,  -620, 357),   // start_chest
                new Spot("Fire Trap",     -1288,  -635, 117),   // crematorium_chest
                new Spot("Alley",         -1500,   226,  53),   // alleyway_chest
                new Spot("Speed",          1657,   714,  21),   // dining_chest
                new Spot("Hell Room",     -1385,  1016, 204),   // control_chest
                new Spot("Dressing Room",  1343,  1313,  21),   // dressing_chest
                new Spot("Stage",             1,  1842,  21),   // stage_chest
                new Spot("Theater",          49,   136,  39),   // theater_chest
                new Spot("Spawn",            -1,  -775, 285) } }, // foyer_chest
            { "zombie_cod5_factory", new[] {
                new Spot("Power",           572, -1553,  96),   // start_chest
                new Spot("Hallway",         657,  -365, 101),   // chest4
                new Spot("Thompson",      -1030, -1422,  96),   // chest5
                new Spot("Catwalk",          11, -2450, 303),   // chest3
                new Spot("Type 100",      -1233, -1542, 221),   // chest2
                new Spot("MP40",           1177,   957, 212) } }, // chest1
            { "zombie_moon", new[] {
                new Spot("Power",          -101,  2412, -535),  // start_chest
                new Spot("Biodome",        -461,  8474,   34),  // forest_chest
                new Spot("Mule",           1215,  4154,  -32),  // tower_east_chest
                new Spot("Spawn",          -175,  -195,   29) } }, // bridge_chest
            { "zombie_coast", new[] {
                new Spot("Stam",            -78,  2827,  39),   // lagoon_chest
                new Spot("PHD",            -665,   809, 524),   // residence_chest
                new Spot("Spawn",         -2054,   700,  46),   // beach_chest
                new Spot("Power",          -551,  -958, 497),   // shiphouse_chest
                new Spot("Lighthouse",      138,  1609, 891),   // lighthouse_chest
                new Spot("Mule",           2222, -2718, 348) } }, // start_chest
            { "zombie_cosmodrome", new[] {
                new Spot("Power",          -469,  1486, 236),   // start_chest
                new Spot("PHD",           -2006,  2119, -54),   // base_entry_chest
                new Spot("Mule",            -95,  1477,  36),   // chest1
                new Spot("Spawn",          -632,   586, -473),  // chest2
                new Spot("Speed",          1399,  1244, 362),   // chest5
                new Spot("PaP",            1215,  1650, -323),  // chest6
                new Spot("Stam",            680,  -317, -151),  // storage_area_chest
                new Spot("Clays",           470, -1926, -120) } }, // warehouse_lander_chest
            // Five: where the player stood using each box in the test log
            // (the box itself is a step in front).
            { "zombie_pentagon", new[] {
                new Spot("Pig Room",       -480,  4829, -713),
                new Spot("Morgue",        -1330,  4940, -713),
                new Spot("Bowie Knife",   -1120,  3605, -713),
                new Spot("QR",             -645,  2894,   16),
                new Spot("MPL",            -470,  2112,   16),
                new Spot("War Room",       -943,  1754, -512) } },
            // Verrückt and Shi No Numa: where the player stood using each box
            // in the test log.
            { "zombie_cod5_asylum", new[] {
                new Spot("Power",          -575,  -200,  226),
                new Spot("STG",            -195,  -475,  226),
                new Spot("Thompson",        950,   824,   64),
                new Spot("Jug Side",       1138,  -740,   64),
                new Spot("Double Tap",      960,  -293,  226) } },
            { "zombie_cod5_sumpf", new[] {
                new Spot("Thompson",       9673,   519, -661),
                new Spot("Drop Down",     10365,  1024, -528),
                new Spot("Comm Room",      7681, -1651, -680),
                new Spot("Fishing Hut",    8193,  3365, -665),
                new Spot("Doctor's Quarters", 11736, 3361, -656),
                new Spot("Storage",       12761, -1412, -647) } },
            { "zombie_temple", new[] {
                new Spot("AK",             1215,  -988, -382),  // caves1_chest
                new Spot("Waterfall",     -1789, -1768, -473),  // bridge_chest
                new Spot("Power",           -28,  -582, -325),  // power_chest
                new Spot("Spawn",            -2, -1260,  14) } }, // blender_chest
        };

        public static bool Known(string mapId) => mapId != null && Spots.ContainsKey(mapId);

        public static IReadOnlyList<Spot> For(string mapId) =>
            mapId != null && Spots.TryGetValue(mapId, out Spot[] s) ? s : Array.Empty<Spot>();

        // The spot nearest (x, y, z) within maxDistance (horizontal, with a
        // generous height window), or null.
        public static Spot? Nearest(string mapId, float x, float y, float z, float maxDistance = 200f, float maxHeight = 160f)
        {
            Spot? best = null;
            float bestD = maxDistance * maxDistance;
            foreach (var s in For(mapId))
            {
                if (Math.Abs(s.Z - z) > maxHeight) continue;
                float d = (s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y);
                if (d <= bestD) { bestD = d; best = s; }
            }
            return best;
        }
    }
}
