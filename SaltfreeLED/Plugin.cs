using System;
using System.IO.Ports;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Microsoft.VisualBasic;

namespace SaltfreeLED;

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; }
    public string Port { get; set; } = "COM5";
}

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly Configuration config;
    private readonly HealthWatcher watcher = new();
    private string port;
    private bool showConfig;

    public Plugin()
    {
        config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        port = config.Port;
        watcher.Open(port);

        PluginInterface.UiBuilder.Draw += DrawConfig;
        PluginInterface.UiBuilder.OpenConfigUi += OpenConfig;
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= DrawConfig;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenConfig;
        watcher.Dispose();
    }

    private void OpenConfig() => showConfig = true;

    private void DrawConfig()
    {
        if (!showConfig) return;

        if (ImGui.Begin("SaltfreeLED", ref showConfig, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.InputText("Port", ref port, 32);
            if (ImGui.Button("Save"))
            {
                config.Port = port;
                PluginInterface.SavePluginConfig(config);
                watcher.Open(port);
            }
        }
        ImGui.End();
    }
}

internal sealed class HealthWatcher : IDisposable
{
    private uint lastHealth = 0;
    private uint currentHealthPercentage;
    private uint lastHealthPercentage = 0;
    private SerialPort? port;


    public HealthWatcher() => Plugin.Framework.Update += OnFrameworkTick;

    public void Open(string name)
    {
        try
        {
            port?.Dispose();
            port = new SerialPort(name, 115200) { DtrEnable = true, WriteTimeout = 100 };
            port.Open();
            lastHealth = 0; // send the current value again
            lastHealthPercentage = 0;
            Plugin.Log.Information($"Opened {name} successfully.");
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, $"Could not open {name}");
        }
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnFrameworkTick;
        port?.Dispose();
    }

    private void OnFrameworkTick(IFramework framework)
    {
        var player = Plugin.ObjectTable.LocalPlayer;
        if (player == null || player.CurrentHp == lastHealth)
            return;

        lastHealth = player.CurrentHp;
        currentHealthPercentage = (uint) (player.CurrentHp*100.0) / player.MaxHp ;
        // no spam policy
        if ( (currentHealthPercentage - lastHealthPercentage) < 4 ) return;
        lastHealthPercentage = currentHealthPercentage;
        try 
        {
            port?.WriteLine(currentHealthPercentage.ToString());
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Serial write failed");
        }
        // Plugin.Log.Information($"Current HP: {lastHealth}/{player.MaxHp} {healthPercentage}%");
    }
}
