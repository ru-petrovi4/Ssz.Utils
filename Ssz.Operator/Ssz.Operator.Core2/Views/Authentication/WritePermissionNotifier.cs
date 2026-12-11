using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Ssz.Operator.Core.Properties;
using Ssz.Utils;
using Ssz.Utils.DataAccess;

namespace Ssz.Operator.Core.Authentication
{
    /// <summary>
    ///     Watches the outcome of a value write and, when the server refuses it, tells the operator.
    ///     A write is refused mainly because nobody with write rights is signed in; the server is the
    ///     authority on this, so the refusal is only known from the write result (a bad status code).
    ///     Messages are rate-limited so a burst of refused writes does not stack message boxes.
    /// </summary>
    public static class WritePermissionNotifier
    {
        #region public functions

        /// <summary>
        ///     Watch a write task (fire-and-forget) and warn the operator if the write is refused.
        /// </summary>
        public static void ReportIfNotPermitted(Task<ResultInfo> writeTask, string? elementId)
        {
            if (writeTask is null)
                return;
            _ = WatchAsync(writeTask, elementId);
        }

        #endregion

        #region private functions

        private static async Task WatchAsync(Task<ResultInfo> writeTask, string? elementId)
        {
            ResultInfo resultInfo;
            try
            {
                resultInfo = await writeTask;
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet?.Logger.LogDebug(ex, @"A value write failed with an exception.");
                return;
            }

            if (resultInfo is null || !StatusCodes.IsBad(resultInfo.StatusCode))
                return;

            DsProject.LoggersSet?.Logger.LogInformation(
                @"A value write was refused by the server. Element: ""{0}""; status: 0x{1:X8}; {2}",
                elementId, resultInfo.StatusCode, resultInfo.Info);

            ShowMessageThrottled();
        }

        private static void ShowMessageThrottled()
        {
            void Show()
            {
                DateTime nowUtc = DateTime.UtcNow;
                if (nowUtc - _lastShownUtc < _minInterval)
                    return;
                _lastShownUtc = nowUtc;
                MessageBoxHelper.ShowWarning(OperatorUIResources.Play_WriteValueNotPermitted);
            }

            if (Dispatcher.UIThread.CheckAccess())
                Show();
            else
                Dispatcher.UIThread.Post(Show);
        }

        #endregion

        #region private fields

        private static readonly TimeSpan _minInterval = TimeSpan.FromSeconds(3);
        private static DateTime _lastShownUtc = DateTime.MinValue;

        #endregion
    }
}
