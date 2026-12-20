using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace BoxAverageTracker
{
    /// <summary>
    /// Logique d'interaction pour App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            // The window comes from StartupUri. A second "new MainWindow()"
            // here made a hidden copy that, when the app shut down, saved its
            // own (startup) position over the one the visible window had saved.
        }
    }
}
