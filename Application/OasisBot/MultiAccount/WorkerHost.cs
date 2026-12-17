using System;
using System.Collections.Generic;
using System.Drawing;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Components.Command;
using RSBot.Core.Event;
using RSBot.Core.Plugins;
using RSBot.Views;
using SDUI;
using SDUI.Helpers;

namespace RSBot.MultiAccount;

/// <summary>
///     Worker side of the multi account system: boots the bot kernel without any window, serves the
///     slot pipe and executes the commands requested by the manager.
/// </summary>
public static class WorkerHost
{
    private const int MaxLogLines = 300;

    private static readonly LinkedList<SlotLogLine> _logs = new LinkedList<SlotLogLine>();
    private static readonly object _logsLock = new object();

    private static Main _main;
    private static Timer _watchdog;
    private static WorkerPipeServer _server;
    private static string _slotId = "default";
    private static string _stage = "starting";
    private static string _error = string.Empty;
    private static string _statusText = string.Empty;
    private static bool _bootStarted;

    public static void Initialize(Main main, string slotId, int parentProcessId = 0)
    {
        _main = main;
        _slotId = string.IsNullOrWhiteSpace(slotId) ? "default" : slotId.Trim();

        EventManager.SubscribeEvent("OnAddLog", (string message, LogLevel level) => AddLog(message, level));
        EventManager.SubscribeEvent("OnChangeStatusText", (string text) => _statusText = text);
        EventManager.SubscribeEvent("OnStartBot", new Action(() => _statusText = "bot running"));
        EventManager.SubscribeEvent("OnStopBot", new Action(() => _statusText = "bot stopped"));

        _server = new WorkerPipeServer(PipeNames.ForSlot(_slotId), Handle);
        _server.Start();

        if (parentProcessId > 0)
            StartParentWatchdog(parentProcessId);

        _main.Shown += (sender, args) =>
        {
            if (_bootStarted)
                return;

            _bootStarted = true;
            _ = BootAsync();
        };
    }

    /// <summary>
    ///     Makes sure a worker never outlives the manager (no orphan bot processes).
    /// </summary>
    private static void StartParentWatchdog(int parentProcessId)
    {
        _watchdog = new Timer(
            _ =>
            {
                try
                {
                    using (Process.GetProcessById(parentProcessId))
                    {
                        // still alive
                    }
                }
                catch
                {
                    Environment.Exit(0);
                }
            },
            null,
            5000,
            5000
        );
    }

    private static void AddLog(string message, LogLevel level)
    {
        if (string.IsNullOrEmpty(message))
            return;

        lock (_logsLock)
        {
            _logs.AddLast(new SlotLogLine { Time = DateTime.Now, Level = level.ToString(), Message = message });
            while (_logs.Count > MaxLogLines)
                _logs.RemoveFirst();
        }
    }

    private static List<SlotLogLine> LogSnapshot()
    {
        lock (_logsLock)
        {
            return new List<SlotLogLine>(_logs);
        }
    }

    private static async Task BootAsync()
    {
        _stage = "booting";

        try
        {
            ConfigPaths.EnsureRuntimeDirectories();

            GeneralConfig.Load();
            GlobalConfig.Load();

            Kernel.Language = GeneralConfig.Profile.Language;

            // Keep the (hidden) bot window themed and translated, so that "Open bot window" shows a
            // familiar UI.
            try
            {
                LanguageManager.Translate(_main, Kernel.Language);

                if (GeneralConfig.Profile.AutoTheme)
                    ColorScheme.BackColor = WindowsHelper.IsDark()
                        ? Main.DarkThemeColor
                        : Main.LightThemeColor;
                else
                    ColorScheme.BackColor = Color.FromArgb(GlobalConfig.Profile.ThemeColor);

                _main.RefreshTheme(false);
            }
            catch (Exception themeError)
            {
                Debug.WriteLine("[MultiAccount] theme: " + themeError.Message);
            }

            Kernel.Initialize();
            Game.Initialize();

            // Plugins and botbases are not fatal: a single broken assembly must not prevent the
            // account from logging in.
            try
            {
                if (!Kernel.PluginManager.LoadAssemblies())
                    Log.Error("[MultiAccount] The plugins could not be loaded completely.");
            }
            catch (Exception pluginError)
            {
                Log.Error("[MultiAccount] Plugin load failed: " + pluginError);
            }

            try
            {
                if (!Kernel.BotbaseManager.LoadAssemblies())
                    Log.Warn("[MultiAccount] The botbases could not be loaded completely.");
            }
            catch (Exception botbaseError)
            {
                Log.Error("[MultiAccount] Botbase load failed: " + botbaseError);
            }

            try
            {
                CommandManager.Initialize();
            }
            catch (Exception commandError)
            {
                Log.Warn("[MultiAccount] Command manager failed: " + commandError.Message);
            }

            var silkroadDirectory = GlobalConfig.Profile.SilkroadDirectory;
            if (string.IsNullOrEmpty(silkroadDirectory))
            {
                Fail(
                    "profile \"" + ProfileManager.SelectedProfile +
                    "\" has no Silkroad folder configured. Open the account settings and select the folder "
                    + "that contains sro_client.exe, media.pk2 and data.pk2."
                );
                return;
            }

            var dataLoaded = await Task.Run(() =>
            {
                try
                {
                    if (!Game.InitializeArchiveFiles())
                        return "the game data files (media.pk2 / data.pk2) could not be opened";

                    var progress = new BackgroundWorker();
                    Game.ReferenceManager.Load(GlobalConfig.Profile.TranslationIndex, progress);

                    return string.Empty;
                }
                catch (Exception dataError)
                {
                    return dataError.Message;
                }
            });

            if (!string.IsNullOrEmpty(dataLoaded))
            {
                Fail("could not load the game data: " + dataLoaded);
                return;
            }

            _stage = "ready";
            _statusText = "ready";
            Log.Notify("[MultiAccount] worker " + _slotId + " is ready");
        }
        catch (Exception ex)
        {
            Fail(ex.Message);
            Log.Error(ex);
        }
    }

