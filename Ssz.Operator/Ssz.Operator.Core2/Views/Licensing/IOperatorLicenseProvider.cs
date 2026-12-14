namespace Ssz.Operator.Core.Licensing
{
    /// <summary>
    ///     A licensing implementation plugged into the core by a deriving application through
    ///     <see cref="OperatorLicensing.Provider"/>. The core never implements this itself - the
    ///     concrete implementation (native licence library, encrypted resources, option codes) lives
    ///     in the application's own repository.
    /// </summary>
    public interface IOperatorLicenseProvider
    {
        /// <summary>
        ///     Whether the option with the given code is held.
        /// </summary>
        bool IsOptionLicensed(string optionCode);

        /// <summary>
        ///     The bytes of a resource addressed by its <c>avares://Assembly/path</c> URI, decoded
        ///     (e.g. decrypted) as the licence requires. Returns null when this resource is not one the
        ///     provider supplies, so the caller falls back to loading it the ordinary way.
        /// </summary>
        byte[]? TryGetResourceBytes(string avaresUri);
    }
}
