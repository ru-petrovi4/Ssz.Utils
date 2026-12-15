using Nuke.Common;
using Nuke.Common.IO;
using Serilog;
using Ssz.Packaging.Targets.Astra;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Builds .deb packages for Astra Linux SE (closed software environment, digsig): first signs executable files
///     (<see cref="SignAstra"/>), then packs the signed files into .deb (<see cref="PackDebAstra"/>).
///     Files are signed on a remote Astra Linux machine with bsign-integrator (see AstraSignTask),
///     the secret key and its password never leave that machine.
///     Signed copies are placed into <see cref="AstraSignedDirectory"/>, source directories are not modified.
///     For plain .deb packages without signing use <see cref="IPackDeb"/>.
/// </summary>
public interface IPackDebAstra : IDebPackagesBuild
{
    [Parameter("ssh host (or alias from ~/.ssh/config) of the Astra Linux signing machine with bsign-integrator; key-based ssh login is required")]
    string? AstraSignSshHost => TryGetValue(() => AstraSignSshHost);

    [Parameter("Path to the GPG secret key file on the signing machine")]
    string? AstraSignSecretKeyFile => TryGetValue(() => AstraSignSecretKeyFile);

    [Parameter("Path to the file with the secret key password on the signing machine")]
    string? AstraSignPasswordFile => TryGetValue(() => AstraSignPasswordFile);

    [Parameter("Space-separated public keys on the signing machine, imported before the secret key")]
    string? AstraSignRootKeyFiles => TryGetValue(() => AstraSignRootKeyFiles) ??
        "/etc/digsig/primary_key_2018.gpg /etc/digsig/partners_rbt_root_key_2018.gpg";

    /// <summary>
    ///     Signed copies of program files, one subdirectory per package (<see cref="LinuxPackage.FileName"/>).
    /// </summary>
    AbsolutePath AstraSignedDirectory => TemporaryDirectory / "AstraSigned";

    /// <summary>
    ///     Directory for .deb packages. Default: <see cref="ILinuxPackagesBuild.PackagesOutputDirectory"/>.
    ///     If the build also implements <see cref="IPackDeb"/>, the directories must differ: the file names are the same.
    /// </summary>
    AbsolutePath DebAstraOutputDirectory => PackagesOutputDirectory;

    Target SignAstra => _ => _
        .Description("Signs executable files of .deb packages for Astra Linux SE")
        .DependsOn<ILinuxPackagesBuild>(x => x.PreparePackageFiles)
        .Requires(() => AstraSignSshHost)
        .Requires(() => AstraSignSecretKeyFile)
        .Requires(() => AstraSignPasswordFile)
        .Executes(() =>
        {
            AstraSignedDirectory.CreateOrCleanDirectory();

            foreach (LinuxPackage package in LinuxPackages)
            {
                Log.Information("Signing {Package} for Astra Linux", package);
                NukeBuildEngine.Execute(
                    new AstraSignTask
                    {
                        SourceDir = package.ProgramFilesSourceDir,
                        DestinationDir = AstraSignedDirectory / package.FileName,
                        SshHost = AstraSignSshHost,
                        SecretKeyFile = AstraSignSecretKeyFile,
                        PasswordFile = AstraSignPasswordFile,
                        RootKeyFiles = AstraSignRootKeyFiles ?? string.Empty,
                    },
                    $"Astra Linux signing of {package}");
            }
        });

    Target PackDebAstra => _ => _
        .Description("Builds .deb packages with files signed for Astra Linux SE")
        .DependsOn(SignAstra)
        .Executes(() =>
        {
            BuildDebPackages(DebAstraOutputDirectory, GetSignedProgramFilesDir);

            // Signed copies are not needed anymore. Deleting them guarantees, that a later run with skipped SignAstra
            // fails instead of packing stale signed files.
            AstraSignedDirectory.DeleteDirectory();
        });

    /// <summary>
    ///     Signed copy of program files of the package.
    /// </summary>
    AbsolutePath GetSignedProgramFilesDir(LinuxPackage package)
    {
        AbsolutePath signedDir = AstraSignedDirectory / package.FileName;
        Assert.True(signedDir.DirectoryExists(),
            $"No signed files for {package} in {signedDir}. Run target SignAstra (do not skip it).");
        return signedDir;
    }
}
