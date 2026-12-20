namespace BoxAverageTracker
{
    // Competitive rules for this version: the tracker must never read the
    // entity list (g_entities and its count), the name lists (config
    // strings, script strings) or the level's objectives. Every memory read goes through Allowed, and a
    // read that touches any of these is refused (it returns nothing), so no
    // code path can use them, even by mistake.
    public static class MemoryRules
    {
        private static readonly int[][] Banned =
        {
            new[] { 0x01A796F8, 0x01A796F8 + 1024 * 0x34C }, // entity list (1024 x 0x34C)
            new[] { 0x01C0314C, 0x01C0314C + 4 },             // entity count
            new[] { 0x027F7EB6, 0x027F7EB6 + 0x8000 },        // config string table
            new[] { 0x03067C00, 0x03067C00 + 4 },             // script string buffer pointer
            new[] { 0x01C0418C, 0x01C0418C + 32 * 0x30 },     // objectives (32 x 0x30)
        };

        public static bool Allowed(int address, int size)
        {
            long start = (uint)address, end = start + (size > 0 ? size : 1);
            foreach (var r in Banned)
            {
                if (start < (uint)r[1] && end > (uint)r[0]) return false;
            }
            return true;
        }
    }
}
