using System;
using System.Collections.Generic;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using System.Timers;
using MyInvader.Models;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Maui.Storage;

namespace MyInvader
{
        public partial class GamePage : ContentPage
        {
            // GraphicsView interakciós események
            void OnControlsStartInteraction(object sender, TouchEventArgs e)
            {
                isTouchingControls = true;
                lastTouchX = e.Touches[0].X;
                lastTouchY = e.Touches[0].Y;
                engine.SetPaused(false);
                UpdateControlsAreaFromPosition(e.Touches[0].X, e.Touches[0].Y);
            }

            void OnControlsMoveInteraction(object sender, TouchEventArgs e)
            {
                if (isTouchingControls)
                {
                    UpdateControlsAreaFromPosition(e.Touches[0].X, e.Touches[0].Y);
                }
            }

            void OnControlsEndInteraction(object sender, TouchEventArgs e)
            {
                isTouchingControls = false;
                engine.SetPlayerDirection(0, 0f);
                engine.StopAutoFire();
                engine.SetPaused(true);
                LeftArrowImg.IsVisible = false;
                RightArrowImg.IsVisible = false;
                UpArrowImg.IsVisible = false;
            }

            // Irányítás logika: ControlsArea közepéhez képest
            void UpdateControlsAreaFromPosition(double x, double y)
            {
                var width = ControlsArea.Width;
                var height = ControlsArea.Height;
                double centerX = width / 2.0;
                double dx = x - centerX;
                int dir = 0;
                float speed = 0f;
                var controlCfg = loadedConfig?.Control ?? new MyInvader.Models.ControlConfig();
                double deadZone = controlCfg.DeadZonePercent / 2.0;
                double edgeZone = controlCfg.EdgeZonePercent;
                double accelZone = controlCfg.AccelZonePercent;
                double leftLimit = centerX - width * (deadZone + accelZone + edgeZone);
                double leftAccelEnd = centerX - width * (deadZone + edgeZone);
                double rightLimit = centerX + width * (deadZone + accelZone + edgeZone);
                double rightAccelEnd = centerX + width * (deadZone + edgeZone);
                if (x < centerX - width * deadZone)
                {
                    dir = -1;
                    if (x < leftLimit)
                        speed = 1f;
                    else if (x < leftAccelEnd)
                        speed = (float)((leftAccelEnd - x) / (leftAccelEnd - leftLimit));
                    else
                        speed = 0f;
                }
                else if (x > centerX + width * deadZone)
                {
                    dir = 1;
                    if (x > rightLimit)
                        speed = 1f;
                    else if (x > rightAccelEnd)
                        speed = (float)((x - rightAccelEnd) / (rightLimit - rightAccelEnd));
                    else
                        speed = 0f;
                }
                else
                {
                    dir = 0;
                    speed = 0f;
                }
                engine.SetPlayerDirection(dir, speed);
                LeftArrowImg.IsVisible = dir == -1;
                RightArrowImg.IsVisible = dir == 1;
                // Fel/le: alsó fele nem lő, felső fele lő
                bool isFiring = y < height / 2.0;
                UpArrowImg.IsVisible = isFiring;
                if (isFiring)
                    engine.StartAutoFire();
                else
                    engine.StopAutoFire();
            }
            // Touch state for mobile controls
            bool isTouchingControls = false;
            double lastTouchX = 0;
            double lastTouchY = 0;
            GameEngine engine;
            MyInvader.Models.GameConfig? loadedConfig = null;
            System.Timers.Timer timer;
            bool pageMobileOptimized = false;
            // Platform-specific keyboard attach/detach are implemented in partial files.
            // Declared here so all targets compile even if a platform doesn't implement them.
            partial void AttachPlatformKeyboard();
            partial void DetachPlatformKeyboard();
    #if WINDOWS
        bool windowsKeyboardAttached = false;
        System.Collections.Generic.HashSet<Windows.System.VirtualKey> pressedKeys = new System.Collections.Generic.HashSet<Windows.System.VirtualKey>();
    #endif

