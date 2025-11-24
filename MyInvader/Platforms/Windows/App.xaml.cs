using Microsoft.UI.Xaml;
using System;
using System.IO;
using System.Text.Json;
using WinRT.Interop;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Windows.Graphics;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace MyInvader.WinUI
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : MauiWinUIApplication
    {
        // P/Invoke to set the native window size as a fallback to AppWindow resizing.
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        const uint SWP_SHOWWINDOW = 0x0040;
        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
            this.InitializeComponent();

            // Try to apply the configured logical field size as the default Windows app window size.
            try
            {
                // Attempt to locate the bundled config file in the app folder
                var exeDir = AppContext.BaseDirectory ?? string.Empty;
                var tryPaths = new[] {
                    Path.Combine(exeDir, "Resources", "Raw", "gameconfig.json"),
                    Path.Combine(exeDir, "gameconfig.json"),
                    Path.Combine(Directory.GetCurrentDirectory(), "Resources", "Raw", "gameconfig.json"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyInvader", "gameconfig.json")
                };

                string? configPath = null;
                foreach (var p in tryPaths)
                {
                    if (File.Exists(p))
                    {
                        configPath = p;
                        break;
                    }
                }

                if (configPath != null)
                {
                    try
                    {
                        var json = File.ReadAllText(configPath);
                        using var doc = JsonDocument.Parse(json);
                        if (doc.RootElement.TryGetProperty("field", out var field))
                        {
                            if (field.TryGetProperty("width", out var w) && field.TryGetProperty("height", out var h))
                            {
                                int width = w.GetInt32();
                                int height = h.GetInt32();

                                // Resize the native WinUI AppWindow if possible
                                try
                                {
                                    var win = Microsoft.UI.Xaml.Window.Current;
                                    if (win != null)
                                    {
                                        var hwnd = WindowNative.GetWindowHandle(win);
                                        // Try to set size using SetWindowPos (works even if AppWindow APIs aren't available)
                                        try
                                        {
                                            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, width, height, SWP_SHOWWINDOW);
                                        }
                                        catch { }
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
    }

}
