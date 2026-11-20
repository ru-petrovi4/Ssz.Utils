using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using AbsolutePath = Nuke.Common.IO.AbsolutePath;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Description of one Linux package (component of a product), from which .deb and/or .rpm are built.
/// </summary>
public sealed class LinuxPackage
{
    /// <summary>
    ///     Placeholder for <see cref="LinuxFile.LinuxPath"/>: systemd units directory.
    ///     /lib/systemd/system in .deb, /usr/lib/systemd/system in .rpm (on RPM distributions /lib is a symlink to /usr/lib).
    /// </summary>
    public const string SystemdUnitDir = "{SystemdUnitDir}";

    /// <summary>
    ///     Base name of package files without extension, e.g. "PromTest.CentralServer" -> PromTest.CentralServer.deb.
    ///     Also used as the name of temporary directories.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    ///     Package name, e.g. "PromTest-CentralServer".
    /// </summary>
    public required string PackageName { get; init; }

    public required string Description { get; init; }

    /// <summary>
    ///     Local directory with program files.
    /// </summary>
    public required AbsolutePath ProgramFilesSourceDir { get; init; }

    /// <summary>
    ///     Linux directory for program files, e.g. "/usr/sbin/Simcode.PromTest.CentralServer".
    /// </summary>
    public required string ProgramFilesDestinationDir { get; init; }

    /// <summary>
    ///     Files from <see cref="ProgramFilesSourceDir"/> with non-default Linux path or attributes.
    /// </summary>
    public IReadOnlyList<LinuxFile> ProgramFiles { get; init; } = [];

    /// <summary>
    ///     Local directory with program data (configuration), optional.
    /// </summary>
    public AbsolutePath? ProgramDataSourceDir { get; init; }

    /// <summary>
    ///     Linux directory for program data. Files under /etc are configuration files: not replaced on upgrade if changed.
    ///     Warning! Must not have the same name as <see cref="ProgramFilesDestinationDir"/>.
    /// </summary>
    public string? ProgramDataDestinationDir { get; init; }

    /// <summary>
    ///     Files from <see cref="ProgramDataSourceDir"/> with non-default Linux path or attributes.
    /// </summary>
    public IReadOnlyList<LinuxFile> ProgramData { get; init; } = [];

    /// <summary>
    ///     Empty folders to create when installing the package.
    /// </summary>
    public IReadOnlyList<LinuxFolder> LinuxFolders { get; init; } = [];

    /// <summary>
    ///     Create Linux user and group <see cref="UserName"/> on install.
    /// </summary>
    public bool CreateUser { get; init; }

    public string? UserName { get; init; }

    /// <summary>
    ///     Enable and start systemd service <see cref="ServiceName"/> on install, stop on removal.
    ///     The unit file must be included in the package (see <see cref="SystemdUnitDir"/>).
    /// </summary>
    public bool InstallService { get; init; }

    public string? ServiceName { get; init; }

    /// <summary>
    ///     Additional scripts for the .deb package ($1: configure, remove, purge, upgrade...).
    /// </summary>
    public LinuxPackageScripts DebScripts { get; init; } = new();

    /// <summary>
    ///     Additional scripts for the .rpm package ($1: number of installed versions after the operation).
    /// </summary>
    public LinuxPackageScripts RpmScripts { get; init; } = new();

    /// <summary>
    ///     Build .deb package (Astra Linux, Debian, Ubuntu).
    /// </summary>
    public bool BuildDeb { get; init; } = true;

    /// <summary>
    ///     Build .rpm package (RED OS, ALT, ROSA...).
    /// </summary>
    public bool BuildRpm { get; init; }

    /// <summary>
    ///     Sign executable files in <see cref="ProgramFilesSourceDir"/> for Astra Linux SE (.deb only).
    /// </summary>
    public bool AstraSign { get; init; } = true;

    public override string ToString() => PackageName;
}

public sealed class LinuxPackageScripts
{
    public string? PreInstall { get; init; }

    public string? PostInstall { get; init; }

    public string? PreRemove { get; init; }

    public string? PostRemove { get; init; }
}

/// <summary>
///     File with non-default Linux path or attributes.
/// </summary>
/// <param name="SourcePath">Path relative to the source directory, e.g. "Simcode.PromTest.CentralServer.service".</param>
/// <param name="LinuxPath">Full Linux path, can contain <see cref="LinuxPackage.SystemdUnitDir"/>. Null - default path.</param>
/// <param name="Mode">Octal file mode, e.g. "755". Null - default mode.</param>
public sealed record LinuxFile(string SourcePath, string? LinuxPath = null, string? Mode = null, string? Owner = null, string? Group = null)
{
    internal ITaskItem ToTaskItem(string systemdUnitDir)
    {
        var metadata = new Dictionary<string, string>
        {
            ["CopyToPublishDirectory"] = "Always",
            ["Link"] = SourcePath.Replace('\\', '/'),
        };
        if (LinuxPath is not null)
            metadata["LinuxPath"] = LinuxPath.Replace(LinuxPackage.SystemdUnitDir, systemdUnitDir);
        if (Mode is not null)
            metadata["LinuxFileMode"] = Mode;
        if (Owner is not null)
            metadata["Owner"] = Owner;
        if (Group is not null)
            metadata["Group"] = Group;
        return new TaskItem(SourcePath, metadata);
    }
}

/// <summary>
///     Empty folder to create when installing the package.
/// </summary>
public sealed record LinuxFolder(string Path, string Owner = "root", string Group = "root", bool RemoveOnUninstall = false)
{
    internal ITaskItem ToTaskItem()
    {
        return new TaskItem(Path, new Dictionary<string, string>
        {
            ["Owner"] = Owner,
            ["Group"] = Group,
            ["RemoveOnUninstall"] = RemoveOnUninstall ? "true" : "false",
        });
    }
}
