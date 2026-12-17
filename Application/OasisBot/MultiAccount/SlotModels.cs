using System;
using System.Collections.Generic;

namespace RSBot.MultiAccount;

/// <summary>
///     Life cycle state of an account tab.
/// </summary>
public enum SlotState
{
    Stopped,
    Starting,
    Booting,
    Ready,
    Error,
}

/// <summary>
///     Persisted description of a single account tab. Every tab is served by its own worker
///     process (one kernel per account) and its own bot profile.
/// </summary>
public class AccountSlot
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);

    /// <summary>
    ///     Text shown on the tab.
    /// </summary>
    public string Title { get; set; } = "New account";

    /// <summary>
    ///     Bot profile (User/&lt;profile&gt;.json) used by this account.
    /// </summary>
    public string Profile { get; set; } = "Default";

    /// <summary>
    ///     Optional account name override handed to the autologin component.
    /// </summary>
    public string AccountName { get; set; } = string.Empty;

    /// <summary>
    ///     Optional character name override handed to the autologin component.
    /// </summary>
    public string Character { get; set; } = string.Empty;

    /// <summary>
    ///     Start the account clientless (true) or with the game client (false).
    /// </summary>
    public bool LaunchClientless { get; set; } = true;

    /// <summary>
    ///     Start the worker process together with the manager.
    /// </summary>
    public bool Autostart { get; set; }

    /// <summary>
    ///     Log in automatically as soon as the worker finished booting.
    /// </summary>
    public bool AutoConnect { get; set; }

    /// <summary>
    ///     Start the bot automatically right after the character entered the world.
    /// </summary>
    public bool StartBot { get; set; }

    public AccountSlot Clone()
    {
        return new AccountSlot
        {
            Id = Id,
            Title = Title,
            Profile = Profile,
            AccountName = AccountName,
            Character = Character,
            LaunchClientless = LaunchClientless,
            Autostart = Autostart,
            AutoConnect = AutoConnect,
            StartBot = StartBot,
        };
    }
}

/// <summary>
///     Snapshot of a worker process state, sent over the slot pipe.
/// </summary>
public class SlotStatus
{
    public string SlotId { get; set; } = string.Empty;
    public string Stage { get; set; } = string.Empty;
    public string Error { get; set; } = string.Empty;
    public string StatusText { get; set; } = string.Empty;

    public string Character { get; set; } = string.Empty;
    public byte Level { get; set; }
    public long Experience { get; set; }
    public ulong Gold { get; set; }

    public int Health { get; set; }
    public int MaxHealth { get; set; }
    public int Mana { get; set; }
    public int MaxMana { get; set; }

    public float X { get; set; }
    public float Y { get; set; }
    public ushort Region { get; set; }

    public bool PlayerLoaded { get; set; }
    public bool BotRunning { get; set; }
    public string Botbase { get; set; } = string.Empty;
    public bool Connected { get; set; }
    public bool Clientless { get; set; }
    public bool ClientRunning { get; set; }
}

public class SlotLogLine
{
    public DateTime Time { get; set; } = DateTime.Now;
    public string Level { get; set; } = "Notify";
    public string Message { get; set; } = string.Empty;
}

/// <summary>
///     Request sent from the manager to a worker process.
/// </summary>
public class WorkerRequest
{
    public int Id { get; set; }
    public string Cmd { get; set; } = string.Empty;
    public Dictionary<string, string> Args { get; set; } = new Dictionary<string, string>();

    public string Arg(string name, string fallback = "")
    {
        if (Args != null && Args.TryGetValue(name, out var value) && value != null)
            return value;

        return fallback;
    }
}

/// <summary>
///     Response sent from a worker process back to the manager.
/// </summary>
public class WorkerReply
{
    public int Id { get; set; }
    public bool Ok { get; set; }
    public string Error { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public SlotStatus Status { get; set; }
    public List<SlotLogLine> Logs { get; set; }
    public List<string> Items { get; set; }
}
