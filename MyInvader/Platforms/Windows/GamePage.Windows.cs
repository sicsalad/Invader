using System;
using Microsoft.Maui.Controls;
using System.Collections.Generic;

namespace MyInvader
{
    public partial class GamePage : ContentPage
    {
        // Windows-specific implementation: attach to CoreWindow from WinUI
        partial void AttachPlatformKeyboard()
        {
            try
            {
                // Primary: CoreWindow (low-level)
                var core = Microsoft.UI.Xaml.Window.Current?.CoreWindow;
                if (core == null)
                {
                    core = Windows.UI.Core.CoreWindow.GetForCurrentThread();
                }

                if (core != null && !windowsKeyboardAttached)
                {
                    core.KeyDown += Core_KeyDown;
                    core.KeyUp += Core_KeyUp;
                    windowsKeyboardAttached = true;
                }

                // Fallback: attach to the XAML content's Key events (WinUI) so Visual Studio-launched apps receive keys
                try
                {
                    // Try to obtain the WinUI Window from MAUI's Window handler instead of relying on Window.Current
                    Microsoft.UI.Xaml.Window? win = null;
                    try
                    {
                        var mauiWin = Microsoft.Maui.Controls.Application.Current?.Windows?.Count > 0 ? Microsoft.Maui.Controls.Application.Current.Windows[0] : null;
                        var handler = mauiWin?.Handler;
                        var platformView = handler?.PlatformView;
                        win = platformView as Microsoft.UI.Xaml.Window;
                    }
                    catch { }

                    // fallback to Window.Current if handler lookup failed
                    if (win == null)
                        win = Microsoft.UI.Xaml.Window.Current;

                    var content = win?.Content as Microsoft.UI.Xaml.UIElement;
                    if (content != null)
                    {
                        // ensure content can receive focus and try to set focus programmatically
                        try { content.IsTabStop = true; } catch { }
                        try { content.Focus(Microsoft.UI.Xaml.FocusState.Programmatic); } catch { }
                        content.KeyDown += Content_KeyDown;
                        content.KeyUp += Content_KeyUp;
                        windowsKeyboardAttached = true;
                    }
                }
                catch { }
            }
            catch { }
        }

        partial void DetachPlatformKeyboard()
        {
            try
            {
                var core = Microsoft.UI.Xaml.Window.Current?.CoreWindow;
                if (core == null)
                {
                    core = Windows.UI.Core.CoreWindow.GetForCurrentThread();
                }

                if (core != null && windowsKeyboardAttached)
                {
                    core.KeyDown -= Core_KeyDown;
                    core.KeyUp -= Core_KeyUp;
                    windowsKeyboardAttached = false;
                }

                try
                {
                    var win = Microsoft.UI.Xaml.Window.Current;
                    var content = win?.Content as Microsoft.UI.Xaml.UIElement;
                    if (content != null)
                    {
                        content.KeyDown -= Content_KeyDown;
                        content.KeyUp -= Content_KeyUp;
                        windowsKeyboardAttached = false;
                    }
                }
                catch { }
            }
            catch { }
        }

        // Adapter handlers for XAML Key events
        private void Content_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            try
            {
                var vk = e.Key; // Windows.System.VirtualKey
                // mirror logic from Core_KeyDown
                pressedKeys.Add(vk);
                UpdateDirectionFromKeys();
                if (vk == Windows.System.VirtualKey.Control || vk == Windows.System.VirtualKey.LeftControl || vk == Windows.System.VirtualKey.RightControl)
                    engine.StartAutoFire();
                if (vk == Windows.System.VirtualKey.Space)
                    engine.SetPaused(!engine.Paused);
                if (vk == Windows.System.VirtualKey.Add)
                    engine.AdjustPlayerSpeed(+40f);
                if (vk == Windows.System.VirtualKey.Subtract)
                    engine.AdjustPlayerSpeed(-40f);
            }
            catch { }
        }

        private void Content_KeyUp(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
        {
            try
            {
                var vk = e.Key;
                pressedKeys.Remove(vk);
                UpdateDirectionFromKeys();
                if (vk == Windows.System.VirtualKey.Control || vk == Windows.System.VirtualKey.LeftControl || vk == Windows.System.VirtualKey.RightControl)
                    engine.StopAutoFire();
            }
            catch { }
        }
    }
}
