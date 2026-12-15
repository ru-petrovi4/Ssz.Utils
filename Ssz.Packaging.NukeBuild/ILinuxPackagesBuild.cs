using Nuke.Common;
using Nuke.Common.IO;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Base NUKE component of a product with Linux installers.
///     The product build describes its packages (<see cref="LinuxPackages"/>) and implements <see cref="PreparePackageFiles"/>,
///     which puts files into <see cref="LinuxPackage.ProgramFilesSourceDir"/> and <see cref="LinuxPackage.ProgramDataSourceDir"/>.
///     Packages are built by <see cref="IPackDeb"/> (plain .deb), <see cref="IPackDebAstra"/> (.deb with files signed for Astra Linux SE)
///     and <see cref="IPackRpm"/>. The build implements the needed ones.
/// </summary>
public interface ILinuxPackagesBuild : INukeBuild
{
    /// <summary>
    ///     Packages of the product.
    /// </summary>
    IReadOnlyList<LinuxPackage> LinuxPackages { get; }

    /// <summary>
    ///     Upstream version, e.g. "1.0.0". Must not contain '-'.
    /// </summary>
    string PackagesUpstreamVersion { get; }

    /// <summary>
    ///     Directory for built packages.
    /// </summary>
    AbsolutePath PackagesOutputDirectory { get; }

    /// <summary>
    ///     Package vendor: Maintainer (.deb), Vendor (.rpm).
    /// </summary>
    string PackagesVendor { get; }

    /// <summary>
    ///     Homepage (.deb), URL (.rpm).
    /// </summary>
    string? PackagesHomepage => null;

    /// <summary>
    ///     Release (package build number). Default: build time yyyyMMddHHmm. Must not contain '-'.
    /// </summary>
    [Parameter("Package release (build number), default: build time yyyyMMddHHmm")]
    string PackagesRelease => TryGetValue(() => PackagesRelease) ?? LinuxPackagesBuildDefaults.BuildTimestamp;

    /// <summary>
    ///     Full version: Version of .deb, Version-Release of .rpm.
    /// </summary>
    string PackagesVersion => PackagesUpstreamVersion + "-" + PackagesRelease;

    /// <summary>
    ///     Prepares files of all packages. Implemented by the product build.
    /// </summary>
    Target PreparePackageFiles { get; }
}

internal static class LinuxPackagesBuildDefaults
{
    /// <summary>
    ///     Computed once, so all packages of one build have the same release.
    /// </summary>
    public static readonly string BuildTimestamp = DateTime.Now.ToString("yyyyMMddHHmm");
}
