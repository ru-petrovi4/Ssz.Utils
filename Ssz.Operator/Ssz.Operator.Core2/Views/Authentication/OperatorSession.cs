using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Ssz.Operator.Core.DataAccess;

namespace Ssz.Operator.Core.Authentication
{
    /// <summary>
    ///     The running application's current operator session: who is signed in and the token the
    ///     data provider writes with. There is one session for the whole process.
    ///     <para>
    ///         The sign-in mechanism itself (<see cref="IOperatorAuthentication"/>) is supplied by
    ///         the application layer through <see cref="AuthenticationFactory"/>, so the core does
    ///         not depend on the identity-client packages.
    ///     </para>
    ///     <para>
    ///         Signing in, changing operator or signing out re-initializes
    ///         <see cref="DsDataAccessProvider"/> with the new token - the server reads the token
    ///         when the connection is established - and every value written afterwards also carries
    ///         the live token. Whether a write is allowed is decided by the server, not here.
    ///     </para>
    /// </summary>
    public static class OperatorSession
    {
        #region public functions

        /// <summary>
        ///     Set by the application layer before the session is created. Given the host's service
        ///     provider, it builds the concrete sign-in mechanism. When it is left null the session
        ///     stays unavailable and the sign-in affordance is hidden (e.g. the developer build or
        ///     the designer).
        /// </summary>
        public static Func<IServiceProvider, IOperatorAuthentication>? AuthenticationFactory { get; set; }

        /// <summary>
        ///     The sign-in mechanism for this session, or null while none is configured.
        /// </summary>
        public static IOperatorAuthentication? Authentication { get; private set; }

        /// <summary>
        ///     Raised on the UI thread whenever the signed-in state changes.
        /// </summary>
        public static event Action? Changed;

        /// <summary>
        ///     Whether a sign-in mechanism is configured for this session.
        /// </summary>
        public static bool IsAvailable => Authentication is not null;

        /// <summary>
        ///     The current access token, or null while nobody is signed in.
        /// </summary>
        public static string? AccessToken => Authentication?.AccessToken;

        /// <summary>
        ///     True while an operator is signed in with a valid token.
        /// </summary>
        public static bool IsAuthenticated => Authentication?.IsAuthenticated ?? false;

        /// <summary>
        ///     The signed-in operator's display name, or an empty string while nobody is signed in.
        /// </summary>
        public static string UserName => Authentication?.UserName ?? @"";

        /// <summary>
        ///     Build the sign-in mechanism from <see cref="AuthenticationFactory"/>. Safe to call
        ///     when no factory is set (the session then stays unavailable). Safe to call once.
        /// </summary>
        public static void Create(IServiceProvider serviceProvider, ILogger? logger = null)
        {
            if (Authentication is not null)
                return;
            if (AuthenticationFactory is null)
                return;

            try
            {
                IOperatorAuthentication authentication = AuthenticationFactory(serviceProvider);
                Authentication = authentication;
                authentication.StateChanged += RaiseChanged;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, @"The operator sign-in mechanism could not be created.");
            }
        }

        /// <summary>
        ///     Sign in with a login and a password, then re-connect the data provider with the new
        ///     token so writes carry the signed-in operator's identity.
        /// </summary>
        public static async Task<OperatorLogonResult> LogonAsync(string userName, string password,
            CancellationToken cancellationToken = default)
        {
            if (Authentication is null)
                return OperatorLogonResult.Fail(@"Authentication is not configured.");

            OperatorLogonResult result = await Authentication.LogonAsync(userName, password, cancellationToken);
            if (result.Succeeded)
                await ReinitializeDataProviderAsync();
            return result;
        }

        /// <summary>
        ///     Sign in as the current operating-system account, then re-connect the data provider.
        /// </summary>
        public static async Task<OperatorLogonResult> LogonAsCurrentWindowsUserAsync(
            CancellationToken cancellationToken = default)
        {
            if (Authentication is null)
                return OperatorLogonResult.Fail(@"Authentication is not configured.");

            OperatorLogonResult result = await Authentication.LogonAsCurrentWindowsUserAsync(cancellationToken);
            if (result.Succeeded)
                await ReinitializeDataProviderAsync();
            return result;
        }

        /// <summary>
        ///     Sign out, then re-connect the data provider without a token (writes revert to the
        ///     unauthenticated state the server grants, usually read-only).
        /// </summary>
        public static async Task LogoutAsync(CancellationToken cancellationToken = default)
        {
            if (Authentication is null)
                return;

            await Authentication.LogoutAsync(cancellationToken);
            await ReinitializeDataProviderAsync();
        }

        #endregion

        #region private functions

        private static async Task ReinitializeDataProviderAsync()
        {
            try
            {
                await DsDataAccessProvider.StaticReinitializeAsync(AccessToken);
            }
            catch (Exception ex)
            {
                DsProject.LoggersSet?.Logger.LogError(ex,
                    @"The data provider could not be re-connected after the operator session changed.");
            }
        }

        private static void RaiseChanged()
        {
            void Invoke()
            {
                try
                {
                    Changed?.Invoke();
                }
                catch (Exception ex)
                {
                    DsProject.LoggersSet?.Logger.LogError(ex, @"An operator-session change handler failed.");
                }
            }

            if (Dispatcher.UIThread.CheckAccess())
                Invoke();
            else
                Dispatcher.UIThread.Post(Invoke);
        }

        #endregion
    }
}
