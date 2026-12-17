using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using CommandLine;
using CommandLine.Text;
using RSBot.Core;
using RSBot.Core.Components;
using RSBot.Core.Components.Command;
using RSBot.Core.Event;
using RSBot.Core.Objects;
using RSBot.MultiAccount;
using RSBot.Views;

namespace RSBot;

internal static class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    public static string AssemblyTitle = Assembly
        .GetExecutingAssembly()
        .GetCustomAttribute<AssemblyProductAttribute>()
        ?.Product;

    public static string AssemblyVersion =
        $"v{Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version}";

    public static string AssemblyDescription = Assembly
        .GetExecutingAssembly()
        .GetCustomAttribute<AssemblyDescriptionAttribute>()
        ?.Description;

    public class CommandLineOptions
    {
        [Option('p', "profile", Required = false, HelpText = "Set the profile name to use.")]
        public string Profile { get; set; }

        [Option('a', "account", Required = false, HelpText = "Set the account name to use.")]
        public string Account { get; set; }

        [Option('c', "character", Required = false, HelpText = "Set the character name to use.")]
        public string Character { get; set; }

        [Option("launch-client", Required = false, HelpText = "Start with client")]
        public bool LaunchClient { get; set; }

        [Option("launch-clientless", Required = false, HelpText = "Start clientless")]
        public bool LaunchClientless { get; set; }

        [Option("headless", Required = false, HelpText = "Start the bot without graphical user interface")]
        public bool Headless { get; set; }

        [Option("worker", Required = false, HelpText = "Run as a hidden worker of the multi account manager")]
        public bool Worker { get; set; }

        [Option("slot", Required = false, HelpText = "Identifier of the multi account slot (worker mode)")]
        public string Slot { get; set; }

        [Option("parent", Required = false, HelpText = "Process id of the multi account manager (worker mode)")]
        public int Parent { get; set; }

        [Option('h', "help", Required = false, HelpText = "Show help message.")]
        public bool Help { get; set; }
    }

    private static void DisplayHelp(ParserResult<CommandLineOptions> result)
    {
        var helpText = new HelpText
        {
            Heading = new HeadingInfo(AssemblyTitle, AssemblyVersion),
            AdditionalNewLineAfterOption = false,
            AddDashesToOption = true,
        };
        helpText.AddPreOptionsLine(
            "Copyright (C) 2017-2021 ngoedde; 2021-2026 RSBot Team; 2026 Silkroad Developer Community"
        );
        helpText.AddOptions(result);

        var lines = helpText.ToString().Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var filteredLines = lines.Where(line =>
            !line.TrimStart().StartsWith("--help") && !line.TrimStart().StartsWith("--version")
        );

        Console.WriteLine(string.Join(Environment.NewLine, filteredLines));
    }

    [STAThread]
    private static void Main(string[] args)
    {
        // Resolve the data directory first: in the single file distribution the whole Data folder is
        // bundled inside the executable and extracted on the first start.
        BundledPayload.Init();
        BundledPayload.RegisterAssemblyResolver();

        var parser = new Parser(with => with.HelpWriter = null);
        var parserResult = parser.ParseArguments<CommandLineOptions>(args);

        var options = new CommandLineOptions();

        parserResult
            .WithParsed(parsed =>
            {
                if (parsed.Help)
                {
                    DisplayHelp(parserResult);
                    Environment.Exit(0);
                }

                options = parsed;
            })
            .WithNotParsed(errs =>
            {
                DisplayHelp(parserResult);
                Environment.Exit(1);
            });

        // We need "." instead of "," while saving float numbers
        // Also client data is "." based float digit numbers
        CultureInfo.CurrentCulture = new CultureInfo("en-US");

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        if (options.Worker)
        {
            // Never touch the shared Profiles.json from a worker process.
            ProfileManager.SuppressSave = true;
            RunOptions(options);
            RunWorker(options);
            return;
        }

        if (options.Headless)
        {
            RunOptions(options);
            RunHeadless();
            return;
        }

        RunManager();
    }

    /// <summary>
    ///     Starts the multi account manager, the only window the user sees.
    /// </summary>
    private static void RunManager()
    {
        FreeConsole();

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        Application.Run(new MultiAccountForm());
    }

    /// <summary>
    ///     Starts a hidden worker process that serves one account tab of the manager.
    /// </summary>
    private static void RunWorker(CommandLineOptions options)
    {
        FreeConsole();

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        Kernel.SlotId = options.Slot ?? string.Empty;

        var mainForm = new Main();
        mainForm.EnterWorkerMode();

        WorkerHost.Initialize(mainForm, options.Slot, options.Parent);

        Application.Run(mainForm);
    }

    private static void RunHeadless()
    {
        EventManager.SubscribeEvent(
            "OnAddLog",
            (string message, LogLevel level) => Terminal.WriteLog($"[{level}] {message}")
        );
        EventManager.SubscribeEvent("OnChangeStatusText", (string status) => Terminal.WriteLog($"[Status] {status}"));

        BotCL.Initialize(ProfileManager.SelectedProfile);

        bool running = true;
        while (running)
        {
            var inputLine = Terminal.ReadLine();
            if (string.IsNullOrWhiteSpace(inputLine))
                continue;

            var input = inputLine.Split(',');
            if (input == null || input.Length == 0)
                continue;

            var command = input[0].ToLowerInvariant();
            var args = input.Skip(1).ToArray();

            if (command == "exit" || command == "quit" || command == "bye")
            {
                running = false;
                continue;
            }

            CLIManager.Execute(command, args);
        }
    }

    private static void RunOptions(CommandLineOptions options)
    {
        if (options.LaunchClient)
        {
            Kernel.LaunchMode = "client";
            Log.Debug("Launching with client dictated by launch paramaters");
        }
        else if (options.LaunchClientless)
        {
            Kernel.LaunchMode = "clientless";
            Log.Debug("Launching client as clientless dictated by launch paramaters");
        }

        if (!string.IsNullOrEmpty(options.Profile))
        {
            var profile = options.Profile;
            if (ProfileManager.ProfileExists(profile))
                ProfileManager.SetSelectedProfile(profile);
            else
                ProfileManager.Add(profile);

            ProfileManager.IsProfileLoadedByArgs = true;
            Log.Debug($"Selected profile by args: {profile}");

            if (!string.IsNullOrEmpty(options.Account))
            {
                var account = options.Account;
                ProfileManager.SelectedAccount = account;
                Log.Debug($"Selected account by args: {account}");

                if (!string.IsNullOrEmpty(options.Character))
                {
                    var character = options.Character;
                    ProfileManager.SelectedCharacter = character;
                    Log.Debug($"Selected character by args: {character}");
                }
            }
        }
    }
}