        // P/Invoke for resizing current native window
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")]
        static extern uint GetDpiForWindow(IntPtr hWnd);
        const uint SWP_SHOWWINDOW = 0x0040;

        public GamePage()
        {
            InitializeComponent();
            engine = new GameEngine();
            GameView.Drawable = engine.Drawable;
            // On mobile, when the GraphicsView size is known, use it as the logical field if mobile-optimized
            GameView.SizeChanged += GameView_SizeChanged;
            // Start a timer to update game logic
            timer = new System.Timers.Timer(30);
            timer.Elapsed += OnTick;
            timer.Start();
            // Add touch and mouse event handlers for ControlsArea
            if (ControlsArea != null)
            {
                var pan = new Microsoft.Maui.Controls.PanGestureRecognizer();
                pan.TouchPoints = 1;
                pan.PanUpdated += ControlsArea_PanUpdated;
                
                ControlsArea.GestureRecognizers.Add(pan);

                // PanGestureRecognizer kikötve, csak Tap működik
                var tap = new Microsoft.Maui.Controls.TapGestureRecognizer();
                tap.Tapped += OnTapped;
                ControlsArea.GestureRecognizers.Add(tap);
                // Pointer* events are not available on MAUI Grid, use gestures only
            }
        }

        // Teszt: van-e GetPosition a TappedEventArgs-on
        void OnTapped(object sender, TappedEventArgs e)
        {
            // Ha van GetPosition, a kezdőpozíciót elmentjük a Pan-hoz
            try
            {
                var method = e.GetType().GetMethod("GetPosition");
                if (method != null)
                {
                    var posObj = method.Invoke(e, new object[] { ControlsArea });
                    if (posObj is Point localPos)
                    {
                        lastTouchX = localPos.X;
                        lastTouchY = localPos.Y;
                    }
                }
            }
            catch (Exception ex)
            {
                DisplayAlert("TappedEventArgs", $"Hiba: {ex.Message}", "OK");
            }
        }

        // Új: Tap pozícióból irányítás
        void ControlsArea_PanUpdatedFromTap(Point localPos)
        {
            var width = ControlsArea.Width;
            var height = ControlsArea.Height;
            double centerX = width / 2.0;
            double dx = localPos.X - centerX;
            int dir = 0;
            float speed = 0f;
            var controlCfg = loadedConfig?.Control ?? new MyInvader.Models.ControlConfig();
            double deadZone = controlCfg.DeadZonePercent / 2.0;
            double edgeZone = controlCfg.EdgeZonePercent;
            double accelZone = controlCfg.AccelZonePercent;
            double leftLimit = centerX - width * (deadZone + accelZone + edgeZone);
            double leftAccelEnd = centerX - width * (deadZone + edgeZone);
            double rightLimit = centerX + width * (deadZone + accelZone + edgeZone);
            double rightAccelEnd = centerX + width * (deadZone + edgeZone);
            if (localPos.X < centerX - width * deadZone)
            {
                dir = -1;
                if (localPos.X < leftLimit)
                    speed = 1f;
                else if (localPos.X < leftAccelEnd)
                    speed = (float)((leftAccelEnd - localPos.X) / (leftAccelEnd - leftLimit));
                else
                    speed = 0f;
            }
            else if (localPos.X > centerX + width * deadZone)
            {
                dir = 1;
                if (localPos.X > rightLimit)
                    speed = 1f;
                else if (localPos.X > rightAccelEnd)
                    speed = (float)((localPos.X - rightAccelEnd) / (rightLimit - rightAccelEnd));
                else
                    speed = 0f;
            }
            else
            {
                dir = 0;
                speed = 0f;
            }
            engine.SetPlayerDirection(dir, speed);
            LeftArrowImg.IsVisible = dir == -1;
            RightArrowImg.IsVisible = dir == 1;
            // Fel/le: alsó fele nem lő, felső fele lő
            bool isFiring = localPos.Y < height / 2.0;
            UpArrowImg.IsVisible = isFiring;
            if (isFiring)
                engine.StartAutoFire();
            else
                engine.StopAutoFire();
        }
        
