using Nuke.Common;
using Nuke.Common.IO;
using Serilog;
using Ssz.Packaging.Targets;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Builds .rpm packages (RED OS, ALT Linux, ROSA, Fedora, RHEL...) for packages with <see cref="LinuxPackage.BuildRpm"/>.
///     Files are not signed for Astra Linux.
/// </summary>
public interface IPackRpm : ILinuxPackagesBuild
{
    /// <summary>
    ///     RPM architecture: x86_64, aarch64, noarch...
    /// </summary>
    string RpmPackageArchitecture => "x86_64";

    Target PackRpm => _ => _
        .Description("Builds .rpm packages")
        .DependsOn<ILinuxPackagesBuild>(x => x.PreparePackageFiles)
        .Executes(() =>
        {
            PackagesOutputDirectory.CreateDirectory();

            foreach (LinuxPackage package in LinuxPackages.Where(p => p.BuildRpm))
            {
                AbsolutePath rpmPath = PackagesOutputDirectory / (package.FileName + ".rpm");
                Log.Information("Building {RpmPath} from {Dir}", rpmPath, package.ProgramFilesSourceDir);

                NukeBuildEngine.Execute(
                    new RpmTask
                    {
                        ProgramFiles_SourceDir = package.ProgramFilesSourceDir,
                        ProgramFiles_DestinationDir = package.ProgramFilesDestinationDir,
                        ProgramFiles_Metadata = package.ProgramFiles.Select(f => f.ToTaskItem("/usr/lib/systemd/system")).ToArray(),
                        ProgramData_SourceDir = package.ProgramDataSourceDir,
                        ProgramData_DestinationDir = package.ProgramDataDestinationDir,
                        ProgramData_Metadata = package.ProgramData.Select(f => f.ToTaskItem("/usr/lib/systemd/system")).ToArray(),
                        LinuxFolders = package.LinuxFolders.Select(f => f.ToTaskItem()).ToArray(),
                        RpmPath = rpmPath,
                        RpmCpioPath = TemporaryDirectory / (package.FileName + ".rpm.cpio"),
                        Version = PackagesUpstreamVersion,
                        Release = PackagesRelease,
                        PackageName = package.PackageName,
                        Vendor = PackagesVendor,
                        Description = package.Description,
                        Url = PackagesHomepage,
                        RpmPackageArchitecture = RpmPackageArchitecture,
                        CreateUser = package.CreateUser,
                        UserName = package.UserName,
                        InstallService = package.InstallService,
                        ServiceName = package.ServiceName,
                        PreInstallScript = package.RpmScripts.PreInstall,
                        PostInstallScript = package.RpmScripts.PostInstall,
                        PreRemoveScript = package.RpmScripts.PreRemove,
                        PostRemoveScript = package.RpmScripts.PostRemove,
                    },
                    $"Building {rpmPath}");
            }
        });
}
