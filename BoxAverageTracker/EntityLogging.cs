using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace BoxAverageTracker
{
    // "Debug: log entities (BO1)" menu toggle. Runs T5EntityLogger in the
    // background while Black Ops 1 is connected and shows a status line.
    public partial class MainWindow
    {
        public static DependencyProperty EntityLogStatusProperty = DependencyProperty.Register("EntityLogStatus", typeof(string), typeof(MainWindow), new PropertyMetadata(""));

        public string EntityLogStatus
        {
            get => Dispatcher.Invoke(() => (string)GetValue(EntityLogStatusProperty));
            set => Dispatcher.Invoke(() => SetValue(EntityLogStatusProperty, value));
        }

        private volatile bool m_EntityLogging = false;

        private void ToggleEntityLogging(object sender, RoutedEventArgs e)
        {
            bool enable = sender is MenuItem item && item.IsChecked;
            if (enable == m_EntityLogging)
            {
                return;
            }

            m_EntityLogging = enable;
            if (enable)
            {
                new Thread(EntityLoggingLoop) { IsBackground = true }.Start();
            }
            else
            {
                EntityLogStatus = "";
            }
        }

        private void EntityLoggingLoop()
        {
            T5EntityLogger logger = null;
            try
            {
                logger = new T5EntityLogger(Directory.GetCurrentDirectory());
                var log = logger;
                DropWatcher.ShockLog = text => log.Note(BoxTracker.currentGame?.TimeCount ?? 0, text);
                EntityLogStatus = "Entity log: waiting for Black Ops 1";

                while (m_EntityLogging)
                {
                    Thread.Sleep(100);

                    var process = BoxTracker.m_BlackOpsProcess;
                    if (process == null || process.HasExited || !(BoxTracker.currentGame is T5))
                    {
                        EntityLogStatus = "Entity log: waiting for Black Ops 1";
                        continue;
                    }

                    var game = BoxTracker.currentGame;
                    string mapId = game.MapId;
                    if (string.IsNullOrEmpty(mapId) || mapId == "frontend")
                    {
                        continue;
                    }

                    logger.Scan(mapId, game.TimeCount);
                    EntityLogStatus = "Entity log: " + logger.EventCount + " lines -> " + Path.GetFileName(logger.FilePath);
                }
            }
            catch (Exception ex)
            {
                EntityLogStatus = "Entity log stopped: " + ex.Message;
                m_EntityLogging = false;
            }
            finally
            {
                DropWatcher.ShockLog = null;
                logger?.Dispose();
            }
        }

        // Debug: write every player's position, with a name you type, to
        // PositionLog.txt next to the tracker (to map out areas).
        private void SavePositionClick(object sender, RoutedEventArgs e)
        {
            var entities = (BoxTracker.m_BlackOpsProcess != null && BoxTracker.currentGame is T5) ? T5Entities.ReadEntities() : null;
            var players = entities?.Where(x => x.Number < 4).ToList();
            if (players == null || players.Count == 0)
            {
                System.Windows.Forms.MessageBox.Show("Black Ops 1 isn't running (or no players found).", "Save my position");
                return;
            }
            string label = Microsoft.VisualBasic.Interaction.InputBox("Name this point (for example: ship inside, corner 1):", "Save my position", "");
            if (label == null) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string map = BoxTracker.currentGame?.MapId ?? "?";
            var lines = players.Select(p => string.Format(inv, "{0:yyyy-MM-dd HH:mm:ss}\t{1}\t{2}\tplayer {3}\t{4:0}\t{5:0}\t{6:0}", DateTime.Now, map, label, p.Number + 1, p.X, p.Y, p.Z));
            File.AppendAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PositionLog.txt"), lines);
            EntityLogStatus = "Saved position: " + label;
        }

        // Debug: record a walked area. First click asks for a name and starts
        // writing every player's position (every 0.1 s, when it has moved) to
        // AreaRecording.txt next to the tracker; walk along the walls and over
        // the whole area, on every floor that belongs to it. Click again to stop.
        private volatile bool m_RecordingArea;

        private void RecordAreaClick(object sender, RoutedEventArgs e)
        {
            var item = sender as MenuItem;
            if (m_RecordingArea)
            {
                m_RecordingArea = false;
                if (item != null) item.Header = "Debug: record walked area...";
                return;
            }
            if (BoxTracker.m_BlackOpsProcess == null || !(BoxTracker.currentGame is T5))
            {
                System.Windows.Forms.MessageBox.Show("Black Ops 1 isn't running.", "Record walked area");
                return;
            }
            string label = Microsoft.VisualBasic.Interaction.InputBox("Name this area (for example: lighthouse inside, floor 2):", "Record walked area", "");
            if (string.IsNullOrWhiteSpace(label)) return;
            label = label.Replace("\t", " ").Trim();
            m_RecordingArea = true;
            if (item != null) item.Header = "Debug: STOP recording \"" + label + "\"";
            new Thread(() => RecordAreaLoop(label)) { IsBackground = true }.Start();
        }

        private void RecordAreaLoop(string label)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AreaRecording.txt");
            var last = new System.Collections.Generic.Dictionary<int, (float X, float Y, float Z)>();
            int points = 0;
            try
            {
                using (var w = new StreamWriter(path, true))
                {
                    w.WriteLine("# area\t" + label + "\t" + (BoxTracker.currentGame?.MapId ?? "?") + "\t" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", inv));
                    while (m_RecordingArea)
                    {
                        Thread.Sleep(100);
                        var entities = T5Entities.ReadEntities();
                        if (entities == null) continue;
                        foreach (var p in entities.Where(x => x.Number < 4))
                        {
                            if (last.TryGetValue(p.Number, out var l) && Math.Abs(l.X - p.X) + Math.Abs(l.Y - p.Y) + Math.Abs(l.Z - p.Z) < 8) continue;
                            last[p.Number] = (p.X, p.Y, p.Z);
                            w.WriteLine(string.Format(inv, "{0}\tplayer {1}\t{2:0}\t{3:0}\t{4:0}", label, p.Number + 1, p.X, p.Y, p.Z));
                            points++;
                        }
                        if (points % 20 == 0) EntityLogStatus = "Recording \"" + label + "\": " + points + " points";
                    }
                    w.WriteLine("# end\t" + label + "\t" + points + " points");
                }
                EntityLogStatus = "Recorded \"" + label + "\": " + points + " points -> AreaRecording.txt";
            }
            catch (Exception ex)
            {
                m_RecordingArea = false;
                EntityLogStatus = "Area recording stopped: " + ex.Message;
            }
        }
    }
}