        // Pan gesture handler for mobile controls
        void ControlsArea_PanUpdated(object sender, PanUpdatedEventArgs e)
        {
            if (e.StatusType == GestureStatus.Started)
            {
                isTouchingControls = true;
                engine.SetPaused(false); // játék folytatása
            }
            else if (e.StatusType == GestureStatus.Running)
            {
                var absX = e.TotalX + lastTouchX;
                var absY = e.TotalY + lastTouchY;
                var width = ControlsArea.Width;
                var height = ControlsArea.Height;
                double centerX = width / 2.0;
                double dx = absX - centerX;
                int dir = 0;
                float speed = 0f;
                // Configból olvasott zónák
                var controlCfg = loadedConfig?.Control ?? new MyInvader.Models.ControlConfig();
                double deadZone = controlCfg.DeadZonePercent / 2.0; // balra/jobbra felezve
                double edgeZone = controlCfg.EdgeZonePercent;
                double accelZone = controlCfg.AccelZonePercent;
                double leftLimit = centerX - width * (deadZone + accelZone + edgeZone);
                double leftAccelEnd = centerX - width * (deadZone + edgeZone);
                double rightLimit = centerX + width * (deadZone + accelZone + edgeZone);
                double rightAccelEnd = centerX + width * (deadZone + edgeZone);
                if (absX < centerX - width * deadZone)
                {
                    dir = -1;
                    if (absX < leftLimit)
                        speed = 1f;
                    else if (absX < leftAccelEnd)
                        speed = (float)((leftAccelEnd - absX) / (leftAccelEnd - leftLimit));
                    else
                        speed = 0f;
                }
                else if (absX > centerX + width * deadZone)
                {
                    dir = 1;
                    if (absX > rightLimit)
                        speed = 1f;
                    else if (absX > rightAccelEnd)
                        speed = (float)((absX - rightAccelEnd) / (rightLimit - rightAccelEnd));
                    else
                        speed = 0f;
                }
                else
                {
                    dir = 0;
                    speed = 0f;
                }
                engine.SetPlayerDirection(dir, speed);
                LeftArrowImg.IsVisible = dir == -1;
                RightArrowImg.IsVisible = dir == 1;
                // Fel/le: alsó fele nem lő, felső fele lő
                bool isFiring = absY < height / 2.0;
                UpArrowImg.IsVisible = isFiring;
                if (isFiring)
                    engine.StartAutoFire();
                else
                    engine.StopAutoFire();
            }
            else if (e.StatusType == GestureStatus.Completed || e.StatusType == GestureStatus.Canceled)
            {
                isTouchingControls = false;
                engine.SetPlayerDirection(0, 0f);
                engine.StopAutoFire();
                engine.SetPaused(true); // játék szünetel
                LeftArrowImg.IsVisible = false;
                RightArrowImg.IsVisible = false;
                UpArrowImg.IsVisible = false;
            }
        }

        // Tap gesture handler for ControlsArea (resume game)
        void ControlsArea_Tapped(object sender, EventArgs e)
        {
            // If not touching, resume game
            if (!isTouchingControls)
            {
                // Implement resume logic if needed
            }
        }

        void LeftBtn_Pressed(object sender, EventArgs e) => engine.SetPlayerDirection(-1);
        void LeftBtn_Released(object sender, EventArgs e) => engine.SetPlayerDirection(0);
        void RightBtn_Pressed(object sender, EventArgs e) => engine.SetPlayerDirection(1);
        void RightBtn_Released(object sender, EventArgs e) => engine.SetPlayerDirection(0);
        void FireBtn_Pressed(object sender, EventArgs e) => engine.StartAutoFire();
        void FireBtn_Released(object sender, EventArgs e) => engine.StopAutoFire();

