using Nuke.Common;
using Nuke.Common.IO;
using Serilog;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Builds all Linux installers of the product: .deb (<see cref="IPackDeb"/>) and .rpm (<see cref="IPackRpm"/>),
///     whichever of them the build implements, and creates an empty "Release Notes {version}.txt".
/// </summary>
public interface IPackLinux : ILinuxPackagesBuild
{
    Target PackLinux => _ => _
        .Description("Builds all Linux installers")
        .TryDependsOn<IPackDeb>(x => x.PackDeb)
        .TryDependsOn<IPackRpm>(x => x.PackRpm)
        .Executes(() =>
        {
            AbsolutePath releaseNotes = PackagesOutputDirectory / $"Release Notes {PackagesVersion}.txt";
            if (!releaseNotes.FileExists())
                File.WriteAllText(releaseNotes, string.Empty); // Nuke WriteAllText adds a line break

            Log.Information("Installers {Version} are in {Dir}", PackagesVersion, PackagesOutputDirectory);
        });
}
