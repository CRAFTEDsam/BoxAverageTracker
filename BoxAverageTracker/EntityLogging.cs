using System;
using System.IO;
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
                var probe = new ShockProbe(text => log.Note(BoxTracker.currentGame?.TimeCount ?? 0, text));
                string probeMap = null;
                int probeLastTime = -1;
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
                    int probeTime = game.TimeCount;
                    if (mapId != probeMap || probeTime < probeLastTime)
                    {
                        if (probeMap == "zombie_coast") probe.Summary();
                        probe.Reset();
                        probeMap = mapId;
                    }
                    probeLastTime = probeTime;
                    if (mapId == "zombie_coast") probe.Scan();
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
    }
}
