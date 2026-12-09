using System.Threading.Tasks;

namespace Ssz.Operator.Core
{
    public abstract class ToolkitOperation
    {
        #region public functions

        public abstract string RibbonGroup { get; }

        public abstract string ButtonText { get; }

        public abstract string ButtonToolTip { get; }

        public virtual bool CloseAllDrawings => true;

        /// <summary>
        ///     Whether the operation is covered by the licence. The designer hides the ribbon button and
        ///     refuses to run the operation by name when this is false. Operations that need no licence
        ///     leave it at true; a licensed addon (e.g. Toolkit) overrides it with its own option check.
        /// </summary>
        public virtual bool IsLicensed => true;

        public abstract Task<ToolkitOperationResult> DoWork(IProgressInfo progressInfo, object? parameter, bool silent);

        #endregion
    }
}