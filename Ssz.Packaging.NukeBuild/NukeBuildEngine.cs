using Microsoft.Build.Framework;
using Nuke.Common;
using Serilog;

namespace Ssz.Packaging.NukeBuild;

/// <summary>
///     Runs MSBuild tasks from Ssz.Packaging.Targets outside MSBuild, messages go to the NUKE log.
/// </summary>
internal sealed class NukeBuildEngine : IBuildEngine
{
    public int ErrorsCount { get; private set; }

    public bool ContinueOnError => false;

    public int LineNumberOfTaskNode => 0;

    public int ColumnNumberOfTaskNode => 0;

    public string ProjectFileOfTaskNode => "NUKE";

    public bool BuildProjectFile(string projectFileName, string[] targetNames, System.Collections.IDictionary globalProperties, System.Collections.IDictionary targetOutputs)
    {
        throw new NotSupportedException();
    }

    public void LogCustomEvent(CustomBuildEventArgs e)
    {
        Log.Debug("{Message}", e.Message);
    }

    public void LogErrorEvent(BuildErrorEventArgs e)
    {
        ErrorsCount += 1;
        Log.Error("{Message}", e.Message);
    }

    public void LogMessageEvent(BuildMessageEventArgs e)
    {
        if (e.Importance == MessageImportance.Low)
            Log.Debug("{Message}", e.Message);
        else
            Log.Information("{Message}", e.Message);
    }

    public void LogWarningEvent(BuildWarningEventArgs e)
    {
        Log.Warning("{Message}", e.Message);
    }

    /// <summary>
    ///     Executes the task and fails the build, if the task fails or logs errors.
    /// </summary>
    public static void Execute(Microsoft.Build.Utilities.Task task, string description)
    {
        var engine = new NukeBuildEngine();
        task.BuildEngine = engine;
        bool succeeded = task.Execute();
        Assert.True(succeeded && engine.ErrorsCount == 0, $"{description}: failed, see messages above.");
    }
}
