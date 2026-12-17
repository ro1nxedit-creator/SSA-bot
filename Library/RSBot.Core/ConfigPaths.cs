using System.IO;

namespace RSBot.Core;

/// <summary>
///     Helps to keep the writable folders of a runtime installation in place.
///     The data folder may come from a bundled payload (single executable distribution) and it does
///     not necessarily contain empty folders such as <c>Logs</c>, which then breaks the boot error
///     reporting.
/// </summary>
public static class ConfigPaths
{
    /// <summary>
    ///     Folder that contains the per profile configuration, the logs and the autologin data.
    /// </summary>
    public static string UserPath => Path.Combine(Kernel.BasePath, "User");

    /// <summary>
    ///     Folder that receives the log files of the data directory.
    /// </summary>
    public static string DataLogsPath => Path.Combine(Kernel.DataPath, "Logs");

    /// <summary>
    ///     Creates every runtime folder that must be writable.
    /// </summary>
    public static void EnsureRuntimeDirectories()
    {
        Ensure(Kernel.DataPath);
        Ensure(Path.Combine(Kernel.DataPath, "Logs"));
        Ensure(Path.Combine(Kernel.DataPath, "Plugins"));
        Ensure(Path.Combine(Kernel.DataPath, "Bots"));
        Ensure(Path.Combine(Kernel.DataPath, "Languages"));
        Ensure(Path.Combine(Kernel.DataPath, "Scripts"));
        Ensure(UserPath);
        Ensure(Path.Combine(UserPath, "Logs"));
        Ensure(Path.Combine(UserPath, "Logs", "Exceptions"));
    }

    private static void Ensure(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path))
                Directory.CreateDirectory(path);
        }
        catch
        {
            // ignored
        }
    }
}