        void OnTick(object? sender, ElapsedEventArgs e)
        {
            // Ensure Update runs on the UI thread to avoid concurrent modification
            // of game collections while Draw enumerates them.
            try
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (!engine.Paused)
                    {
                        engine.Update(0.03f);
                        GameView.Invalidate();
                        // Update header label with current HP and Lives
                        try
                        {
                            int hp = engine.GetPlayerHP();
                            int lives = engine.GetPlayerLives();
                            HeaderLabel.Text = $"HP: {hp}   Lives: {lives}";
                        }
                        catch { }
                    }
                });
            }
            catch { }
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            timer?.Stop();
            DetachPlatformKeyboard();
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            AttachPlatformKeyboard();
            try
            {
                // Request keyboard focus to the GraphicsView so key events are routed here
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    try { GameView?.Focus(); } catch { }
                });
            }
            catch { }
            // load configuration and apply
            TryLoadConfigAsync();
            // If running on Windows, show config panel and make the game frame represent a 1080x1920 mobile
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    // Show right-side config panel
                    try { ConfigPanel.IsVisible = true; } catch { }

                    // We'll size the GameView after the config is loaded so it represents the configured
                    // mobile field in a desktop-friendly DIP size (keeps aspect ratio but is usable on monitors).
                    // A default small preview until config loads:
                    try
                    {
                        GameView.WidthRequest = 360;
                        GameView.HeightRequest = 640;
                        GameFrame.WidthRequest = 360 + 16;
                        GameFrame.HeightRequest = 640 + 16;
                    }
                    catch { }
                }
                else
                {
                    try { ConfigPanel.IsVisible = false; } catch { }
                    // enable debug overlay on mobile to help diagnose sizing issues
                    try { engine.ShowDebugOverlay = true; } catch { }
                }
            }
            catch { }
        }

        async void TryLoadConfigAsync()
        {
            try
            {
                using var stream = await Microsoft.Maui.Storage.FileSystem.OpenAppPackageFileAsync("gameconfig.json");
                using var reader = new System.IO.StreamReader(stream);
                var json = await reader.ReadToEndAsync();
                var opts = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var cfg = System.Text.Json.JsonSerializer.Deserialize<MyInvader.Models.GameConfig>(json, opts);
                if (cfg != null)
                {
                    // remember loaded config for later window DPI conversions
                    loadedConfig = cfg;
                    // apply on UI thread
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        try { engine.ApplyConfig(cfg); GameView?.Invalidate(); } catch { }
                        // Apply UI layout from config (order and percentages)
                        try { ApplyUILayout(cfg); } catch { }
                        // if config specifies field size, use it as engine logical field so drawing/layout match
                        try
                        {
                            if (cfg.Field != null && cfg.Field.Width > 0 && cfg.Field.Height > 0)
                            {
                                engine.SetLogicalFieldSize(cfg.Field.Width, cfg.Field.Height);
                            }
                        }
                        catch { }
                        // populate config UI if present
                        try
                        {
                            FieldWidthEntry.Text = cfg.Field?.Width.ToString() ?? "";
                            FieldHeightEntry.Text = cfg.Field?.Height.ToString() ?? "";
                            CfgStatus.Text = "Config loaded";
                            // On non-Windows platforms (mobile), always use the device GameView size as logical field
                            try { pageMobileOptimized = !OperatingSystem.IsWindows(); } catch { pageMobileOptimized = true; }
                            if (!OperatingSystem.IsWindows())
                            {
                                // hide debug overlay on mobile and use the view size
                                try { engine.ShowDebugOverlay = false; } catch { }
                                try
                                {
                                    if (GameView.Width > 10 && GameView.Height > 10)
                                    {
                                        engine.SetLogicalFieldSize((int)GameView.Width, (int)GameView.Height);
                                    }
                                }
                                catch { }
                            }
                            else
                            {
                                // On Windows, size the GameView to a desktop-friendly DIP size that preserves
                                // the configured mobile aspect ratio. We pick a scale factor that maps the
                                // configured logical width to roughly ~360 DIPs for comfortable viewing.
                                try
                                {
                                    if (cfg.Field != null && cfg.Field.Width > 0 && cfg.Field.Height > 0)
                                        {
                                            double logicalW = cfg.Field.Width;
                                            double logicalH = cfg.Field.Height;
                                            // Determine target device PPI (phone) — allow override from config scale
                                            double phonePpi = cfg.Scale?.TargetDevicePpi ?? 395.0;
                                            if (phonePpi <= 0) phonePpi = 395.0;

                                            // Physical width in inches of the target device
                                            double phonePhysicalWidthInches = logicalW / phonePpi;

                                            // Convert physical inches to device-independent pixels (DIP): 1 inch = 96 DIPs
                                            double targetDipW = phonePhysicalWidthInches * 96.0;

                                            // keep aspect ratio
                                            double targetDipH = targetDipW * (logicalH / logicalW);

                                            int outW = (int)Math.Round(targetDipW);
                                            int outH = (int)Math.Round(targetDipH);

                                            GameView.WidthRequest = outW;
                                            GameView.HeightRequest = outH;
                                            GameFrame.WidthRequest = outW + 16;
                                            GameFrame.HeightRequest = outH + 16;
                                            // Also resize native window to match the phone physical size in pixels
                                            try
                                            {
    #if WINDOWS
                                                var win = Microsoft.UI.Xaml.Window.Current;
                                                if (win != null)
                                                {
                                                    var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(win);
                                                        phonePpi = cfg.Scale?.TargetDevicePpi ?? 395.0;
                                                        uint monitorDpi = GetDpiForWindow(hwnd);
                                                    double desiredWpx = (cfg.Field.Width / phonePpi) * monitorDpi;
                                                    double desiredHpx = (cfg.Field.Height / phonePpi) * monitorDpi;
                                                    SetWindowPos(hwnd, IntPtr.Zero, 0, 0, (int)Math.Round(desiredWpx), (int)Math.Round(desiredHpx), SWP_SHOWWINDOW);
                                                }
    #endif
                                            }
                                            catch { }
                                        }
                                }
                                catch { }
                            }
                        }
                        catch { }
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load gameconfig.json: {ex.Message}");
            }
        }

        void GameView_SizeChanged(object sender, EventArgs e)
        {
            try
            {
                // On non-Windows (mobile) platforms always adopt the device GameView size
                if (!OperatingSystem.IsWindows())
                {
                    if (GameView.Width > 10 && GameView.Height > 10)
                    {
                        engine.SetLogicalFieldSize((int)GameView.Width, (int)GameView.Height);
                        GameView.Invalidate();
                    }
                }
            }
            catch { }
        }

        void ApplyUILayout(MyInvader.Models.GameConfig cfg)
        {
            if (cfg == null || RootGrid == null) return;
            // Determine ordered sections; use default if none
            var layout = cfg.UILayout != null && cfg.UILayout.Count > 0 ? cfg.UILayout : cfg.UILayout;

            // Normalize percentages and ensure sum > 0
            int total = 0;
            foreach (var s in layout) total += Math.Max(0, s.Percent);
            if (total == 0)
            {
                // fallback defaults
                layout = new List<MyInvader.Models.UILayoutSection>() {
                    new MyInvader.Models.UILayoutSection{ Name="ad", Percent=15 },
                    new MyInvader.Models.UILayoutSection{ Name="header", Percent=10 },
                    new MyInvader.Models.UILayoutSection{ Name="game", Percent=65 },
                    new MyInvader.Models.UILayoutSection{ Name="controls", Percent=10 },
                };
                total = 100;
            }

            // Rebuild RowDefinitions based on percentages
            RootGrid.RowDefinitions.Clear();

            // compute sum of non-game percents and assign game percent = 100 - others
            int sumOthers = 0;
            foreach (var s in layout)
            {
                if (!string.Equals(s.Name, "game", StringComparison.OrdinalIgnoreCase)) sumOthers += Math.Max(0, s.Percent);
            }
            int gamePercent = 100 - sumOthers;

            // prepare final list of weights (preserve order)
            var weights = new List<double>();
            foreach (var s in layout)
            {
                int p = s.Percent;
                if (string.Equals(s.Name, "game", StringComparison.OrdinalIgnoreCase)) p = gamePercent;
                weights.Add(Math.Max(0.0, p));
            }

            for (int i = 0; i < weights.Count; i++)
            {
                var w = weights[i];
                // use percent as star weight so 15 == 15* and 65 == 65*
                RootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(w, GridUnitType.Star) });
            }

            // Ensure exactly 4 rows exist: map known names to rows
            // If layout provides different ordering/sections, try to map but fall back
            // Map names to indices
            var nameToIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < layout.Count; i++) nameToIndex[layout[i].Name ?? string.Empty] = i;

            int adRow = nameToIndex.ContainsKey("ad") ? nameToIndex["ad"] : -1;
            int headerRow = nameToIndex.ContainsKey("header") ? nameToIndex["header"] : -1;
            int gameRow = nameToIndex.ContainsKey("game") ? nameToIndex["game"] : -1;
            int controlsRow = nameToIndex.ContainsKey("controls") ? nameToIndex["controls"] : -1;

            // assign elements to rows when they exist
            try { if (AdFrame != null && adRow >= 0) Grid.SetRow(AdFrame, adRow); } catch { }
            try { if (HeaderFrame != null && headerRow >= 0) Grid.SetRow(HeaderFrame, headerRow); } catch { }
            try { if (GameFrame != null && gameRow >= 0) Grid.SetRow(GameFrame, gameRow); } catch { }
            try { if (ControlsArea != null && controlsRow >= 0) Grid.SetRow(ControlsArea, controlsRow); } catch { }

            // Make ConfigPanel span all rows (right column)
            try { Grid.SetRow(ConfigPanel, 0); Grid.SetRowSpan(ConfigPanel, Math.Max(1, layout.Count)); } catch { }

            // Update visible/hiding of sections for small screens (mobile uses view-based layout)
            if (!OperatingSystem.IsWindows())
            {
                try { AdFrame.IsVisible = false; } catch { }
            }
        }

        void ApplyFieldBtn_Clicked(object sender, EventArgs e)
        {
            try
            {
                if (int.TryParse(FieldWidthEntry.Text, out int w) && int.TryParse(FieldHeightEntry.Text, out int h))
                {
                    // update engine's config if present
                    try { engine.SetLogicalFieldSize(w, h); } catch { }

                    // resize native window (Windows-only logic)
#if WINDOWS
                    try
                    {
                        var win = Microsoft.UI.Xaml.Window.Current;
                        if (win != null)
                        {
                            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(win);
                            // compute monitor pixels to match phone physical size using configured PPI if available
                            double phonePpi = loadedConfig?.Scale?.TargetDevicePpi ?? 395.0;
                            uint monitorDpi = GetDpiForWindow(hwnd);
                            double desiredWpx = (w / phonePpi) * monitorDpi;
                            double desiredHpx = (h / phonePpi) * monitorDpi;
                            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, (int)Math.Round(desiredWpx), (int)Math.Round(desiredHpx), SWP_SHOWWINDOW);
                        }
                    }
                    catch { }
#endif

                    CfgMsg.Text = "Applied";
                }
                else
                {
                    CfgMsg.Text = "Invalid numbers";
                }
            }
            catch (Exception ex)
            {
                CfgMsg.Text = ex.Message;
            }
        }

        async void SaveConfigBtn_Clicked(object sender, EventArgs e)
        {
            try
            {
                // Read existing config from package (fallback to empty)
                MyInvader.Models.GameConfig? cfg = null;
                try
                {
                    using var stream = await FileSystem.OpenAppPackageFileAsync("gameconfig.json");
                    using var reader = new StreamReader(stream);
                    var json = await reader.ReadToEndAsync();
                    cfg = JsonSerializer.Deserialize<MyInvader.Models.GameConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                }
                catch { }

                if (cfg == null) cfg = new MyInvader.Models.GameConfig();
                if (cfg.Field == null) cfg.Field = new MyInvader.Models.FieldConfig();

                if (int.TryParse(FieldWidthEntry.Text, out int w) && int.TryParse(FieldHeightEntry.Text, out int h))
                {
                    cfg.Field.Width = w;
                    cfg.Field.Height = h;

                    // Save to LocalApplicationData so it persists for the user
                    var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    var dir = Path.Combine(local, "MyInvader");
                    Directory.CreateDirectory(dir);
                    var outPath = Path.Combine(dir, "gameconfig.json");
                    var jsonOut = JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(outPath, jsonOut);

                    CfgMsg.Text = $"Saved to {outPath}";

                    // Also apply immediately
                    try { engine.ApplyConfig(cfg); } catch { }
                    // apply native resize on Windows
#if WINDOWS
                    try
                    {
                        var win = Microsoft.UI.Xaml.Window.Current;
                        if (win != null)
                        {
                            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(win);
                            // compute monitor pixels to match phone physical size using configured PPI if available
                            double phonePpi = loadedConfig?.Scale?.TargetDevicePpi ?? 395.0;
                            uint monitorDpi = GetDpiForWindow(hwnd);
                            double desiredWpx = (w / phonePpi) * monitorDpi;
                            double desiredHpx = (h / phonePpi) * monitorDpi;
                            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, (int)Math.Round(desiredWpx), (int)Math.Round(desiredHpx), SWP_SHOWWINDOW);
                        }
                    }
                    catch { }
#endif
                }
                else
                {
                    CfgMsg.Text = "Invalid numbers";
                }
            }
            catch (Exception ex)
            {
                CfgMsg.Text = ex.Message;
            }
        }

