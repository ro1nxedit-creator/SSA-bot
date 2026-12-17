using System;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using RSBot.Core;

namespace RSBot.MultiAccount;

/// <summary>
///     Runtime state of one account tab: the worker process plus its IPC connection.
/// </summary>
public sealed class SlotRuntime : IDisposable
{
    public SlotRuntime(AccountSlot slot)
    {
        Slot = slot ?? throw new ArgumentNullException(nameof(slot));
        Client = new WorkerClient(Slot.Id);
        Dashboard = new SlotDashboard();
        Dashboard.SetSlot(Slot);
    }

    public AccountSlot Slot { get; }

    public WorkerClient Client { get; }

    public SlotDashboard Dashboard { get; }

    public Process Process { get; private set; }

    public SlotStatus Status { get; private set; } = new SlotStatus();

    public SlotState State { get; private set; } = SlotState.Stopped;

    public string Detail { get; private set; } = "stopped";

    public bool AutoConnectDone { get; set; }

    public bool StartBotDone { get; set; }

    public bool BotbasesLoaded { get; set; }

    public System.Collections.Generic.List<string> Botbases { get; } = new System.Collections.Generic.List<string>();

    public bool IsProcessRunning
    {
        get
        {
            try
            {
                return Process != null && !Process.HasExited;
            }
            catch
            {
                return false;
            }
        }
    }

    public int ProcessId
    {
        get
        {
            try
            {
                return Process != null && !Process.HasExited ? Process.Id : 0;
            }
            catch
            {
                return 0;
            }
        }
    }

    public void SetState(SlotState state, string detail)
    {
        State = state;
        if (!string.IsNullOrEmpty(detail))
            Detail = detail;

        Dashboard.SetState(state, Detail);
    }

    public void ApplyStatus(SlotStatus status)
    {
        if (status == null)
            return;

        Status = status;

        var stage = (status.Stage ?? string.Empty).ToLowerInvariant();
        switch (stage)
        {
            case "error":
                SetState(SlotState.Error, string.IsNullOrEmpty(status.Error) ? "error" : status.Error);
                break;
            case "booting":
                SetState(SlotState.Booting, "booting engine...");
                break;
            case "ready":
                SetState(SlotState.Ready, status.StatusText);
                break;
            default:
                if (!IsProcessRunning)
                    SetState(SlotState.Stopped, "stopped");
                break;
        }

        Dashboard.UpdateStatus(status);
    }

    public void ApplyLogs(System.Collections.Generic.List<SlotLogLine> logs)
    {
        if (logs == null)
            return;

        Dashboard.SetLog(logs);
    }

    private string BuildArguments()
    {
        var builder = new StringBuilder();

        builder.Append("--worker");
        builder.Append(" --slot \"");
        builder.Append(Slot.Id);
        builder.Append("\" --profile \"");
        builder.Append(Slot.Profile);
        builder.Append('"');

        if (!string.IsNullOrWhiteSpace(Slot.AccountName))
        {
            builder.Append(" --account \"");
            builder.Append(Slot.AccountName);
            builder.Append('"');
        }

        if (!string.IsNullOrWhiteSpace(Slot.Character))
        {
            builder.Append(" --character \"");
            builder.Append(Slot.Character);
            builder.Append('"');
        }

        builder.Append(Slot.LaunchClientless ? " --launch-clientless" : " --launch-client");

        try
        {
            builder.Append(" --parent ");
            builder.Append(System.Diagnostics.Process.GetCurrentProcess().Id);
        }
        catch
        {
            // ignored
        }

        return builder.ToString();
    }

    public void StartProcess()
    {
        if (IsProcessRunning)
            return;

        var executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable) ||
            !executable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            executable = Application.ExecutablePath;

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = BuildArguments(),
            WorkingDirectory = Kernel.BasePath,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.Start();

        Process = process;
        Client.ClosePipe();
        AutoConnectDone = false;
        StartBotDone = false;
        BotbasesLoaded = false;

        SetState(SlotState.Starting, "starting worker process (pid " + ProcessId + ")...");
    }

    public async Task<bool> EnsureConnectedAsync(int attempts, int delayMilliseconds)
    {
        for (var i = 0; i < attempts; i++)
        {
            if (!IsProcessRunning)
                return false;

            if (await Client.ConnectAsync(750).ConfigureAwait(true))
                return true;

            await Task.Delay(delayMilliseconds).ConfigureAwait(true);
        }

        return false;
    }

    public async Task StopProcessAsync()
    {
        try
        {
            if (Client.IsConnected)
                await Client.SendAsync("shutdown", null, 2500).ConfigureAwait(true);
        }
        catch
        {
            // ignored
        }

        Client.ClosePipe();

        var process = Process;
        Process = null;

        if (process == null)
        {
            SetState(SlotState.Stopped, "stopped");
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                var exited = await Task.Run(() => process.WaitForExit(4000)).ConfigureAwait(true);
                if (!exited)
                    process.Kill();
            }
        }
        catch
        {
            // ignored
        }
        finally
        {
            try
            {
                process.Dispose();
            }
            catch
            {
                // ignored
            }
        }

        SetState(SlotState.Stopped, "stopped");
    }

    public void Dispose()
    {
        Client.Dispose();
    }
}
