using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RSBot.Core.Event;
using RSBot.Core.Network;

namespace RSBot.Core.Plugins;

public class PluginManager
{
    /// <summary>
    ///     Gets the extension directory.
    /// </summary>
    /// <value>
    ///     The extension directory.
    /// </value>
    public string InitialDirectory => Path.Combine(Kernel.DataPath, "Plugins");

    /// <summary>
    ///     Gets the extensions.
    /// </summary>
    /// <value>
    ///     The extensions.
    /// </value>
    public Dictionary<string, IPlugin> Extensions { get; private set; }
    public Dictionary<string, IPluginView> ExtensionsViews { get; private set; }

    /// <summary>
    ///     Loads the assemblies.
    /// </summary>
    public bool LoadAssemblies(bool isHeadless = false)
    {
        if (Extensions != null)
            return false;

        Extensions = new Dictionary<string, IPlugin>();
        ExtensionsViews = new Dictionary<string, IPluginView>();

        try
        {
            var files = Directory.GetFiles(InitialDirectory, "*.dll");
            foreach (var file in files)
            {
                Dictionary<string, IPlugin> plugins;
                Dictionary<string, IPluginView> views;

                try
                {
                    (plugins, views) = GetExtensionsFromAssembly(file);
                }
                catch (Exception fileError)
                {
                    // One broken assembly must not stop the whole bot.
                    WriteBootError(
                        $"The plugin assembly {Path.GetFileName(file)} could not be loaded:"
                        + Environment.NewLine + Environment.NewLine + fileError
                    );
                    continue;
                }

                foreach (var plugin in plugins)
                {
                    if (!Extensions.ContainsKey(plugin.Key))
                    {
                        Extensions.Add(plugin.Key, plugin.Value);
                    }
                }
                if (!isHeadless)
                {
                    foreach (var view in views)
                    {
                        if (!ExtensionsViews.ContainsKey(view.Key))
                        {
                            ExtensionsViews.Add(view.Key, view.Value);
                            Log.Debug($"Loaded view [{view.Value.InternalName}]");
                        }
                    }
                }
            }
            //order by index, not alphabeticaly
            ExtensionsViews = ExtensionsViews
                .OrderBy(entry => entry.Value.Index)
                .ToDictionary(x => x.Key, x => x.Value);

            EventManager.FireEvent("OnLoadPlugins");

            return true;
        }
        catch (Exception ex)
        {
            WriteBootError("The plugin manager encountered a problem:" + Environment.NewLine + ex);
            return false;
        }
    }

    /// <summary>
    ///     Writes the boot error file. Never throws: a missing Logs directory must not hide the
    ///     original error (this happens on read only / freshly extracted data folders).
    /// </summary>
    internal static void WriteBootError(string text)
    {
        try
        {
            var directory = Path.Combine(Kernel.DataPath, "Logs");
            Directory.CreateDirectory(directory);

            var entry =
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + text
                + Environment.NewLine + new string('-', 70) + Environment.NewLine;

            File.AppendAllText(Path.Combine(directory, "boot-error.log"), entry);
        }
        catch
        {
            // ignored
        }

        Log.Error(text);
    }

    /// <summary>
    ///     Gets the extensions from assembly.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <returns></returns>
    private static (Dictionary<string, IPlugin>, Dictionary<string, IPluginView>) GetExtensionsFromAssembly(string file)
    {
        var plugins = new Dictionary<string, IPlugin>();
        var views = new Dictionary<string, IPluginView>();
        ;

        try
        {
            var assembly = Assembly.LoadFrom(file);
            var assemblyTypes = assembly.GetTypes();

            foreach (var type in assemblyTypes.Where(t => t.IsPublic && !t.IsAbstract))
            {
                object instance = null;

                if (typeof(IPlugin).IsAssignableFrom(type))
                {
                    instance = Activator.CreateInstance(type);
                    var plugin = (IPlugin)instance;
                    plugins[plugin.InternalName] = plugin;
                }

                if (typeof(IPluginView).IsAssignableFrom(type))
                {
                    instance ??= Activator.CreateInstance(type);
                    var view = (IPluginView)instance;
                    views[view.InternalName] = view;
                }
            }
            if (plugins.Count == 0 && views.Count == 0)
                return (plugins, views);

            var handlerType = typeof(IPacketHandler);
            var hookType = typeof(IPacketHook);

            var types = assemblyTypes.Where(p => handlerType.IsAssignableFrom(p) && !p.IsInterface).ToArray();

            foreach (var handler in types)
                PacketManager.RegisterHandler((IPacketHandler)Activator.CreateInstance(handler));

            types = assemblyTypes.Where(p => hookType.IsAssignableFrom(p) && !p.IsInterface).ToArray();

            foreach (var hook in types)
                PacketManager.RegisterHook((IPacketHook)Activator.CreateInstance(hook));
        }
        catch
        {
            /* ignore, it's an invalid extension */
        }

        return (plugins, views);
    }
}
