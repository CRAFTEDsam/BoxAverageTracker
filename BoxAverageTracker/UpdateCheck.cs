using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace BoxAverageTracker
{
    // At launch, asks GitHub for the newest release of T5CT. If it's newer than
    // this one, the header shows "Update available: vX.Y" (click to open the
    // release page). Only reads the public release list; nothing is downloaded
    // or installed on its own. Turn it off in the menu.
    public partial class MainWindow
    {
        private const string ReleasesApi = "https://api.github.com/repos/CRAFTEDsam/BoxAverageTracker/releases/latest";
        private const string ReleasesPage = "https://github.com/CRAFTEDsam/BoxAverageTracker/releases/latest";

        public static DependencyProperty UpdateAvailableProperty = DependencyProperty.Register("UpdateAvailable", typeof(string), typeof(MainWindow), new PropertyMetadata(""));

        private string m_UpdateUrl = ReleasesPage;

        public static Version AppVersion => Assembly.GetExecutingAssembly().GetName().Version;
        public static string AppVersionText => "v" + AppVersion.Major + "." + AppVersion.Minor + (AppVersion.Build > 0 ? "." + AppVersion.Build : "");

        private void CheckForUpdatesAtLaunch()
        {
            if (!(bool)GetValue(OptCheckUpdatesProperty)) return;
            Task.Run(async () =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) })
                    {
                        http.DefaultRequestHeaders.UserAgent.ParseAdd("T5CT-update-check");
                        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                        string json = await http.GetStringAsync(ReleasesApi);
                        var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                        if (!tag.Success) return;
                        var url = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/CRAFTEDsam/BoxAverageTracker/releases/[^\"]+)\"");
                        Version latest = ParseVersion(tag.Groups[1].Value);
                        if (latest == null || latest <= Normalize(AppVersion)) return;
                        Dispatcher.Invoke(() =>
                        {
                            if (url.Success) m_UpdateUrl = url.Groups[1].Value;
                            SetValue(UpdateAvailableProperty, "Update available: " + tag.Groups[1].Value);
                        });
                    }
                }
                catch { /* offline or GitHub unreachable: say nothing */ }
            });
        }

        // "v1.2", "1.2.3", "T5CT-v1.2" -> 1.2.3 (missing parts are 0).
        private static Version ParseVersion(string tag)
        {
            var m = Regex.Match(tag ?? "", @"(\d+)(?:\.(\d+))?(?:\.(\d+))?");
            if (!m.Success) return null;
            int Part(int g) => m.Groups[g].Success ? int.Parse(m.Groups[g].Value) : 0;
            return new Version(Part(1), Part(2), Part(3));
        }

        private static Version Normalize(Version v) => new Version(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build));

        private void UpdateAvailableClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true; // not a window drag
            try { Process.Start(new ProcessStartInfo(m_UpdateUrl) { UseShellExecute = true }); } catch { }
        }
    }
}
