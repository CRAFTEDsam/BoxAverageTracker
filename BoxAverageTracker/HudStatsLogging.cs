using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace BoxAverageTracker
{
    // "Debug: log HUD, points and ammo (BO1)": a test logger for the version
    // without the entity list. It reads only the raw HUD elements, the
    // players' points / kills / ammo, and a block of player 1's client data
    // (to find where the player's position is kept). Nothing from the entity
    // list, the config strings or the script strings: HUD elements are logged
    // as raw bytes, never looked up by name. Writes HudLog_<time>.txt.
    public partial class MainWindow
    {
        private volatile bool m_HudLogging;

        private void TrackerLog(string text) => m_HudLogger?.Tracker(BoxTracker.currentGame?.TimeCount ?? 0, text);
        private HudStatsLogger m_HudLogger;

        // Debug: type what just happened (e.g. "picked up max ammo") into the HUD log.
        private void HudNoteClick(object sender, RoutedEventArgs e)
        {
            var logger = m_HudLogger;
            if (logger == null) { System.Windows.Forms.MessageBox.Show("Turn on the HUD log first.", "HUD log note"); return; }
            string text = Microsoft.VisualBasic.Interaction.InputBox("What just happened? (for example: picked up max ammo)", "HUD log note", "");
            if (!string.IsNullOrWhiteSpace(text)) logger.Note(BoxTracker.currentGame?.TimeCount ?? 0, text.Trim());
        }

        private void ToggleHudLogging(object sender, RoutedEventArgs e)
        {
            bool enable = sender is MenuItem item && item.IsChecked;
            if (enable == m_HudLogging) return;
            m_HudLogging = enable;
            if (enable) new Thread(HudLoggingLoop) { IsBackground = true }.Start();
            else EntityLogStatus = "";
        }

        private void HudLoggingLoop()
        {
            HudStatsLogger logger = null;
            try
            {
                logger = new HudStatsLogger(AppDomain.CurrentDomain.BaseDirectory);
                m_HudLogger = logger;
                while (m_HudLogging)
                {
                    Thread.Sleep(50);
                    var process = BoxTracker.m_BlackOpsProcess;
                    if (process == null || process.HasExited || !(BoxTracker.currentGame is T5))
                    {
                        EntityLogStatus = "HUD log: waiting for Black Ops 1";
                        continue;
                    }
                    var game = BoxTracker.currentGame;
                    string mapId = game.MapId;
                    if (string.IsNullOrEmpty(mapId) || mapId == "frontend") continue;
                    logger.Scan(mapId, game.TimeCount);
                    EntityLogStatus = "HUD log: " + logger.LineCount + " lines -> " + Path.GetFileName(logger.FilePath)
                        + " · tracker reads round " + (m_Round > 0 ? m_Round.ToString() : "?");
                }
            }
            catch (Exception ex)
            {
                EntityLogStatus = "HUD log stopped: " + ex.Message;
                m_HudLogging = false;
            }
            finally
            {
                m_HudLogger = null;
                logger?.Dispose();
            }
        }
    }

    public class HudStatsLogger : IDisposable
    {
        private const int HudElemAddress = 0x01A565A8;
        private const int HudElemSize = 0x84;
        private const int HudElemCount = 1024;
        private const int OffsetType = 0x6E;
        private const int OffsetFontScale = 0x0C;
        private const int OffsetValue = 0x3C;
        private const int OffsetMaterial = 0x72;

        // Player 1's points; each next player's data is ClientStride later.
        private const int PointsAddress = 0x01C0A6C8;
        private const int ClientStride = 0x1D28;
        // Player 1's weapons and ammo (T5.cs slots): 0x01C08E80 - 0x01C08F40.
        private const int AmmoBlock = 0x01C08E80, AmmoBlockSize = 0xC0;
        // Start of player 1's client data (its playerState, with the
        // position, starts somewhere in here).
        // Only the player's position (x, y, z) from their own client data:
        // nothing else of it is read (b2.wtf T5 rules: no reading health).
        private const int PositionAddress = 0x01C089A0 + 0x1C4, PositionSize = 12;

        private readonly object m_WriteLock = new object();
        private readonly StreamWriter m_Writer;
        private readonly Dictionary<int, byte[]> m_Hud = new Dictionary<int, byte[]>();
        private readonly Dictionary<int, int> m_HudLoggedAt = new Dictionary<int, int>();
        private readonly int[] m_Points = new int[4], m_Kills = new int[4];
        private readonly byte[][] m_Ammo = new byte[4][];
        private byte[] m_Client;
        private int m_ClientLoggedAt = -1000000;
        private string m_Map;
        private int m_TimeLoggedAt = -1000000, m_LastScanTime;

        public int LineCount { get; private set; }
        public string FilePath { get; }

        public HudStatsLogger(string folder)
        {
            FilePath = Path.Combine(folder, "HudLog_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".txt");
            m_Writer = new StreamWriter(FilePath, false, Encoding.UTF8) { AutoFlush = true };
            Line(0, "T5CT HUD / points / ammo log (no entity list). Times are game time in ms.");
        }

        private void Line(int time, string text)
        {
            lock (m_WriteLock)
            {
                m_Writer.WriteLine(time.ToString(CultureInfo.InvariantCulture) + "\t" + text);
                LineCount++;
            }
        }

        // A note typed by the player (what just happened), to line up with the log.
        public void Note(int time, string text) => Line(time, "NOTE\t" + text);
        // What the tracker itself worked out (round, box events, Max Ammo...).
        public void Tracker(int time, string text) => Line(time, "TRACKER\t" + text);

        public void Scan(string mapId, int time)
        {
            // A new game (the clock starts again): restart the log's timers.
            if (time < m_LastScanTime)
            {
                m_ClientLoggedAt = m_ScreenLoggedAt = m_TimeLoggedAt = -1000000;
                m_HudLoggedAt.Clear();
                Line(time, "RESTART");
            }
            m_LastScanTime = time;
            if (mapId != m_Map)
            {
                m_Map = mapId;
                m_Hud.Clear();
                Line(time, "MAP\t" + mapId);
            }

            if (time - m_TimeLoggedAt >= 10000 || time < m_TimeLoggedAt)
            {
                m_TimeLoggedAt = time;
                Line(time, "TIME\tframes=" + BoxTracker.ReadInt(0x01C0488C) + "\tlevel.time=" + BoxTracker.ReadInt(0x01C04890));
            }
            ScanHud(time);
            ScanPlayers(time);
            ScanClient(time);
            ScanScreen(time);
        }

        private void ScanHud(int time)
        {
            byte[] block = T5Entities.ReadBytes(HudElemAddress, HudElemSize * HudElemCount);
            if (block == null) return;
            var inv = CultureInfo.InvariantCulture;
            var seen = new HashSet<int>();
            for (int i = 0; i < HudElemCount; i++)
            {
                int o = i * HudElemSize;
                byte type = block[o + OffsetType];
                if (type == 0) continue;
                seen.Add(i);
                var bytes = new byte[HudElemSize];
                Array.Copy(block, o, bytes, 0, HudElemSize);
                bool isNew = !m_Hud.TryGetValue(i, out byte[] old);
                if (!isNew && Same(old, bytes)) continue;
                // At most 5 lines a second for one element (fades change it every frame).
                if (!isNew && m_HudLoggedAt.TryGetValue(i, out int at) && time - at < 200) continue;
                m_Hud[i] = bytes;
                m_HudLoggedAt[i] = time;
                Line(time, string.Format(inv, "{0}\t{1}\ttype={2}\tmatindex={3}\tscale={4:0.###}\tvalue={5:0.###}\t{6}",
                    isNew ? "HUD+" : "HUD~", i, type, block[o + OffsetMaterial],
                    BitConverter.ToSingle(block, o + OffsetFontScale), BitConverter.ToSingle(block, o + OffsetValue), Hex(bytes)));
            }
            foreach (int i in new List<int>(m_Hud.Keys))
            {
                if (seen.Contains(i)) continue;
                m_Hud.Remove(i);
                Line(time, "HUD-\t" + i);
            }
        }

        private void ScanPlayers(int time)
        {
            for (int p = 0; p < 4; p++)
            {
                byte[] stats = T5Entities.ReadBytes(PointsAddress + p * ClientStride, 8);
                if (stats == null) continue;
                int points = BitConverter.ToInt32(stats, 0), kills = BitConverter.ToInt32(stats, 4);
                if (points != m_Points[p] || kills != m_Kills[p])
                {
                    Line(time, "PTS\tplayer " + (p + 1) + "\tpoints=" + points + " (" + (points - m_Points[p]).ToString("+0;-0;0") + ")\tkills=" + kills + " (" + (kills - m_Kills[p]).ToString("+0;-0;0") + ")");
                    m_Points[p] = points; m_Kills[p] = kills;
                }
                byte[] ammo = T5Entities.ReadBytes(AmmoBlock + p * ClientStride, AmmoBlockSize);
                if (ammo != null && (m_Ammo[p] == null || !Same(m_Ammo[p], ammo)))
                {
                    m_Ammo[p] = ammo;
                    Line(time, "AMMO\tplayer " + (p + 1) + "\t" + Hex(ammo));
                }
            }
        }

        private void ScanClient(int time)
        {
            if (time - m_ClientLoggedAt < 250) return;
            byte[] client = T5Entities.ReadBytes(PositionAddress, PositionSize);
            if (client == null || (m_Client != null && Same(m_Client, client))) return;
            m_Client = client;
            m_ClientLoggedAt = time;
            Line(time, "POS\t" + BitConverter.ToSingle(client, 0).ToString("0", CultureInfo.InvariantCulture) + " " + BitConverter.ToSingle(client, 4).ToString("0", CultureInfo.InvariantCulture) + " " + BitConverter.ToSingle(client, 8).ToString("0", CultureInfo.InvariantCulture));
        }

        // The host's screen state, to check the special-round signals: the
        // renderer's fog (SpecialRoundSignals), the ai_meleeRange setting,
        // and the client's naked vision set (cg + 3 * 0x2A0 + 0xC90A8).
        private byte[] m_Fog;
        private string m_VisionName;
        private float m_Melee = float.NaN;
        private int m_Buttons = int.MinValue, m_Perks = int.MinValue;
        private int m_ScreenLoggedAt = -1000000;

        private void ScanScreen(int time)
        {
            if (time - m_ScreenLoggedAt < 250) return;
            m_ScreenLoggedAt = time;
            byte[] fog = T5Entities.ReadBytes(0x0396E664, 0x194);
            if (fog != null && (m_Fog == null || !Same(m_Fog, fog)))
            {
                m_Fog = fog;
                var sb = new StringBuilder();
                for (int o = 0x50; o < 0xA0; o += 4) sb.Append(BitConverter.ToSingle(fog, o).ToString("0.######", CultureInfo.InvariantCulture)).Append(' ');
                Line(time, "FOG\t" + sb.ToString().Trim() + "\t" + Convert.ToBase64String(fog));
            }
            int dvar = BoxTracker.ReadInt(0x01BF13CC);
            byte[] mv = dvar != 0 ? T5Entities.ReadBytes(dvar + 0x18, 4) : null;
            if (mv != null)
            {
                float melee = BitConverter.ToSingle(mv, 0);
                if (!(melee == m_Melee)) { m_Melee = melee; Line(time, "MELEE\t" + melee.ToString("0.##", CultureInfo.InvariantCulture)); }
            }
            int perks = BoxTracker.ReadInt(0x01C08B40 + 0x4FC);
            if (perks != m_Perks) { m_Perks = perks; Line(time, "PERKS\t" + perks.ToString("X8") + " (2 bits each; Quick Revive = bits 16-17)"); }
            int held = BoxTracker.ReadInt(0x01C08B40 + 0x1C2C), pressed = BoxTracker.ReadInt(0x01C08B40 + 0x1C14);
            if (held != m_Buttons) { m_Buttons = held; Line(time, "BUTTONS\theld=" + held.ToString("X8") + "\tpressed=" + pressed.ToString("X8")); }
            int cg = BoxTracker.ReadInt(0x02FF5354);
            // The vision set's values (no name is kept): the one showing and
            // the one blended to (visionset function: cg + 0xC7668 / 0xC90A8),
            // to find Five's thief round vision.
            byte[] vis = cg != 0 ? T5Entities.ReadBytes(cg + 0xC7668, 0x2A0) : null;
            byte[] vis0 = cg != 0 ? T5Entities.ReadBytes(cg + 0xC90A8, 0x2A0) : null;
            string visKey = (vis == null ? "" : Convert.ToBase64String(vis)) + "|" + (vis0 == null ? "" : Convert.ToBase64String(vis0));
            if (visKey != m_VisionName)
            {
                m_VisionName = visKey;
                Line(time, "VISION\t" + visKey);
            }
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static string Hex(byte[] b) => BitConverter.ToString(b).Replace("-", "");

        public void Dispose() { lock (m_WriteLock) m_Writer.Dispose(); }
    }
}
