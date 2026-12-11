using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ClappingCat
{
    /// <summary>
    /// Borderless transparent window on top of Visual Studio that plays pre-keyed
    /// PNG frames (with alpha) plus a separate sound. It never takes focus and lets
    /// clicks pass through. Lives on its own UI thread (see <see cref="CatHost"/>).
    /// </summary>
    internal sealed class CatWindow : Window
    {
        /// <summary>Frame rate the PNG frames were exported with.</summary>
        private const double Fps = 15;

        private readonly string[] _frames;
        private readonly Image _image;
        private readonly CatPosition _position;
        private readonly IntPtr _ownerHwnd;
        private readonly DispatcherTimer _tick;
        private readonly DispatcherTimer _audioTimeout;
        private MediaPlayer _audio;
        private Stopwatch _clock;
        private int _shownFrame = -1;
        private bool _closing;

        public CatWindow(string mediaDir, CatSettings settings, IntPtr ownerHwnd)
        {
            _position = settings.Position;
            _ownerHwnd = ownerHwnd;

            _frames = Directory.GetFiles(Path.Combine(mediaDir, "frames"), "*.png")
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (_frames.Length == 0)
                throw new FileNotFoundException("No cat frames found in " + mediaDir);

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Opacity = 0; // shown once the window is positioned

            // Owner lives on another thread, so set it through Win32: stays above VS, not above other apps
            if (ownerHwnd != IntPtr.Zero)
                new WindowInteropHelper(this).Owner = ownerHwnd;

            _image = new Image
            {
                Source = LoadFrame(0),
                Width = Math.Max(50, settings.Width),
                Stretch = Stretch.Uniform
            };
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
            Content = _image;

            // Frame index is computed from elapsed time, so a hiccup skips frames
            // instead of slowing down and drifting away from the sound.
            _tick = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
            _tick.Tick += OnTick;

            // If the sound is slow to open (or broken), start the animation anyway
            _audioTimeout = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            _audioTimeout.Tick += (s, e) => StartAnimation();

            Loaded += (s, e) =>
            {
                UpdateLayout();
                PlaceOverVisualStudio();
                Opacity = 1;
                StartSound(Path.Combine(mediaDir, "clap.wav"), settings);
            };
        }

        private void StartSound(string wavPath, CatSettings settings)
        {
            if (!settings.PlaySound || !File.Exists(wavPath))
            {
                StartAnimation();
                return;
            }

            _audio = new MediaPlayer { Volume = Math.Max(0, Math.Min(100, settings.Volume)) / 100.0 };
            _audio.MediaOpened += (s, e) =>
            {
                _audio.Play();
                StartAnimation();
            };
            _audio.MediaFailed += (s, e) =>
            {
                CatHost.LogError("Sound failed: " + e.ErrorException);
                StartAnimation();
            };
            _audio.Open(new Uri(wavPath, UriKind.Absolute));
            _audioTimeout.Start();
        }

        private void StartAnimation()
        {
            _audioTimeout.Stop();
            if (_clock != null || _closing)
                return;
            _clock = Stopwatch.StartNew();
            _tick.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            int index = (int)(_clock.Elapsed.TotalSeconds * Fps);
            if (index >= _frames.Length)
            {
                SafeClose();
                return;
            }
            if (index != _shownFrame)
            {
                _image.Source = LoadFrame(index);
                _shownFrame = index;
            }
        }

        private BitmapSource LoadFrame(int index)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad; // read the file now and release it
            bitmap.UriSource = new Uri(_frames[index], UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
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

        /// <summary>Close() throws on an already closed window, so guard against it.</summary>
        public void SafeClose()
        {
            if (_closing) return;
            _closing = true;
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            _closing = true;
            _tick.Stop();
            _audioTimeout.Stop();
            if (_audio != null)
            {
                _audio.Stop();
                _audio.Close();
            }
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