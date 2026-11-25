using Nuke.Common;
using Nuke.Common.IO;
using System;
using System.Collections.Generic;
using System.Text;

namespace Ssz.Packaging.NukeBuild;

public static class Helpers
{
    /// <summary>
    ///     Creates all directories and subdirectories in the specified path unless they
    ///     already exist.
    /// </summary>
    /// <param name="sourceDirectory"></param>
    /// <param name="targetDirectory"></param>
    /// <param name="exclude"></param>
    public static void CopyFiles(AbsolutePath sourceDirectory, AbsolutePath targetDirectory, Func<string, bool>? exclude = null)
    {
        Assert.True(sourceDirectory.DirectoryExists(), $"Каталог не найден: {sourceDirectory}");
        foreach (string file in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            if (exclude?.Invoke(file) == true)
                continue;
            string targetFile = Path.Combine(targetDirectory, Path.GetRelativePath(sourceDirectory, file));
            Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
            File.Copy(file, targetFile, overwrite: true);
        }
    }
}
