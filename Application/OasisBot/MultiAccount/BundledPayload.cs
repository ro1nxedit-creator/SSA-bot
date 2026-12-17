using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Threading;
using RSBot.Core;

namespace RSBot.MultiAccount;

/// <summary>
///     Supports the single executable distribution: the whole <c>Data</c> folder (plugins, botbases,
///     languages, scripts, python runtime) plus the native helpers are embedded into the executable
///     as a zip resource and extracted once into <c>%LOCALAPPDATA%\SSABot\payload\&lt;version&gt;</c>.
///     When a normal portable build is used (a Data folder next to the exe) nothing is extracted.
/// </summary>
public static class BundledPayload
{
    /// <summary>
    ///     Logical name of the embedded payload resource (see OasisBot.csproj).
    /// </summary>
    private const string ResourceName = "SSABot.Payload.zip";

    private static readonly object _sync = new object();
    private static bool _initialized;

    public static string PayloadRoot { get; private set; } = string.Empty;

    public static bool IsBundled => !string.IsNullOrEmpty(PayloadRoot);

    public static void Init()
    {
        lock (_sync)
        {
            if (_initialized)
                return;

            _initialized = true;

            try
            {
                var localData = Path.Combine(Kernel.BasePath, "Data");
                if (Directory.Exists(localData))
                {
                    // Portable / developer layout.
                    Kernel.DataPath = localData;
                    Kernel.NativePath = Kernel.BasePath;
                    ConfigPaths.EnsureRuntimeDirectories();
                    return;
                }

                var environmentOverride = Environment.GetEnvironmentVariable("SSABOT_DATA_DIR");
                if (!string.IsNullOrEmpty(environmentOverride) && Directory.Exists(environmentOverride))
                {
                    Kernel.DataPath = environmentOverride;
                    Kernel.NativePath = environmentOverride;
                    PayloadRoot = environmentOverride;
                    return;
                }

                var assembly = Assembly.GetExecutingAssembly();
                var resource = assembly.GetManifestResourceStream(ResourceName);
                if (resource == null)
                {
                    // Nothing bundled: keep the default (<base>/Data) and let the normal boot report it.
                    Kernel.DataPath = localData;
                    Kernel.NativePath = Kernel.BasePath;
                    return;
                }

                var version = assembly.GetName().Version?.ToString() ?? "0.0.0.0";
                var root = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SSABot",
                    "payload",
                    version
                );

                Extract(resource, root);

                PayloadRoot = root;
                Kernel.DataPath = Path.Combine(root, "Data");
                Kernel.NativePath = root;

                // The packaged data folder does not contain empty folders, so create the writable
                // ones (Logs, ...) right away.
                ConfigPaths.EnsureRuntimeDirectories();

                // Make sure native helpers (Client.Library.dll, XigncodeHost.exe, ...) are found.
                var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                if (path.IndexOf(root, StringComparison.OrdinalIgnoreCase) < 0)
                    Environment.SetEnvironmentVariable("PATH", root + ";" + path);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[BundledPayload] " + ex);
            }
        }
    }

    private static void Extract(Stream resource, string root)
    {
        var marker = Path.Combine(root, ".extracted");

        using (var mutex = new Mutex(false, @"Global\SSABot.Payload.Extract"))
        {
            var acquired = false;

            try
            {
                try
                {
                    acquired = mutex.WaitOne(TimeSpan.FromMinutes(2));
                }
                catch (AbandonedMutexException)
                {
                    acquired = true;
                }

                if (File.Exists(marker) && Directory.Exists(Path.Combine(root, "Data")))
                    return;

                var temporary = root + ".tmp-" + Guid.NewGuid().ToString("N");

                using (var archive = new ZipArchive(resource, ZipArchiveMode.Read, true))
                    archive.ExtractToDirectory(temporary);

                Directory.CreateDirectory(root);
                CopyDirectory(temporary, root);

                try
                {
                    Directory.Delete(temporary, true);
                }
                catch
                {
                    // ignored
                }

                File.WriteAllText(marker, DateTime.UtcNow.ToString("O"), Encoding.UTF8);
            }
            finally
            {
                if (acquired)
                {
                    try
                    {
                        mutex.ReleaseMutex();
                    }
                    catch
                    {
                        // ignored
                    }
                }
            }
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            var target = directory.Replace(source, destination);
            Directory.CreateDirectory(target);
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = file.Replace(source, destination);
            File.Copy(file, target, true);
        }
    }
}
