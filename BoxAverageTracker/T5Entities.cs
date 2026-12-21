using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BoxAverageTracker
{
    // One server entity as read from Black Ops 1 memory.
    public struct T5Entity
    {
        public int Number;
        public ushort ModelIndex;
        public ushort ClassnameId;
        public bool Hidden;
        public float X, Y, Z;
        public int ActorPointer; // non-zero for AI (zombies, dogs, George)
        public ushort NoteworthyId; // script_noteworthy (map-placed entities)
        public ushort TargetnameId; // targetname (map-placed entities)
        public int Health;          // health (entity field table: +0x184)
        public int ClientFlags;     // script client flags (setclientflag): bit n = flag n, +0xB4
        public int LoopSound;       // looping sound (playloopsound), +0xB0
    }

    // Reads the server entity list of Black Ops 1 (the build detected by
    // T5.IsGame) from outside the game, the same way the rest of the tracker
    // reads points and weapons. Nothing is written to the game.
    //
    // All addresses were taken from BlackOps.exe (the build whose 4 bytes at
    // 0x401337 are 1952329748):
    //   G_Spawn        0x4BF260 : entity count at 0x1C0314C, entity size 0x34C
    //   G_InitGentity  0x56AC90 : entity list at 0x1A796F8, inUse byte +0xDD,
    //                             classname script string +0x15C
    //   G_SetModel     0x59A7E0 : model index (ushort) +0x154
    //   G_SetOrigin             : current origin (3 floats) +0x11C
    //   hide / show methods     : bit 0x20 of the dword at +0x4
    //   setclientflag  0x8063C0 : actor pointer +0x13C (actor client flags at actor +0xE4)
    //   entity field table 0xA556CC : script_noteworthy +0x160, targetname +0x164 (script strings)
    //   G_ModelIndex   0x4294B0 : model names in configstrings 0x5F4+, stored
    //                             as script string ids (ushort table at 0x27F7EB6)
    //   SL_ConvertToString 0x43CF90 : text at [0x3067C00] + id * 16 + 4
    //
    // These are server-side structures: in co-op they are filled in on the
    // host's PC. Partners get the host's view through the tracker link.
    public static class T5Entities
    {
        public const int EntityListAddress = 0x01A796F8;
        public const int EntitySize = 0x34C;
        public const int MaxEntities = 1024;
        public const int EntityCountAddress = 0x01C0314C;

        private const int OffsetNumber = 0x000;
        private const int OffsetFlags = 0x004;
        private const int OffsetInUse = 0x0DD;
        private const int OffsetOrigin = 0x11C;
        private const int OffsetModelIndex = 0x154;
        private const int OffsetClassname = 0x15C;
        private const int OffsetActor = 0x13C;
        private const int OffsetNoteworthy = 0x160;
        private const int OffsetTargetname = 0x164;
        private const int OffsetHealth = 0x184;
        // Found with the shock probe on Call of the Dead: values 2 (facial
        // anim, flag 1), 4 (electrified, flag 2), 1 (flinger, flag 0)...
        private const int OffsetClientFlags = 0xB4;
        private const int HiddenFlag = 0x20;

        private const int ConfigStringTable = 0x027F7EB6;
        private const int ModelConfigStringBase = 0x5F3;
        private const int MaxModels = 0x200;
        private const int ScriptStringBufferPointer = 0x03067C00;
        private const int ScriptStringStride = 16;
        private const int ScriptStringTextOffset = 4;

        [DllImport("kernel32.dll")]
        private static extern bool ReadProcessMemory(int hProcess, int lpBaseAddress, byte[] lpBuffer, int dwSize, ref int lpNumberOfBytesRead);

        private static int Handle => (int)(BoxTracker.m_ProcessHandle ?? IntPtr.Zero);

        public static byte[] ReadBytes(int address, int size)
        {
            if (!MemoryRules.Allowed(address, size)) return null;
            var buffer = new byte[size];
            int read = 0;
            if (!ReadProcessMemory(Handle, address, buffer, size, ref read) || read != size)
            {
                return null;
            }
            return buffer;
        }

        // This version never reads the entity list or the name lists
        // (MemoryRules refuses them anyway): no entities, no names.
        public static List<T5Entity> ReadEntities() => null;

        public static string ScriptString(ushort id) => "";

        public static string ModelName(int modelIndex) => "";
    }

    // Reads the round number from the chalk counter on screen (server hud
    // elements), from outside the game, without looking up any names.
    //   HudElem_Alloc 0x504390 : 1024 elements at 0x1A565A8, 0x84 bytes each,
    //                            type byte +0x6E (0 = free, 2 = value, 4 = material)
    //   SetValue      0x7DE390 : value (float) +0x3C
    //   SetShader     0x7DE580 : material index (byte) +0x72
    //   hudelem fields table   : fontScale (float) +0x0C
    // _zombiemode.gsc: the two chalk elements are made with fontScale 32
    // (create_chalk_hud), which nothing else on screen uses, and show
    // (chalk_one_up): rounds 1-5 "hud_chalk_<round>" in the first; 6-10
    // "hud_chalk_5" in the first and "hud_chalk_<round-5>" in the second;
    // 11+ the number itself (SetValue). hud_chalk_1..5 are precached one
    // after another, so their material numbers run in order: the round is
    // worked out from the numbers alone (base = hud_chalk_1's number).
    //   6-10: round = 10 + second - first (no base needed)
    //   1-5:  round = first - base + 1, base learned at round 1 (game start),
    //         from rounds 6-10 (base = first - 4), or from the last round.
    public static class T5Round
    {
        private const int HudElemAddress = 0x01A565A8;
        private const int HudElemSize = 0x84;
        private const int HudElemCount = 1024;
        private const int OffsetType = 0x6E;
        private const int OffsetFontScale = 0x0C;
        private const int OffsetValue = 0x3C;
        private const int OffsetMaterial = 0x72;
        private const int OffsetAlpha = 0x1B, OffsetFromAlpha = 0x1F; // color and fade-from color alpha
        private const int TypeValue = 2;
        private const int TypeMaterial = 4;

        // Perk icons can't be told apart without their names: not read here.
        public static bool PerkIconSeen => false;
        public static bool QuickReviveIconSeen => false;

        private static string s_Map;
        private static int s_Base = -1, s_LastRound, s_LastFirst = -1;

        // The base is the same every time a map loads, so it is kept in
        // RoundChalk.txt next to the tracker: a tracker opened mid-game in
        // rounds 1-5 then still knows the round. A saved base that doesn't
        // fit (round outside 1-5) is dropped and learned again.
        private static readonly string BaseFile = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RoundChalk.txt");

        public static void Reset(string mapId)
        {
            s_Map = mapId;
            s_Base = LoadBase(mapId);
            s_LastRound = 0;
            s_LastFirst = -1;
        }

        private static int LoadBase(string mapId)
        {
            try
            {
                if (mapId == null || !System.IO.File.Exists(BaseFile)) return -1;
                foreach (string line in System.IO.File.ReadAllLines(BaseFile))
                {
                    var f = line.Split('\t');
                    if (f.Length == 2 && f[0] == mapId && int.TryParse(f[1], out int b) && b >= 0) return b;
                }
            }
            catch (Exception ex) { Console.WriteLine(ex); }
            return -1;
        }

        private static void SaveBase(string mapId, int b)
        {
            try
            {
                var lines = new List<string>();
                if (System.IO.File.Exists(BaseFile))
                    foreach (string line in System.IO.File.ReadAllLines(BaseFile))
                        if (!line.StartsWith(mapId + "\t")) lines.Add(line);
                lines.Add(mapId + "\t" + b);
                System.IO.File.WriteAllLines(BaseFile, lines);
            }
            catch (Exception ex) { Console.WriteLine(ex); }
        }

        private static int s_SavedBase = -2;

        private static void Learned(int b)
        {
            if (b < 0) return; // a picture number can't be below 0
            s_Base = b;
            if (b != s_SavedBase && s_Map != null) { s_SavedBase = b; SaveBase(s_Map, b); }
        }

        // 0 when the round can't be read. atGameStart: the game has only just
        // begun, so a single chalk mark is round 1.
        public static int Read(string mapId, bool atGameStart)
        {
            if (mapId != s_Map) Reset(mapId);
            byte[] block = T5Entities.ReadBytes(HudElemAddress, HudElemSize * HudElemCount);
            if (block == null) return 0;

            var chalk = new List<int>(); // material numbers, in element order
            for (int i = 0; i < HudElemCount; i++)
            {
                int o = i * HudElemSize;
                byte type = block[o + OffsetType];
                if (type != TypeValue && type != TypeMaterial) continue;
                if (Math.Abs(BitConverter.ToSingle(block, o + OffsetFontScale) - 32f) > 0.5f) continue;
                // Not shown yet (the game makes both chalk marks hidden, with
                // the first mark's picture, before the first round shows; read
                // then, two equal marks would look like round 10).
                if (block[o + OffsetAlpha] == 0 && block[o + OffsetFromAlpha] == 0) continue;
                if (type == TypeValue)
                {
                    float value = BitConverter.ToSingle(block, o + OffsetValue);
                    if (value >= 11 && value < 100000) return Remember((int)Math.Round(value), -1);
                    continue;
                }
                chalk.Add(block[o + OffsetMaterial]);
            }

            if (chalk.Count >= 2)
            {
                int first = chalk[0], second = chalk[1];
                int round = 10 + second - first;
                // Rounds 6-10: the first mark is the 5th picture.
                if (s_Base >= 0 && first != s_Base + 4) return 0;
                if (round >= 6 && round <= 10 && first - 4 >= 0)
                {
                    if (s_Base != first - 4) Learned(first - 4);
                    return Remember(round, first);
                }
                return 0;
            }
            if (chalk.Count == 1)
            {
                int m = chalk[0];
                // The first mark of a game watched from its start is round 1
                // (unless a base is already saved: the strat tester can start
                // on another round).
                if (atGameStart && s_Base < 0 && s_LastRound == 0) Learned(m);
                // Last round known and the mark moved on by one: count it.
                if (s_Base < 0 && s_LastRound >= 1 && s_LastRound <= 4 && s_LastFirst >= 0 && m == s_LastFirst + 1) Learned(m - s_LastRound);
                if (s_Base >= 0)
                {
                    int round = m - s_Base + 1;
                    if (round >= 1 && round <= 5) return Remember(round, m);
                    s_Base = -1; // didn't fit: learn it again
                }
            }
            return 0;
        }

        private static int Remember(int round, int first)
        {
            s_LastRound = round;
            s_LastFirst = first;
            return round;
        }

        // Material names come from the config strings: not read in this version.
        public static string MaterialName(int index) => "";
    }

    // Caches model and class names for the current map.
    public class T5NameCache
    {
        private readonly Dictionary<int, string> m_Models = new Dictionary<int, string>();
        private readonly Dictionary<int, string> m_Classnames = new Dictionary<int, string>();
        private readonly Dictionary<int, string> m_Materials = new Dictionary<int, string>();

        public void Clear()
        {
            m_Models.Clear();
            m_Classnames.Clear();
            m_Materials.Clear();
        }

        public string Material(int index)
        {
            if (!m_Materials.TryGetValue(index, out string name) || name.Length == 0)
            {
                name = T5Round.MaterialName(index);
                m_Materials[index] = name;
            }
            return name;
        }

        public string Model(int index)
        {
            if (!m_Models.TryGetValue(index, out string name) || name.Length == 0)
            {
                name = T5Entities.ModelName(index);
                m_Models[index] = name;
            }
            return name;
        }

        public string Classname(ushort id)
        {
            if (!m_Classnames.TryGetValue(id, out string name) || name.Length == 0)
            {
                name = T5Entities.ScriptString(id);
                m_Classnames[id] = name;
            }
            return name;
        }
    }

    // Test logger: writes what the entity reader sees, so the addresses can
    // be checked against a real game and box spots can be named per map.
    // Logs script_model entities only (powerups, box pieces, rubble, ...):
    // when they appear, disappear, change model, or are hidden / shown.
    public class T5EntityLogger : IDisposable
    {
        private readonly StreamWriter m_Writer;
        private readonly T5NameCache m_Names = new T5NameCache();
        private readonly Dictionary<int, T5Entity> m_Last = new Dictionary<int, T5Entity>();
        private readonly Dictionary<int, T5Entity> m_LastMoveLogged = new Dictionary<int, T5Entity>();
        private string m_MapId = null;

        public int EventCount { get; private set; }
        public string FilePath { get; }

        public T5EntityLogger(string folder)
        {
            FilePath = Path.Combine(folder, "EntityLog_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".txt");
            m_Writer = new StreamWriter(FilePath, false, Encoding.UTF8) { AutoFlush = true };
            m_Writer.WriteLine("BoxAverageTracker entity log (test build). Times are game time in ms.");
        }

        public void Dispose()
        {
            m_Writer.Dispose();
        }

        private int m_LastTime = -1;

        public void Scan(string mapId, int gameTime)
        {
            // A new map load or restart (game time goes back): model indexes
            // change, so the names must be read again.
            bool restarted = gameTime < m_LastTime;
            m_LastTime = gameTime;
            if (mapId != m_MapId || restarted)
            {
                m_MapId = mapId;
                m_Names.Clear();
                m_Last.Clear();
                m_LastMoveLogged.Clear();
                Write(gameTime, "MAP " + mapId);
                WriteModelList(gameTime);
            }

            var entities = T5Entities.ReadEntities();
            if (entities == null)
            {
                return;
            }

            var seen = new HashSet<int>();
            foreach (var ent in entities)
            {
                if (m_Names.Classname(ent.ClassnameId) != "script_model"
                    && m_Names.Model(ent.ModelIndex).IndexOf("quantum", StringComparison.OrdinalIgnoreCase) < 0
                    && (ent.TargetnameId == 0 || m_Names.Classname(ent.TargetnameId) != "ent_metal_door"))
                {
                    continue; // script models, plus Moon's QED in flight
                }

                seen.Add(ent.Number);
                if (!m_Last.TryGetValue(ent.Number, out T5Entity before))
                {
                    Write(gameTime, "SPAWN " + Describe(ent));
                }
                else if (before.ModelIndex != ent.ModelIndex)
                {
                    Write(gameTime, "MODEL " + Describe(ent) + " was=" + m_Names.Model(before.ModelIndex));
                }
                else if (before.Hidden != ent.Hidden)
                {
                    Write(gameTime, (ent.Hidden ? "HIDE " : "SHOW ") + Describe(ent));
                }
                else if (m_Names.Model(ent.ModelIndex).StartsWith("zombie_vending_packapunch"))
                {
                    // Pack-a-Punch moves (Call of the Dead): log every 100 units.
                    if (!m_LastMoveLogged.TryGetValue(ent.Number, out T5Entity logged)
                        || Math.Abs(logged.X - ent.X) + Math.Abs(logged.Y - ent.Y) + Math.Abs(logged.Z - ent.Z) > 100)
                    {
                        Write(gameTime, "MOVE " + Describe(ent));
                        m_LastMoveLogged[ent.Number] = ent;
                    }
                }
                m_Last[ent.Number] = ent;
            }

            var gone = new List<int>();
            foreach (var kv in m_Last)
            {
                if (!seen.Contains(kv.Key))
                {
                    gone.Add(kv.Key);
                }
            }
            foreach (int number in gone)
            {
                Write(gameTime, "GONE " + Describe(m_Last[number]));
                m_Last.Remove(number);
            }
        }

        private void WriteModelList(int gameTime)
        {
            var sb = new StringBuilder("MODELS");
            for (int i = 1; i < 0x200; i++)
            {
                string name = m_Names.Model(i);
                if (name.Length > 0)
                {
                    sb.Append(' ').Append(i).Append('=').Append(name);
                }
            }
            Write(gameTime, sb.ToString());
        }

        private string Describe(T5Entity ent)
        {
            string text = string.Format(CultureInfo.InvariantCulture,
                "ent={0} model={1} hidden={2} at=({3:0},{4:0},{5:0})",
                ent.Number, m_Names.Model(ent.ModelIndex), ent.Hidden ? 1 : 0, ent.X, ent.Y, ent.Z);
            if (ent.NoteworthyId != 0)
            {
                text += " noteworthy=" + m_Names.Classname(ent.NoteworthyId);
            }
            if (ent.TargetnameId != 0)
            {
                text += " targetname=" + m_Names.Classname(ent.TargetnameId);
            }
            return text;
        }

        private readonly object m_WriteLock = new object();

        private void Write(int gameTime, string text)
        {
            lock (m_WriteLock)
            {
                m_Writer.WriteLine(gameTime.ToString(CultureInfo.InvariantCulture) + " " + text);
                EventCount++;
            }
        }

        // Events from elsewhere in the app (shocked zombies on Call of the Dead).
        public void Note(int gameTime, string text) => Write(gameTime, text);
    }
}
