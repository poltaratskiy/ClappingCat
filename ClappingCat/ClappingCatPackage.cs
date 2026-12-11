using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Task = System.Threading.Tasks.Task;

namespace ClappingCat
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [Guid(PackageGuidString)]
    [ProvideAutoLoad(VSConstants.UICONTEXT.SolutionExists_string, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideOptionPage(typeof(OptionsPage), "Clapping Cat", "General", 0, 0, true)]
    public sealed class ClappingCatPackage : AsyncPackage
    {
        public const string PackageGuidString = "328d85c7-e064-49b1-82c0-443feb508c60";

        private IVsSolutionBuildManager2 _buildManager;
        private uint _cookie;
        private CatHost _host;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            _host = new CatHost();
            _buildManager = await GetServiceAsync(typeof(SVsSolutionBuildManager)) as IVsSolutionBuildManager2;
            _buildManager?.AdviseUpdateSolutionEvents(new BuildWatcher(ShowCat), out _cookie);
        }

        private void ShowCat()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            var options = (OptionsPage)GetDialogPage(typeof(OptionsPage));
            if (!options.Enabled || _host == null)
                return;

            string dir = Path.GetDirectoryName(typeof(ClappingCatPackage).Assembly.Location);
            string media = Path.Combine(dir, "Media");
            if (!Directory.Exists(Path.Combine(media, "frames")))
                return;

            IntPtr owner = IntPtr.Zero;
            if (Application.Current?.MainWindow is Window main)
                owner = new WindowInteropHelper(main).Handle;

            _host.Show(media, CatSettings.From(options), owner);
        }

        protected override void Dispose(bool disposing)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (disposing)
            {
                if (_buildManager != null && _cookie != 0)
                {
                    _buildManager.UnadviseUpdateSolutionEvents(_cookie);
                    _cookie = 0;
                }
                _host?.Dispose();
                _host = null;
            }
            base.Dispose(disposing);
        }
    }
}