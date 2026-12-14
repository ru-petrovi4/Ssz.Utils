using System;

namespace Ssz.Operator.Core.Licensing
{
    /// <summary>
    ///     The licence hook the core calls through. The core carries no licensing of its own and no
    ///     dependency on any licensing implementation: it only asks this facade. A deriving application
    ///     (the player, the designer) may plug in a concrete <see cref="IOperatorLicenseProvider"/> at
    ///     start-up; until it does, licensing is off - every option counts as held and resources load
    ///     the ordinary way.
    /// </summary>
    public static class OperatorLicensing
    {
        /// <summary>
        ///     The licence implementation supplied by the application, or null when none is plugged in
        ///     (licensing off). Set once at start-up, before anything licensed is used.
        /// </summary>
        public static IOperatorLicenseProvider? Provider { get; set; }

        /// <summary>
        ///     Whether an option is held. True when no provider is plugged in, so the core works
        ///     unrestricted unless an application turns licensing on.
        /// </summary>
        public static bool IsOptionLicensed(string optionCode) =>
            Provider?.IsOptionLicensed(optionCode) ?? true;

        /// <summary>
        ///     The bytes of a protected (e.g. encrypted) resource, as decoded by the provider, or null
        ///     when there is no provider or the provider does not supply this resource - the caller then
        ///     loads the resource the ordinary way.
        /// </summary>
        public static byte[]? TryGetResourceBytes(string avaresUri)
        {
            try
            {
                return Provider?.TryGetResourceBytes(avaresUri);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
