using Nuke.Common.IO;
using Serilog;
using Ssz.Packaging.Targets;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Common part of .deb packaging: <see cref="IPackDeb"/> (plain .deb) and <see cref="IPackDebAstra"/> (.deb with files signed for Astra Linux SE).
///     A build implements one of them or both.
/// </summary>
public interface IDebPackagesBuild : ILinuxPackagesBuild
{
    /// <summary>
    ///     Debian architecture: amd64, arm64, all...
    /// </summary>
    string DebPackageArchitecture => "amd64";

    string DebSection => "misc";

    string DebPriority => "optional";

    /// <summary>
    ///     Builds .deb packages of all <see cref="ILinuxPackagesBuild.LinuxPackages"/>.
    /// </summary>
    /// <param name="outputDirectory">Directory for the .deb files.</param>
    /// <param name="getProgramFilesDir">Directory with program files of the package (source or signed copy).</param>
    void BuildDebPackages(AbsolutePath outputDirectory, Func<LinuxPackage, AbsolutePath> getProgramFilesDir)
    {
        outputDirectory.CreateDirectory();

        foreach (LinuxPackage package in LinuxPackages)
        {
            AbsolutePath programFilesDir = getProgramFilesDir(package);
            AbsolutePath debPath = outputDirectory / (package.FileName + ".deb");
            Log.Information("Building {DebPath} from {Dir}", debPath, programFilesDir);

            NukeBuildEngine.Execute(
                new DebTask
                {
                    ProgramFiles_SourceDir = programFilesDir,
                    ProgramFiles_DestinationDir = package.ProgramFilesDestinationDir,
                    ProgramFiles_Metadata = package.ProgramFiles.Select(f => f.ToTaskItem("/lib/systemd/system")).ToArray(),
                    ProgramData_SourceDir = package.ProgramDataSourceDir,
                    ProgramData_DestinationDir = package.ProgramDataDestinationDir,
                    ProgramData_Metadata = package.ProgramData.Select(f => f.ToTaskItem("/lib/systemd/system")).ToArray(),
                    LinuxFolders = package.LinuxFolders.Select(f => f.ToTaskItem()).ToArray(),
                    DebPath = debPath,
                    DebTarPath = TemporaryDirectory / (package.FileName + ".deb.tar"),
                    DebTarXzPath = TemporaryDirectory / (package.FileName + ".deb.tar.xz"),
                    Version = PackagesVersion,
                    PackageName = package.PackageName,
                    Maintainer = PackagesVendor,
                    Description = package.Description,
                    DebPackageArchitecture = DebPackageArchitecture,
                    Section = DebSection,
                    Homepage = PackagesHomepage,
                    Priority = DebPriority,
                    CreateUser = package.CreateUser,
                    UserName = package.UserName,
                    InstallService = package.InstallService,
                    ServiceName = package.ServiceName,
                    PreInstallScript = package.DebScripts.PreInstall,
                    PostInstallScript = package.DebScripts.PostInstall,
                    PreRemoveScript = package.DebScripts.PreRemove,
                    PostRemoveScript = package.DebScripts.PostRemove,
                },
                $"Building {debPath}");
        }
    }
}
