using Nuke.Common;
using Nuke.Common.IO;
using Serilog;
using Ssz.Packaging.Targets;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Builds .deb packages (Astra Linux, Debian, Ubuntu). If the build also implements <see cref="ISignAstra"/>,
///     executable files are signed for Astra Linux SE.
/// </summary>
public interface IPackDeb : ILinuxPackagesBuild
{
    /// <summary>
    ///     Debian architecture: amd64, arm64, all...
    /// </summary>
    string DebPackageArchitecture => "amd64";

    string DebSection => "misc";

    string DebPriority => "optional";

    Target PackDeb => _ => _
        .Description("Builds .deb packages")
        .DependsOn<ILinuxPackagesBuild>(x => x.PreparePackageFiles)        
        .Executes(() =>
        {
            PackagesOutputDirectory.CreateDirectory();            

            foreach (LinuxPackage package in LinuxPackages.Where(p => p.BuildDeb))
            {
                AbsolutePath programFilesDir = package.ProgramFilesSourceDir;
                AbsolutePath debPath = PackagesOutputDirectory / (package.FileName + ".deb");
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
        });

    Target PackDebAstra => _ => _
        .Description("Builds .deb packages")
        .DependsOn<ILinuxPackagesBuild>(x => x.PreparePackageFiles)
        .TryDependsOn<ISignAstra>(x => x.SignAstra)
        .Executes(() =>
        {
            PackagesOutputDirectory.CreateDirectory();
            var signAstra = this as ISignAstra;
            if (signAstra is null)
                Log.Warning("Astra Linux signing is not configured for this build, .deb packages contain unsigned files");

            foreach (LinuxPackage package in LinuxPackages.Where(p => p.BuildDeb))
            {
                AbsolutePath programFilesDir = signAstra?.GetDebProgramFilesDir(package) ?? package.ProgramFilesSourceDir;
                AbsolutePath debPath = PackagesOutputDirectory / (package.FileName + ".deb");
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

            // Signed copies are not needed anymore. Deleting them guarantees, that a later run with skipped SignAstra
            // fails instead of packing stale signed files.
            signAstra?.AstraSignedDirectory.DeleteDirectory();
        });
}