#if WINDOWS
        private void Core_KeyDown(Windows.UI.Core.CoreWindow sender, Windows.UI.Core.KeyEventArgs args)
        {
            try
            {
                var vk = args.VirtualKey;
                // track pressed keys set
                pressedKeys.Add(vk);

                // update direction based on pressed keys
                UpdateDirectionFromKeys();

                if (vk == Windows.System.VirtualKey.Control || vk == Windows.System.VirtualKey.LeftControl || vk == Windows.System.VirtualKey.RightControl)
                    engine.StartAutoFire();
                if (vk == Windows.System.VirtualKey.Space)
                    engine.SetPaused(!engine.Paused);

                // speed adjust: numpad +/- (Add/Subtract)
                if (vk == Windows.System.VirtualKey.Add)
                    engine.AdjustPlayerSpeed(+40f);
                if (vk == Windows.System.VirtualKey.Subtract)
                    engine.AdjustPlayerSpeed(-40f);
            }
            catch { }
        }

        private void Core_KeyUp(Windows.UI.Core.CoreWindow sender, Windows.UI.Core.KeyEventArgs args)
        {
            try
            {
                var vk = args.VirtualKey;
                // remove from pressed set and update direction
                pressedKeys.Remove(vk);
                UpdateDirectionFromKeys();

                if (vk == Windows.System.VirtualKey.Control || vk == Windows.System.VirtualKey.LeftControl || vk == Windows.System.VirtualKey.RightControl)
                    engine.StopAutoFire();
            }
            catch { }
        }

        void UpdateDirectionFromKeys()
        {
            bool left = pressedKeys.Contains(Windows.System.VirtualKey.Left) || pressedKeys.Contains(Windows.System.VirtualKey.A);
            bool right = pressedKeys.Contains(Windows.System.VirtualKey.Right) || pressedKeys.Contains(Windows.System.VirtualKey.D);
            if (left && !right) engine.SetPlayerDirection(-1);
            else if (right && !left) engine.SetPlayerDirection(1);
            else engine.SetPlayerDirection(0);
        }
#endif
    }
}
