using System;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace ClappingCat
{
    /// <summary>
    /// Listens for the end of a solution build. The cat shows up only if
    /// a build actually ran (not just Clean), succeeded and was not cancelled.
    /// </summary>
    internal sealed class BuildWatcher : IVsUpdateSolutionEvents2
    {
        private readonly Action _onSuccess;
        private bool _hadBuildOperation;

        public BuildWatcher(Action onSuccess) => _onSuccess = onSuccess;

        public int UpdateSolution_Begin(ref int pfCancelUpdate)
        {
            _hadBuildOperation = false;
            return VSConstants.S_OK;
        }

        public int UpdateProjectCfg_Begin(IVsHierarchy pHierProj, IVsCfg pCfgProj, IVsCfg pCfgSln, uint dwAction, ref int pfCancel)
        {
            if ((dwAction & (uint)VSSOLNBUILDUPDATEFLAGS.SBF_OPERATION_BUILD) != 0)
                _hadBuildOperation = true;
            return VSConstants.S_OK;
        }

        public int UpdateSolution_Done(int fSucceeded, int fModified, int fCancelCommand)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (fSucceeded != 0 && fCancelCommand == 0 && _hadBuildOperation)
                _onSuccess();
            return VSConstants.S_OK;
        }

        public int UpdateSolution_StartUpdate(ref int pfCancelUpdate) => VSConstants.S_OK;
        public int UpdateSolution_Cancel() => VSConstants.S_OK;
        public int OnActiveProjectCfgChange(IVsHierarchy pIVsHierarchy) => VSConstants.S_OK;
        public int UpdateProjectCfg_Done(IVsHierarchy pHierProj, IVsCfg pCfgProj, IVsCfg pCfgSln, uint dwAction, int fSuccess, int fCancel) => VSConstants.S_OK;
    }
}
