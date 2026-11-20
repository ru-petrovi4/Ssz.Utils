using Nuke.Common;
using Nuke.Common.IO;
using Serilog;
using Ssz.Packaging.Targets.Astra;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Signs executable files of .deb packages for Astra Linux SE (closed software environment, digsig).
///     Files are signed on a remote Astra Linux machine with bsign-integrator (see AstraSignTask),
///     the secret key and its password never leave that machine.
///     Signed copies are placed into <see cref="AstraSignedDirectory"/>, source directories are not modified.
/// </summary>
public interface ISignAstra : ILinuxPackagesBuild
{
    [Parameter("Sign .deb packages for Astra Linux SE, default: true")]
    bool? AstraSign => TryGetValue<bool?>(() => AstraSign);

    [Parameter("ssh host (or alias from ~/.ssh/config) of the Astra Linux signing machine with bsign-integrator; key-based ssh login is required")]
    string? AstraSignSshHost => TryGetValue(() => AstraSignSshHost);

    [Parameter("Path to the GPG secret key file on the signing machine")]
    string? AstraSignSecretKeyFile => TryGetValue(() => AstraSignSecretKeyFile);

    [Parameter("Path to the file with the secret key password on the signing machine")]
    string? AstraSignPasswordFile => TryGetValue(() => AstraSignPasswordFile);

    [Parameter("Space-separated public keys on the signing machine, imported before the secret key")]
    string? AstraSignRootKeyFiles => TryGetValue(() => AstraSignRootKeyFiles) ??
        "/etc/digsig/primary_key_2018.gpg /etc/digsig/partners_rbt_root_key_2018.gpg";

    bool IsAstraSignEnabled => AstraSign ?? true;

    AbsolutePath AstraSignedDirectory => TemporaryDirectory / "AstraSigned";

    IEnumerable<LinuxPackage> AstraSignPackages => LinuxPackages.Where(p => p.BuildDeb && p.AstraSign);

    Target SignAstra => _ => _
        .Description("Signs executable files of .deb packages for Astra Linux SE")
        .DependsOn<ILinuxPackagesBuild>(x => x.PreparePackageFiles)
        .OnlyWhenDynamic(() => IsAstraSignEnabled)
        .Requires(() => AstraSignSshHost)
        .Requires(() => AstraSignSecretKeyFile)
        .Requires(() => AstraSignPasswordFile)
        .Executes(() =>
        {
            AstraSignedDirectory.CreateOrCleanDirectory();

            foreach (LinuxPackage package in AstraSignPackages)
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

    /// <summary>
    ///     Directory with program files for the .deb package: signed copy, if signing is enabled.
    /// </summary>
    AbsolutePath GetDebProgramFilesDir(LinuxPackage package)
    {
        if (!IsAstraSignEnabled || !package.AstraSign)
            return package.ProgramFilesSourceDir;

        AbsolutePath signedDir = AstraSignedDirectory / package.FileName;
        Assert.True(signedDir.DirectoryExists(),
            $"No signed files for {package} in {signedDir}. Run target SignAstra (do not skip it) or disable signing: --astra-sign false");
        return signedDir;
    }
}
