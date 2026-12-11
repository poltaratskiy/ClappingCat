using System;
using System.Threading;
using System.Windows.Threading;
using Microsoft.VisualStudio.Shell;

namespace ClappingCat
{
    /// <summary>Plain copy of the options, safe to pass to another thread.</summary>
    internal sealed class CatSettings
    {
        public CatPosition Position { get; set; }
        public int Width { get; set; }
        public bool PlaySound { get; set; }
        public int Volume { get; set; }
        public double KeyThreshold { get; set; }
        public double KeySoftness { get; set; }

        public static CatSettings From(OptionsPage o) => new CatSettings
        {
            Position = o.Position,
            Width = o.Width,
            PlaySound = o.PlaySound,
            Volume = o.Volume,
            KeyThreshold = o.KeyThreshold,
            KeySoftness = o.KeySoftness
        };
    }

    /// <summary>
    /// Runs the cat on its own UI thread, so a busy Visual Studio UI thread
    /// (right after a build) can't make the video stutter or freeze.
    /// </summary>
    internal sealed class CatHost : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private CatWindow _current;

        public CatHost()
        {
            Dispatcher dispatcher = null;
            using (var ready = new ManualResetEventSlim())
            {
                var thread = new Thread(() =>
                {
                    dispatcher = Dispatcher.CurrentDispatcher;
                    ready.Set();
                    Dispatcher.Run();
                })
                {
                    Name = "ClappingCat UI",
                    IsBackground = true
                };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                ready.Wait();
            }
            _dispatcher = dispatcher;
        }

        public void Show(string videoPath, CatSettings settings, IntPtr ownerHwnd)
        {
#pragma warning disable VSTHRD001, VSTHRD110 // this is our own dispatcher, not the VS main thread
            _dispatcher.BeginInvoke(new Action(() =>
            {
                // One cat at a time when builds run back to back
                _current?.SafeClose();
                try
                {
                    var window = new CatWindow(videoPath, settings, ownerHwnd);
                    window.Closed += (s, e) => { if (ReferenceEquals(_current, s)) _current = null; };
                    _current = window;
                    window.Show();
                }
                catch (Exception ex)
                {
                    _current = null;
                    LogError(ex.ToString());
                }
            }));
#pragma warning restore VSTHRD001, VSTHRD110
        }

        /// <summary>ActivityLog must be called on the VS main thread.</summary>
        internal static void LogError(string message)
        {
            ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                ActivityLog.TryLogError("ClappingCat", message);
            }).FileAndForget("ClappingCat/LogError");
        }

        public void Dispose() => _dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
    }
}