    private static void Fail(string message)
    {
        _stage = "error";
        _error = message ?? "unknown error";
        Log.Error("[MultiAccount] " + _error);
    }

    private static WorkerReply Handle(WorkerRequest request)
    {
        var main = _main;
        if (main == null || main.IsDisposed)
            return new WorkerReply { Id = request?.Id ?? 0, Ok = false, Error = "worker window is gone" };

        try
        {
            if (main.InvokeRequired)
                return (WorkerReply)main.Invoke(new Func<WorkerRequest, WorkerReply>(Dispatch), request);

            return Dispatch(request);
        }
        catch (Exception ex)
        {
            return new WorkerReply { Id = request?.Id ?? 0, Ok = false, Error = ex.Message };
        }
    }

    private static WorkerReply Dispatch(WorkerRequest request)
    {
        var reply = new WorkerReply { Id = request.Id, Ok = true };

        try
        {
            switch ((request.Cmd ?? string.Empty).ToLowerInvariant())
            {
                case "ping":
                    reply.Text = "pong";
                    break;

                case "status":
                    reply.Status = BuildStatus();
                    reply.Logs = LogSnapshot();
                    break;

                case "bots":
                    reply.Items = GetBotbases();
                    break;

                case "botbase":
                    SetBotbase(request.Arg("name"));
                    reply.Text = "botbase changed";
                    break;

                case "startbot":
                    Kernel.Bot?.Start();
                    reply.Text = "bot started";
                    break;

                case "stopbot":
                    Kernel.Bot?.Stop();
                    reply.Text = "bot stopped";
                    break;

                case "connect":
                    _ = ConnectAsync(request.Arg("mode", "clientless"));
                    reply.Text = "login requested";
                    break;

                case "disconnect":
                    _ = DisconnectAsync();
                    reply.Text = "disconnecting";
                    break;

                case "command":
                    ExecuteCommand(request.Arg("text"));
                    reply.Text = "executed";
                    break;

                case "show":
                    _main.ShowWorkerWindow();
                    break;

                case "hide":
                    _main.HideWorkerWindow();
                    break;

                case "shutdown":
                    ScheduleShutdown();
                    reply.Text = "shutting down";
                    break;

                default:
                    reply.Ok = false;
                    reply.Error = "unknown command: " + request.Cmd;
                    break;
            }
        }
        catch (Exception ex)
        {
            reply.Ok = false;
            reply.Error = ex.Message;
        }

        return reply;
    }

    private static SlotStatus BuildStatus()
    {
        var status = new SlotStatus
        {
            SlotId = _slotId,
            Stage = _stage,
            Error = _error,
            StatusText = _statusText,
        };

        try
        {
            var player = Game.Player;
            if (player != null)
            {
                status.PlayerLoaded = true;
                status.Character = player.Name ?? string.Empty;
                status.Level = player.Level;
                status.Experience = player.Experience;
                status.Gold = player.Gold;
                status.Health = player.Health;
                status.MaxHealth = player.MaximumHealth;
                status.Mana = player.Mana;
                status.MaxMana = player.MaximumMana;
                status.X = player.Position.XOffset;
                status.Y = player.Position.YOffset;
                status.Region = player.Position.Region.Id;
            }

            status.BotRunning = Kernel.Bot != null && Kernel.Bot.Running;
            status.Botbase = Kernel.Bot?.Botbase?.Name ?? string.Empty;
            status.Connected = Kernel.Proxy != null && Kernel.Proxy.IsConnectedToAgentserver;
            status.Clientless = Game.Clientless;
            status.ClientRunning = ClientManager.IsRunning;
        }
        catch (Exception ex)
        {
            status.Error = ex.Message;
        }

        return status;
    }

