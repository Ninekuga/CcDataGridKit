using System;
using System.Collections.Generic;
using System.Windows;
using CcDataGridKit.MaterialDesign;
using MaterialDesignColors;
using MaterialDesignThemes.Wpf;

namespace CcDataGridKit.Demo
{
    public enum DemoTheme
    {
        Default,
        MaterialLight,
        MaterialDark,
    }

    public partial class App : Application
    {
        private readonly List<ResourceDictionary> _themeDictionaries = new List<ResourceDictionary>();

        /// <summary>Log file used by the smoke test (<c>--smoke</c>) and by unhandled exceptions.</summary>
        public static readonly string LogPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CcDataGridKit.Demo.log");

        public static bool SmokeMode { get; private set; }

        /// <summary>Start with the dynamic-schema data set (<c>--dynamic</c>).</summary>
        public static bool StartDynamic { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            SmokeMode = Array.IndexOf(e.Args, "--smoke") >= 0;
            StartDynamic = Array.IndexOf(e.Args, "--dynamic") >= 0;
            Log("=== session start (pid " + System.Diagnostics.Process.GetCurrentProcess().Id + ", args: " + string.Join(" ", e.Args) + ") ===");
            DispatcherUnhandledException += (s, a) =>
            {
                Log("UNHANDLED (UI thread): " + a.Exception);
                if (SmokeMode)
                {
                    a.Handled = true;
                    Shutdown(2);
                }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, a) => Log("UNHANDLED (background thread, terminating=" + a.IsTerminating + "): " + a.ExceptionObject);
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, a) => Log("UNOBSERVED TASK: " + a.Exception);
            Exit += (s, a) => Log("=== session end (exit code " + a.ApplicationExitCode + ") ===");
            base.OnStartup(e);
        }

        public static void Log(string text)
        {
            try
            {
                System.IO.File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + text + Environment.NewLine);
            }
            catch (System.IO.IOException)
            {
                // Another demo instance may be writing; logging must never crash the app.
            }
        }

        /// <summary>
        /// Switches between the built-in CcDataGridKit theme and MaterialDesign 5.3.0 (Light / Dark).
        /// A host application normally merges these dictionaries in App.xaml instead.
        /// </summary>
        public void ApplyTheme(DemoTheme theme)
        {
            ResourceDictionary resources = Resources;
            foreach (ResourceDictionary d in _themeDictionaries)
            {
                resources.MergedDictionaries.Remove(d);
            }
            _themeDictionaries.Clear();
            if (theme == DemoTheme.Default)
            {
                return;
            }
            BundledTheme bundled = new BundledTheme
            {
                BaseTheme = theme == DemoTheme.MaterialDark ? BaseTheme.Dark : BaseTheme.Light,
                PrimaryColor = PrimaryColor.Indigo,
                SecondaryColor = SecondaryColor.Amber,
            };
            _themeDictionaries.Add(bundled);
            _themeDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/MaterialDesignThemes.Wpf;component/Themes/MaterialDesign3.Defaults.xaml", UriKind.Absolute),
            });
            _themeDictionaries.Add(CcMaterialDesignTheme.CreateDictionary());
            foreach (ResourceDictionary d in _themeDictionaries)
            {
                resources.MergedDictionaries.Add(d);
            }
        }
    }
}
