using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ClappingCat
{
    /// <summary>
    /// Borderless transparent window on top of Visual Studio. It never takes focus
    /// and lets clicks pass through, so the cat never gets in your way.
    /// Lives on its own UI thread (see <see cref="CatHost"/>).
    /// </summary>
    internal sealed class CatWindow : Window
    {
        private readonly MediaElement _media;
        private readonly CatPosition _position;
        private readonly IntPtr _ownerHwnd;
        private readonly DispatcherTimer _safetyTimer;
        private bool _closing;

        public CatWindow(string videoPath, CatSettings settings, IntPtr ownerHwnd)
        {
            _position = settings.Position;
            _ownerHwnd = ownerHwnd;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Opacity = 0; // shown once the video is open and the window is positioned

            // Owner lives on another thread, so set it through Win32: stays above VS, not above other apps
            if (ownerHwnd != IntPtr.Zero)
                new WindowInteropHelper(this).Owner = ownerHwnd;

            _media = new MediaElement
            {
                Source = new Uri(videoPath, UriKind.Absolute),
                LoadedBehavior = MediaState.Manual,
                UnloadedBehavior = MediaState.Close,
                Width = Math.Max(50, settings.Width),
                Stretch = Stretch.Uniform,
                IsMuted = !settings.PlaySound,
                Volume = Math.Max(0, Math.Min(100, settings.Volume)) / 100.0,
                Effect = new ChromaKeyEffect
                {
                    Threshold = settings.KeyThreshold,
                    Softness = settings.KeySoftness
                }
            };
            _media.MediaOpened += OnMediaOpened;
            _media.MediaEnded += (s, e) => SafeClose();
            _media.MediaFailed += (s, e) =>
            {
                CatHost.LogError("Video failed: " + e.ErrorException);
                SafeClose();
            };
            Content = _media;

            // Safety net: close even if the video gets stuck
            _safetyTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            _safetyTimer.Tick += (s, e) => SafeClose();

            Loaded += (s, e) =>
            {
                _media.Play();
                _safetyTimer.Start();
            };
        }

        private void OnMediaOpened(object sender, RoutedEventArgs e)
        {
            // Window size is only known once the video is open: force a layout pass, then position
            UpdateLayout();
            PlaceOverVisualStudio();
            Opacity = 1;
        }

        private void PlaceOverVisualStudio()
        {
            Rect area = GetVsBounds();
            const double margin = 24;

            switch (_position)
            {
                case CatPosition.Center:
                    Left = area.Left + (area.Width - ActualWidth) / 2;
                    Top = area.Top + (area.Height - ActualHeight) / 2;
                    break;
                case CatPosition.BottomLeft:
                    Left = area.Left + margin;
                    Top = area.Bottom - ActualHeight - margin * 2;
                    break;
                case CatPosition.BottomRight:
                    Left = area.Right - ActualWidth - margin;
                    Top = area.Bottom - ActualHeight - margin * 2;
                    break;
                default: // TopCenter
                    Left = area.Left + (area.Width - ActualWidth) / 2;
                    Top = area.Top + 80; // below menus and toolbars
                    break;
            }
        }

        /// <summary>Bounds of the VS main window in WPF units (DPI-aware, works when maximized).</summary>
        private Rect GetVsBounds()
        {
            if (_ownerHwnd != IntPtr.Zero && GetWindowRect(_ownerHwnd, out RECT r))
            {
                var source = PresentationSource.FromVisual(this);
                Matrix toWpf = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
                Point topLeft = toWpf.Transform(new Point(r.Left, r.Top));
                Point bottomRight = toWpf.Transform(new Point(r.Right, r.Bottom));
                return new Rect(topLeft, bottomRight);
            }
            return SystemParameters.WorkArea;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        }

        /// <summary>Hides first (a stopped MediaElement paints black), then closes once.</summary>
        public void SafeClose()
        {
            if (_closing) return;
            _closing = true;
            Opacity = 0;
            _safetyTimer.Stop();
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            _closing = true;
            _safetyTimer.Stop();
            _media.Stop();
            _media.Close();
            base.OnClosed(e);
        }

        // ---- Win32 ----

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    }
}