    private static List<string> GetBotbases()
    {
        var result = new List<string>();

        try
        {
            var bots = Kernel.BotbaseManager?.Bots;
            if (bots == null)
                return result;

            foreach (var bot in bots.Values)
            {
                if (bot != null && !string.IsNullOrEmpty(bot.Name))
                    result.Add(bot.Name);
            }
        }
        catch
        {
            // ignored
        }

        result.Sort(StringComparer.OrdinalIgnoreCase);

        return result;
    }

    private static void SetBotbase(string name)
    {
        var bots = Kernel.BotbaseManager?.Bots;
        if (bots == null || string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("no botbase available");

        IBotbase selected = null;
        foreach (var bot in bots.Values)
        {
            if (bot != null && string.Equals(bot.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                selected = bot;
                break;
            }
        }

        if (selected == null)
            throw new InvalidOperationException("unknown botbase: " + name);

        Kernel.Bot?.SetBotbase(selected);
        GlobalConfig.Profile.Bot.BotbaseName = selected.Name;
    }

    private static void ExecuteCommand(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        var parts = text.Split(',');
        var name = parts[0].Trim();
        var arguments = parts.Skip(1).Select(part => part.Trim()).ToArray();

        CLIManager.Execute(name, arguments);
    }

    private static Type FindType(string fullName)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                var type = assembly.GetType(fullName);
                if (type != null)
                    return type;
            }
            catch
            {
                // ignored
            }
        }

        return null;
    }

    private static async Task ConnectAsync(string mode)
    {
        try
        {
            var generalManagerType = FindType("RSBot.General.GeneralManager");

            if (string.Equals(mode, "client", StringComparison.OrdinalIgnoreCase))
            {
                // Use the plugin entry point (handles the regional authentication as well).
                var manager = GetGeneralManagerInstance();
                var startClient = manager?.GetType().GetMethod(
                    "StartClientAsync",
                    BindingFlags.Public | BindingFlags.Instance
                );

                if (manager != null && startClient != null)
                {
                    if (startClient.Invoke(manager, null) is Task startTask)
                        await startTask;

                    return;
                }

                EventManager.FireEvent("OnClientProcessStarted");
                Game.Start();

                var started = await ClientManager.Start();
                if (!started)
                    Log.Warn("The game client could not be started.");

                return;
            }

            var startClientless = generalManagerType?.GetMethod(
                "StartClientlessAsync",
                BindingFlags.Public | BindingFlags.Static
            );

            if (startClientless != null)
            {
                if (startClientless.Invoke(null, null) is Task clientlessTask)
                    await clientlessTask;

                return;
            }

            Game.Clientless = true;
            Game.Start();
        }
        catch (Exception ex)
        {
            Log.Error("Login failed: " + ex);
        }
    }

    private static object GetGeneralManagerInstance()
    {
        try
        {
            var pluginType = FindType("RSBot.General.GeneralPlugin");
            if (pluginType == null)
                return null;

            var instanceProperty = pluginType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            var instance = instanceProperty?.GetValue(null);

            var managerProperty = pluginType.GetProperty("Manager", BindingFlags.Public | BindingFlags.Instance);

            return managerProperty?.GetValue(instance);
        }
        catch
        {
            return null;
        }
    }

    private static async Task DisconnectAsync()
    {
        try
        {
            var general = FindType("RSBot.General.GeneralManager");
            var method = general?.GetMethod(
                "DisconnectAsync",
                BindingFlags.Public | BindingFlags.Static
            );

            if (method != null)
            {
                if (method.Invoke(null, null) is Task task)
                    await task;

                return;
            }

            Kernel.Proxy?.Shutdown();
        }
        catch (Exception ex)
        {
            Log.Error("Disconnect failed: " + ex);
        }
    }

    private static void ScheduleShutdown()
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                Thread.Sleep(250);
                GlobalConfig.Save();
                PlayerConfig.Save();
            }
            catch
            {
                // ignored
            }

            Environment.Exit(0);
        });
    }
}
