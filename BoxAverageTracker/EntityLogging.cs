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
    }
}
