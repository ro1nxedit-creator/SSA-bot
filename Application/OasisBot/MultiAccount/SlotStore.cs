using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using RSBot.Core;

namespace RSBot.MultiAccount;

/// <summary>
///     Loads and saves the account tabs of the multi account shell.
/// </summary>
public static class SlotStore
{
    private static readonly JsonSerializerOptions _options = new JsonSerializerOptions { WriteIndented = true };

    public static string ConfigDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SSABot");

    public static string SlotsFile => Path.Combine(ConfigDirectory, "tabs.json");

    public static List<AccountSlot> Load()
    {
        try
        {
            if (!File.Exists(SlotsFile))
                return CreateDefault();

            var json = File.ReadAllText(SlotsFile);
            var slots = JsonSerializer.Deserialize<List<AccountSlot>>(json, _options);
            if (slots == null || slots.Count == 0)
                return CreateDefault();

            // Ensure the ids are usable as pipe names.
            foreach (var slot in slots)
            {
                if (string.IsNullOrWhiteSpace(slot.Id))
                    slot.Id = Guid.NewGuid().ToString("N").Substring(0, 8);

                if (string.IsNullOrWhiteSpace(slot.Profile))
                    slot.Profile = "Default";
            }

            return slots;
        }
        catch (Exception ex)
        {
            Log.Debug("[MultiAccount] Could not load tabs: " + ex.Message);
            return CreateDefault();
        }
    }

    public static void Save(IEnumerable<AccountSlot> slots)
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            var json = JsonSerializer.Serialize(new List<AccountSlot>(slots), _options);
            File.WriteAllText(SlotsFile, json);
        }
        catch (Exception ex)
        {
            Log.Debug("[MultiAccount] Could not save tabs: " + ex.Message);
        }
    }

    private static List<AccountSlot> CreateDefault()
    {
        return new List<AccountSlot>
        {
            new AccountSlot
            {
                Title = "Account 1",
                Profile = "Default",
                Autostart = false,
                AutoConnect = false,
            },
        };
    }
}
