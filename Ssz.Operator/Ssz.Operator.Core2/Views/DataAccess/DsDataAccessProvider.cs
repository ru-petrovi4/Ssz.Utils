using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Data.Converters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Ssz.Operator.Core.Commands;
using Ssz.Operator.Core.Constants;
using Ssz.Operator.Core.DataEngines;
using Ssz.Operator.Core.Utils;
using Ssz.DataAccessGrpc.Client;
using Ssz.Utils;
using Ssz.Utils.DataAccess;

namespace Ssz.Operator.Core.DataAccess
{
    public partial class DsDataAccessProvider : GrpcDataAccessProvider
    {
        #region construction and destruction

        public DsDataAccessProvider(ILogger<GrpcDataAccessProvider> logger) :
            base(logger, DsProject.LoggersSet.UserFriendlyLogger)
        {            
        }

        #endregion

        #region public functions

        public static IServiceProvider? ServiceProvider { get; set; }

        public static DsDataAccessProvider Instance { get; private set; } = null!;

        public const int MaximumPollRateMs = 60000;

        public const int MinimumPollRateMs = 300;

        public static async Task StaticInitialize(
            DsProject.DsProjectModeEnum dsProjectModeEnum,
            ElementIdsMap? elementIdsMap,
            string serverAddress,
            string clientApplicationName,
            string systemNameToConnect,
            CaseInsensitiveOrderedDictionary<string?> contextParams,
            IDispatcher? callbackDispatcher,
            string? accessToken = null)
        {
            if (Instance is not null)
                await Instance.DisposeAsync();

            string clientWorkstationName;
            try
            {
                clientWorkstationName = Environment.MachineName;
            }
            catch (Exception)
            {
                clientWorkstationName = "localhost";
            }

            if (ServiceProvider is null)
            {                
                Instance = new DsDataAccessProvider(NullLogger<GrpcDataAccessProvider>.Instance);
            }
            else
            {
                Instance = new DsDataAccessProvider(ServiceProvider.GetRequiredService<ILogger<GrpcDataAccessProvider>>());
            }

            if (OperatingSystem.IsBrowser())
            {
                // In the browser the host page supplies the token; outside it the token, if any,
                // comes from the operator sign-in (the accessToken argument).
                string browserAccessToken = await AccessTokenInterop.WaitForAccessTokenAsync();
                Instance.AccessToken = browserAccessToken;
                if (!String.IsNullOrEmpty(browserAccessToken))
                {
                    AccessTokenInterop.AccessTokenChanged += at => Instance.AccessToken = at;
                }
            }
            else if (!String.IsNullOrEmpty(accessToken))
            {
                // Set before Initialize so the very first connection to the server already carries
                // the signed-in operator's token.
                Instance.AccessToken = accessToken;
            }

            string userName = Authentication.OperatorSession.IsAuthenticated
                ? Authentication.OperatorSession.UserName
                : DsProject.Instance.UserName;
            if (string.IsNullOrEmpty(userName))
                try
                {
                    userName = Environment.UserName;
                }
                catch
                {
                }
            if (!string.IsNullOrEmpty(userName))
                contextParams[@"UserName"] = userName;

            string? windowsUserName = null;
            try
            {
                windowsUserName = Environment.UserName;
            }
            catch
            {
            }
            if (!string.IsNullOrEmpty(windowsUserName))
                contextParams[@"WindowsUserName"] = windowsUserName;

            if (PlayDsProjectView.EventSourceModel.IsInitialized)
                PlayDsProjectView.EventSourceModel.Close();
            PlayDsProjectView.EventSourceModel.Initialize(Instance);

            var dataAccessProviderOptions = new DataAccessProviderOptions
            {
                UnsubscribeValueListItemsFromServer = false
            };

            Instance.Initialize(
                elementIdsMap,
                serverAddress,
                clientApplicationName,
                clientWorkstationName,
                systemNameToConnect,
                contextParams,
                dataAccessProviderOptions,
                callbackDispatcher);
        }

        public static async Task StaticDisposeAsync()
        {
            if (Instance is not null)
                await Instance.DisposeAsync();

            if (PlayDsProjectView.EventSourceModel.IsInitialized)
                PlayDsProjectView.EventSourceModel.Close();
        }

        /// <summary>
        ///     Re-establish the connection with a different access token, keeping the same provider
        ///     instance (and so its subscribers). Called when the operator signs in, changes or signs
        ///     out: the server reads the token when the connection is established, so the connection
        ///     has to be remade (closed and opened) rather than merely re-tokened. Does nothing before
        ///     the first <see cref="StaticInitialize"/>.
        /// </summary>
        /// <param name="accessToken">The new token, or null to connect unauthenticated.</param>
        public static async Task StaticReinitializeAsync(string? accessToken)
        {
            if (Instance is null || !Instance.IsInitialized)
                return;

            Instance.AccessToken = accessToken ?? @"";

            // Keep the UserName context param in step with who is signed in (informational: the
            // server authenticates by the token). ContextParams is reused by ReInitializeAsync.
            if (Authentication.OperatorSession.IsAuthenticated)
                Instance.ContextParams[@"UserName"] = Authentication.OperatorSession.UserName;

            await Instance.ReInitializeAsync();
        }

        #endregion

        #region protected functions        

        protected override async Task UnsubscribeAsync(bool clearClientSubscriptions)
        {
            var genericDataEngine = DsProject.Instance.DataEngine;
            genericDataEngine.ClearCache();            

            await base.UnsubscribeAsync(clearClientSubscriptions);
        }

        /// <summary>
        ///     On loop in working thread.
        /// </summary>
        /// <param name="cancellationToken"></param>
        protected override async Task DoWorkAsync(DateTime nowUtc, CancellationToken cancellationToken)
        {
            await base.DoWorkAsync(nowUtc, cancellationToken).ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested) return;
            var callbackDispatcher = CallbackDispatcher;
            if (callbackDispatcher is not null &&
                nowUtc - LastValueSubscriptionsUpdatedDateTimeUtc >= TimeSpan.FromMilliseconds(1000))
                try
                {
                    callbackDispatcher.BeginInvoke(ct =>
                    {
                        RaiseValueSubscriptionsUpdated();
                    });
                }
                catch (Exception)
                {
                }
        }

        #endregion
    }
}