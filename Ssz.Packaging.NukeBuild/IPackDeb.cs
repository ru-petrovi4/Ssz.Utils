using Nuke.Common;
using Nuke.Common.IO;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Builds plain .deb packages (Debian, Ubuntu, Astra Linux without closed software environment): files are not signed.
///     For .deb packages with files signed for Astra Linux SE use <see cref="IPackDebAstra"/>.
/// </summary>
public interface IPackDeb : IDebPackagesBuild
{
    /// <summary>
    ///     Directory for .deb packages. Default: <see cref="ILinuxPackagesBuild.PackagesOutputDirectory"/>.
    ///     If the build also implements <see cref="IPackDebAstra"/>, the directories must differ: the file names are the same.
    /// </summary>
    AbsolutePath DebOutputDirectory => PackagesOutputDirectory;

    Target PackDeb => _ => _
        .Description("Builds .deb packages (files are not signed)")
        .DependsOn<ILinuxPackagesBuild>(x => x.PreparePackageFiles)
        .Executes(() => BuildDebPackages(DebOutputDirectory, package => package.ProgramFilesSourceDir));
}
