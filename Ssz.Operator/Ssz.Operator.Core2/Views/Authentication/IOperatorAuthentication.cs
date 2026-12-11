using System;
using System.Threading;
using System.Threading.Tasks;

namespace Ssz.Operator.Core.Authentication
{
    /// <summary>
    ///     The operator sign-in mechanism. The concrete implementation lives in the application
    ///     layer (it talks to the identity server through the CDT.AuthClient packages); the core
    ///     only ever sees this abstraction, so it carries no dependency on those packages.
    ///     <para>
    ///         After a successful sign-in the implementation keeps the access token valid on its
    ///         own (renews it before it expires, signs in again if the server rejects the refresh
    ///         token). <see cref="AccessToken"/> therefore has to be read fresh each time it is
    ///         needed rather than cached.
    ///     </para>
    /// </summary>
    public interface IOperatorAuthentication
    {
        /// <summary>
        ///     The current access token, or null while nobody is signed in.
        /// </summary>
        string? AccessToken { get; }

        /// <summary>
        ///     True while there is a valid, unexpired token.
        /// </summary>
        bool IsAuthenticated { get; }

        /// <summary>
        ///     The signed-in operator's display name, or an empty string while nobody is signed in.
        /// </summary>
        string UserName { get; }

        /// <summary>
        ///     Whether signing in as the current operating-system (Windows) account is offered.
        /// </summary>
        bool SupportsCurrentWindowsUser { get; }

        /// <summary>
        ///     Raised whenever the signed-in state changes (sign-in, sign-out, a rejected refresh).
        ///     May be raised from a background thread; subscribers that touch the UI marshal it
        ///     themselves. <see cref="OperatorSession"/> already marshals its own
        ///     <see cref="OperatorSession.Changed"/> event onto the UI thread.
        /// </summary>
        event Action? StateChanged;

        /// <summary>
        ///     Sign in with a login and a password.
        /// </summary>
        Task<OperatorLogonResult> LogonAsync(string userName, string password, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Sign in as the current operating-system (Windows) account. Only meaningful when
        ///     <see cref="SupportsCurrentWindowsUser"/> is true.
        /// </summary>
        Task<OperatorLogonResult> LogonAsCurrentWindowsUserAsync(CancellationToken cancellationToken = default);

        /// <summary>
        ///     Sign out: drop the token and stop keeping the session alive.
        /// </summary>
        Task LogoutAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>
    ///     The outcome of a sign-in attempt. No exception is thrown for a refused sign-in: the
    ///     refusal is reported here.
    /// </summary>
    public readonly struct OperatorLogonResult
    {
        /// <summary>
        ///     The sign-in succeeded and a token is available.
        /// </summary>
        public bool Succeeded { get; private init; }

        /// <summary>
        ///     The server refused the credentials (wrong login or password, or a client that is not
        ///     allowed). As opposed to the server simply being unreachable.
        /// </summary>
        public bool Rejected { get; private init; }

        /// <summary>
        ///     A message describing the failure, for display to the operator; null on success.
        /// </summary>
        public string? ErrorMessage { get; private init; }

        public static OperatorLogonResult Ok() => new() { Succeeded = true };

        public static OperatorLogonResult Reject(string? errorMessage) =>
            new() { Rejected = true, ErrorMessage = errorMessage };

        public static OperatorLogonResult Fail(string? errorMessage) =>
            new() { ErrorMessage = errorMessage };
    }
}
