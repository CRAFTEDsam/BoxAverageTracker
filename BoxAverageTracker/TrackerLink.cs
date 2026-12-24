using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace BoxAverageTracker
{
    // Linked trackers (like LiveSplit linked timers).
    //
    // One player hosts: their tracker shares what it shows on screen. A co-op
    // partner connects with the host's IP (e.g. a Radmin / ZeroTier / Hamachi
    // VPN address) and their tracker shows the host's numbers instead of its
    // own. A partner can also click what the host's tracker shows (drop icons,
    // the George max question and - / +, Moon's drops left, the drop history,
    // Finish setup): each click is sent to the host as one of the commands
    // below, the host's tracker does it, and the result reaches everyone.
    // Only these commands are accepted, each checked, and nothing ever
    // touches the game.
    //
    // Protocol (plain text, UTF-8, one item per line):
    //   partner -> host : "BAT-LINK 1 <link code>"
    //   host -> partner : "OK" or "DENIED"
    //   host -> partner : "SNAP", then "key=value" lines, then "END"
    //                     (sent on every change, and every 2 s as keep-alive)
    //   partner -> host : "ANSWER george <question id>" or "ANSWER cycle <question id>"
    //   partner -> host : "SETUP finished" or "SETUP notfinished"
    //   partner -> host : "DO <action> [<value> [<value>]]" (see HostDo)
    public partial class MainWindow
    {
        private enum LinkMode { Off, Host, Partner }

        private const int LinkDefaultPort = 47115;
        private const int LinkMaxPartners = 3;
        private const int LinkMaxLineLength = 16384;
        private const string LinkHello = "BAT-LINK 1";

        private LinkMode m_LinkMode = LinkMode.Off;
        private int m_LinkPort = LinkDefaultPort;
        private string m_LinkHostAddress = "";
        private string m_LinkCode = "";

        private TcpListener m_LinkListener;
        private readonly List<TcpClient> m_LinkPartners = new List<TcpClient>();
        private readonly object m_LinkLock = new object();
        private TcpClient m_LinkHostConnection;
        private CancellationTokenSource m_LinkCancel;

        // Partner mode with a live connection: local tracking pauses and the
        // window shows the host's numbers.
        private volatile bool m_LinkReceiving = false;
        // Set when partner mode ends, so the tracking loop re-reads the game
        // before counting again (avoids counting the jump as box hits).
        private volatile bool m_LinkResyncTracking = false;

        public static DependencyProperty LinkStatusStringProperty = DependencyProperty.Register("LinkStatusString", typeof(string), typeof(MainWindow), new PropertyMetadata(""));

        public string LinkStatusString
        {
            get => Dispatcher.Invoke(() => (string)GetValue(LinkStatusStringProperty));
            set => Dispatcher.Invoke(() => SetValue(LinkStatusStringProperty, value));
        }

        private bool IsShowingHostData => m_LinkMode == LinkMode.Partner && m_LinkReceiving;

        // ------------------------------------------------------------------
        // Menu
        // ------------------------------------------------------------------
        private void LinkHostClick(object sender, RoutedEventArgs e)
        {
            StopLink();
            StartHosting();
        }

        private void LinkSetCodeClick(object sender, RoutedEventArgs e)
        {
            string code = Microsoft.VisualBasic.Interaction.InputBox(
                "Link code. The host and partners must use the same code.\n" +
                "Leave empty for no code (anyone who can reach your IP and port could view your tracker).",
                "Link code", m_LinkCode);

            m_LinkCode = (code ?? "").Trim();
            SaveApplicationConfig();

            if (m_LinkMode == LinkMode.Host)
            {
                StopLink();
                StartHosting();
            }
        }

        private void LinkConnectClick(object sender, RoutedEventArgs e)
        {
            string address = Microsoft.VisualBasic.Interaction.InputBox(
                "Host's IP address (for example their Radmin / ZeroTier / Hamachi IP).\n" +
                "Add :port if the host changed it (default " + LinkDefaultPort + ").",
                "Connect to host", m_LinkHostAddress);

            if (string.IsNullOrWhiteSpace(address))
            {
                return;
            }

            m_LinkHostAddress = address.Trim();
            StopLink();
            StartPartner();
            SaveApplicationConfig();
        }

        private void LinkDisconnectClick(object sender, RoutedEventArgs e)
        {
            StopLink();
        }

        // ------------------------------------------------------------------
        // Config (called from LoadApplicationConfig / SaveApplicationConfig)
        // ------------------------------------------------------------------
        private void LoadLinkConfig(string[] fileText)
        {
            m_LinkHostAddress = GetConfigValue(fileText, "LinkHostAddress", "");
            m_LinkCode = GetConfigValue(fileText, "LinkCode", "");
            if (!int.TryParse(GetConfigValue(fileText, "LinkPort", LinkDefaultPort.ToString()), out m_LinkPort)
                || m_LinkPort < 1 || m_LinkPort > 65535)
            {
                m_LinkPort = LinkDefaultPort;
            }
        }

        private void SaveLinkConfig(StringWriter toWrite)
        {
            toWrite.WriteLine("LinkHostAddress=" + m_LinkHostAddress);
            toWrite.WriteLine("LinkCode=" + m_LinkCode);
            toWrite.WriteLine("LinkPort=" + m_LinkPort);
        }

        // ------------------------------------------------------------------
        // Start / stop
        // ------------------------------------------------------------------
        private void StopLink()
        {
            m_LinkCancel?.Cancel();
            m_LinkCancel = null;

            try { m_LinkListener?.Stop(); } catch { }
            m_LinkListener = null;

            lock (m_LinkLock)
            {
                foreach (var partner in m_LinkPartners)
                {
                    try { partner.Close(); } catch { }
                }
                m_LinkPartners.Clear();
            }

            try { m_LinkHostConnection?.Close(); } catch { }
            m_LinkHostConnection = null;

            if (m_LinkMode == LinkMode.Partner)
            {
                EndShowingHostData();
            }

            m_LinkMode = LinkMode.Off;
            LinkStatusString = "";
        }

        private void StartHosting()
        {
            try
            {
                m_LinkListener = new TcpListener(IPAddress.Any, m_LinkPort);
                m_LinkListener.Start();
            }
            catch (Exception ex)
            {
                LinkStatusString = "Link: cannot host (" + ex.Message + ")";
                m_LinkListener = null;
                return;
            }

            m_LinkMode = LinkMode.Host;
            m_LinkCancel = new CancellationTokenSource();
            var token = m_LinkCancel.Token;
            var listener = m_LinkListener;
            UpdateHostStatus();

            StartBackground(() => HostAcceptLoop(listener, token));
            StartBackground(() => HostBroadcastLoop(token));
        }

        private void StartPartner()
        {
            m_LinkMode = LinkMode.Partner;
            m_LinkCancel = new CancellationTokenSource();
            var token = m_LinkCancel.Token;
            LinkStatusString = "Linking...";
            StartBackground(() => PartnerLoop(token));
        }

        private static void StartBackground(ThreadStart work)
        {
            new Thread(work) { IsBackground = true }.Start();
        }

        // ------------------------------------------------------------------
        // Host side
        // ------------------------------------------------------------------
        private void HostAcceptLoop(TcpListener listener, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = listener.AcceptTcpClient();
                }
                catch
                {
                    return; // listener stopped
                }

                StartBackground(() => HostHandshake(client, token));
            }
        }

        private void HostHandshake(TcpClient client, CancellationToken token)
        {
            try
            {
                client.ReceiveTimeout = 5000;
                client.SendTimeout = 5000;
                client.NoDelay = true;

                var stream = client.GetStream();
                string hello = ReadLimitedLine(stream);
                string expected = LinkHello + " " + m_LinkCode;

                bool full;
                lock (m_LinkLock) full = m_LinkPartners.Count >= LinkMaxPartners;

                if (token.IsCancellationRequested || hello == null || hello != expected || full)
                {
                    WriteLine(stream, "DENIED");
                    client.Close();
                    return;
                }

                WriteLine(stream, "OK");
                client.ReceiveTimeout = 0;

                lock (m_LinkLock) m_LinkPartners.Add(client);
                StartBackground(() => HostReadPartner(client, token));
                m_LinkLastSnapshot = null; // send a full snapshot right away
                UpdateHostStatus();
            }
            catch
            {
                try { client.Close(); } catch { }
            }
        }

        private string m_LinkLastSnapshot = null;

        // Lines from a connected partner: only George max answers count.
        private void HostReadPartner(TcpClient client, CancellationToken token)
        {
            try
            {
                var stream = client.GetStream();
                while (!token.IsCancellationRequested)
                {
                    string line = ReadLimitedLine(stream);
                    if (line == null) return;
                    var parts = line.Split(' ');
                    if (parts.Length == 2 && parts[0] == "SETUP" && (parts[1] == "finished" || parts[1] == "notfinished"))
                    {
                        SetupFinished = parts[1] == "finished";
                        continue;
                    }
                    if (parts[0] == "DO" && parts.Length >= 2 && parts.Length <= 4)
                    {
                        // One bad click must not end listening to this partner.
                        try { HostDo(parts.Skip(1).ToArray()); }
                        catch (Exception ex) { Console.WriteLine(ex); }
                        continue;
                    }
                    if (parts.Length != 3 || parts[0] != "ANSWER") continue;
                    if (parts[1] != "george" && parts[1] != "cycle") continue;
                    if (!long.TryParse(parts[2], out _)) continue;
                    AnswerShockedMaxFromPartner(parts[1] == "george", parts[2]);
                }
            }
            catch { }
        }

        // Host: a click a partner made on the host's numbers. Every value is
        // checked; anything else is ignored.
        private void HostDo(string[] a)
        {
            if (m_LinkMode != LinkMode.Host) return;
            bool Delta(string v, out int d) => int.TryParse(v, out d) && (d == 1 || d == -1);
            bool Index(string v, out int i) => int.TryParse(v, out i) && i >= 0 && i < 100000;
            bool Powerup(string v) { lock (m_DropsLock) return m_Drops.Cycle.Pool.Contains(v); }
            switch (a[0])
            {
                case "dropseen": if (a.Length == 2 && Powerup(a[1])) MarkDropSeen(a[1]); break;
                case "dropremove": if (a.Length == 2 && Powerup(a[1])) RemoveDropClicked(a[1]); break;
                case "dropsleft": if (a.Length == 2 && Delta(a[1], out int dl)) AdjustDropsLeft(dl); break;
                case "george": if (a.Length == 2 && Delta(a[1], out int g)) ShiftGeorgeRound(g); break;
                case "special": if (a.Length == 1) ToggleSpecialRound(); break;
                case "specialshift": if (a.Length == 2 && Delta(a[1], out int ss)) ShiftSpecialRound(ss); break;
                case "histremove": if (a.Length == 2 && Index(a[1], out int hr)) FixHistory(w => w.RemoveHistory(hr)); break;
                case "histgeorge": if (a.Length == 2 && m_CycleMapId == "zombie_coast" && Index(a[1], out int hg)) FixHistory(w => w.MarkGeorgeHistory(hg)); break;
                case "histinsert": if (a.Length == 3 && Index(a[1], out int hi) && Powerup(a[2])) FixHistory(w => w.InsertHistory(hi, a[2])); break;
            }
        }

        // Partner: send one click to the host.
        private void SendToHost(string line)
        {
            var client = m_LinkHostConnection;
            if (client == null) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                try { lock (m_LinkSendLock) WriteLine(client.GetStream(), line); }
                catch { }
            });
        }

        // Partner: set the host's "Setup finished" (the button flips it).
        private void SendSetupToHost(bool finished)
        {
            var client = m_LinkHostConnection;
            if (client == null) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    lock (m_LinkSendLock) WriteLine(client.GetStream(), "SETUP " + (finished ? "finished" : "notfinished"));
                }
                catch { }
            });
        }

        // Partner: send an answer to the host's open question.
        private readonly object m_LinkSendLock = new object();
        private void SendAnswerToHost(bool george, string questionId)
        {
            var client = m_LinkHostConnection;
            if (client == null || string.IsNullOrEmpty(questionId)) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    lock (m_LinkSendLock) WriteLine(client.GetStream(), "ANSWER " + (george ? "george" : "cycle") + " " + questionId);
                }
                catch { }
            });
        }

        private void HostBroadcastLoop(CancellationToken token)
        {
            DateTime lastSent = DateTime.MinValue;

            while (!token.IsCancellationRequested)
            {
                Thread.Sleep(200);

                bool anyPartners;
                lock (m_LinkLock) anyPartners = m_LinkPartners.Count > 0;
                if (!anyPartners)
                {
                    continue;
                }

                string snapshot;
                try
                {
                    snapshot = BuildSnapshot();
                }
                catch
                {
                    continue;
                }

                bool changed = snapshot != m_LinkLastSnapshot;
                if (!changed && (DateTime.UtcNow - lastSent).TotalSeconds < 2)
                {
                    continue;
                }

                byte[] payload = Encoding.UTF8.GetBytes("SNAP\n" + snapshot + "END\n");
                List<TcpClient> partners;
                lock (m_LinkLock) partners = m_LinkPartners.ToList();

                foreach (var partner in partners)
                {
                    try
                    {
                        partner.GetStream().Write(payload, 0, payload.Length);
                    }
                    catch
                    {
                        lock (m_LinkLock) m_LinkPartners.Remove(partner);
                        try { partner.Close(); } catch { }
                        UpdateHostStatus();
                    }
                }

                m_LinkLastSnapshot = snapshot;
                lastSent = DateTime.UtcNow;
            }
        }

        private void UpdateHostStatus()
        {
            int count;
            lock (m_LinkLock) count = m_LinkPartners.Count;
            LinkStatusString = "Linked to " + count + (count == 1 ? " Partner" : " Partners");
        }

        // Everything shown on screen. Add new panels here to share them.
        private string BuildSnapshot()
        {
            var sb = new StringBuilder();
            Dispatcher.Invoke(() =>
            {
                Add(sb, "map", SelectedMap);
                Add(sb, "game_bo1", IsBo1 ? "1" : "0");
                Add(sb, "box_hits", BoxHitsCount.ToString(CultureInfo.InvariantCulture));
                Add(sb, "setup_finished", (bool)GetValue(SetupFinishedProperty) ? "1" : "0");
                Add(sb, "current_box", CurrentBoxHitsCount.ToString(CultureInfo.InvariantCulture));
                Add(sb, "last_box", LastBoxHitsCount.ToString(CultureInfo.InvariantCulture));
                Add(sb, "current_trade", CurrentTradeHitsCount.ToString(CultureInfo.InvariantCulture));
                Add(sb, "last_trade", LastTradeHitsCount.ToString(CultureInfo.InvariantCulture));
                Add(sb, "total_trades", TotalTradesCount.ToString(CultureInfo.InvariantCulture));
                Add(sb, "best_trades", (string)GetValue(BestTradesStringProperty));
                Add(sb, "worst_trades", (string)GetValue(WorstTradesStringProperty));

                var averages = (ObservableCollection<KeyValuePair<string, float>>)GetValue(WeaponAveragesProperty);
                foreach (var kv in averages)
                {
                    Add(sb, "avg." + kv.Key, kv.Value.ToString("R", CultureInfo.InvariantCulture));
                }

                AddBoxCycleToSnapshot((key, value) => Add(sb, key, value));
                AddDropCycleToSnapshot((key, value) => Add(sb, key, value));
            });
            return sb.ToString();
        }

        private static void Add(StringBuilder sb, string key, string value)
        {
            sb.Append(Clean(key)).Append('=').Append(Clean(value)).Append('\n');
        }

        private static string Clean(string s)
        {
            return (s ?? "").Replace("\r", " ").Replace("\n", " ").Replace("=", " ");
        }

        // ------------------------------------------------------------------
        // Partner side
        // ------------------------------------------------------------------
        private void PartnerLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    ParseHostAddress(m_LinkHostAddress, out string host, out int port);

                    using (var client = new TcpClient())
                    {
                        m_LinkHostConnection = client;
                        var connect = client.ConnectAsync(host, port);
                        if (!connect.Wait(5000) || !client.Connected)
                        {
                            throw new IOException("no answer from " + host + ":" + port);
                        }

                        client.NoDelay = true;
                        client.ReceiveTimeout = 10000; // host sends at least every 2 s
                        var stream = client.GetStream();

                        WriteLine(stream, LinkHello + " " + m_LinkCode);
                        string answer = ReadLimitedLine(stream);
                        if (answer != "OK")
                        {
                            LinkStatusString = "Link: refused by host (wrong code or host full)";
                            StopLinkFromBackground(token);
                            return;
                        }

                        LinkStatusString = "Linked to host";
                        BeginShowingHostData();

                        while (!token.IsCancellationRequested)
                        {
                            string line = ReadLimitedLine(stream);
                            if (line == null)
                            {
                                throw new IOException("host closed the link");
                            }
                            if (line != "SNAP")
                            {
                                continue;
                            }

                            var values = new Dictionary<string, string>();
                            var averages = new List<KeyValuePair<string, float>>();
                            while ((line = ReadLimitedLine(stream)) != null && line != "END")
                            {
                                int eq = line.IndexOf('=');
                                if (eq <= 0) continue;
                                string key = line.Substring(0, eq);
                                string value = line.Substring(eq + 1);

                                if (key.StartsWith("avg."))
                                {
                                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float avg))
                                    {
                                        averages.Add(new KeyValuePair<string, float>(key.Substring(4), avg));
                                    }
                                }
                                else
                                {
                                    values[key] = value;
                                }
                            }

                            if (line == null)
                            {
                                throw new IOException("host closed the link");
                            }

                            ApplySnapshot(values, averages);
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }

                    // Lost the host: go back to our own numbers until it is back.
                    EndShowingHostData();
                    LinkStatusString = "Link lost, retrying...";
                    token.WaitHandle.WaitOne(3000);
                }
                finally
                {
                    m_LinkHostConnection = null;
                }
            }
        }

        private void StopLinkFromBackground(CancellationToken token)
        {
            EndShowingHostData();
            m_LinkMode = LinkMode.Off;
            m_LinkCancel?.Cancel();
        }

        // The partner's own numbers, saved when the host's data first
        // replaces them and put back when the link ends.
        private Dictionary<string, object> m_LinkLocalBackup = null;

        private void BeginShowingHostData()
        {
            Dispatcher.Invoke(() =>
            {
                if (m_LinkLocalBackup != null) return;
                m_LinkLocalBackup = new Dictionary<string, object>
                {
                    { "box_hits", BoxHitsCount },
                    { "setup_finished", (bool)GetValue(SetupFinishedProperty) },
                    { "current_box", CurrentBoxHitsCount },
                    { "last_box", LastBoxHitsCount },
                    { "current_trade", CurrentTradeHitsCount },
                    { "last_trade", LastTradeHitsCount },
                    { "total_trades", TotalTradesCount },
                };
            });
            m_LinkReceiving = true;
        }

        private void EndShowingHostData()
        {
            bool wasReceiving = m_LinkReceiving;
            m_LinkReceiving = false;
            if (!wasReceiving) return;

            // Our tracking loop paused while linked; make it re-read the game
            // before counting again so the gap is not counted as box hits.
            m_LinkResyncTracking = true;
            m_BoxCycleShown = null; // redraw our own box and drop cycles
            m_DropCycleShown = null;

            Dispatcher.Invoke(() =>
            {
                var backup = m_LinkLocalBackup;
                m_LinkLocalBackup = null;
                IsBo1 = m_OwnGameIsBo1;
                if (backup == null) return;

                BoxHitsCount = (int)backup["box_hits"];
                SetValue(SetupFinishedProperty, (bool)backup["setup_finished"]);
                CurrentBoxHitsCount = (int)backup["current_box"];
                LastBoxHitsCount = (int)backup["last_box"];
                CurrentTradeHitsCount = (int)backup["current_trade"];
                LastTradeHitsCount = (int)backup["last_trade"];
                TotalTradesCount = (int)backup["total_trades"];
                UpdateTradesStrings();
                RefreshWeaponAverages();
            });
        }

        private void ApplySnapshot(Dictionary<string, string> values, List<KeyValuePair<string, float>> averages)
        {
            int Int(string key) => values.TryGetValue(key, out string v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;
            string Str(string key) => values.TryGetValue(key, out string v) ? v : "";

            Dispatcher.Invoke(() =>
            {
                if (!m_LinkReceiving) return;

                if (values.ContainsKey("game_bo1")) IsBo1 = Str("game_bo1") == "1";
                BoxHitsCount = Int("box_hits");
                if (values.ContainsKey("setup_finished")) SetValue(SetupFinishedProperty, Str("setup_finished") == "1");
                CurrentBoxHitsCount = Int("current_box");
                LastBoxHitsCount = Int("last_box");
                CurrentTradeHitsCount = Int("current_trade");
                LastTradeHitsCount = Int("last_trade");
                TotalTradesCount = Int("total_trades");
                SetValue(BestTradesStringProperty, Str("best_trades"));
                SetValue(WorstTradesStringProperty, Str("worst_trades"));
                SetValue(WeaponAveragesProperty, new ObservableCollection<KeyValuePair<string, float>>(averages));
                ApplyBoxCycleFromSnapshot(values);
                ApplyDropCycleFromSnapshot(values);
            });
        }

        private static void ParseHostAddress(string text, out string host, out int port)
        {
            host = (text ?? "").Trim();
            port = LinkDefaultPort;

            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf(':') == colon && int.TryParse(host.Substring(colon + 1), out int p) && p > 0 && p <= 65535)
            {
                port = p;
                host = host.Substring(0, colon);
            }

            if (host.Length == 0)
            {
                throw new IOException("no host address set");
            }
        }

        // ------------------------------------------------------------------
        // Line I/O with a size limit
        // ------------------------------------------------------------------
        private static void WriteLine(NetworkStream stream, string line)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
            stream.Write(bytes, 0, bytes.Length);
        }

        // Returns null at end of stream. Throws on over-long lines.
        private static string ReadLimitedLine(NetworkStream stream)
        {
            var bytes = new List<byte>(64);
            while (true)
            {
                int b = stream.ReadByte();
                if (b < 0)
                {
                    return bytes.Count == 0 ? null : Encoding.UTF8.GetString(bytes.ToArray());
                }
                if (b == '\n')
                {
                    return Encoding.UTF8.GetString(bytes.ToArray()).TrimEnd('\r');
                }
                if (bytes.Count >= LinkMaxLineLength)
                {
                    throw new IOException("line too long");
                }
                bytes.Add((byte)b);
            }
        }
    }
}
