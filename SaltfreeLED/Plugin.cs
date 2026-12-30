using System;
using System.IO.Ports;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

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
    private string[] ports = [];
    private string infoText = "";
    private bool showConfig;

    public Plugin()
    {
        config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        port = config.Port;
        watcher.Open(port);
        try
        {
            ports = SerialPort.GetPortNames();
            Log.Information($"Found serial ports: [{string.Join(", ", SerialPort.GetPortNames())}]");
        }
        catch (Exception e)
        {
            Log.Error(e, "no ports found");
        }
        PluginInterface.UiBuilder.Draw += DrawConfig;
        PluginInterface.UiBuilder.OpenConfigUi += OpenConfig;
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= DrawConfig;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenConfig;
        watcher.Dispose();
    }

    private void OpenConfig() 
    { 
        showConfig = true; 
        infoText = "";
    }

    private void DrawConfig()
    {
        if (!showConfig) return;

        if (ImGui.Begin("SaltfreeLED", ref showConfig, ImGuiWindowFlags.AlwaysAutoResize))
        {
            if (ImGui.BeginCombo("Port", port))
            {
                foreach (var p in ports)
                {
                    if (ImGui.Selectable(p, p == port))
                        port = p;
                }
                ImGui.EndCombo();
            }
            //ImGui.InputText("Port", ref port, 32);
            if (ImGui.Button("Save and apply"))
            {
                config.Port = port;
                PluginInterface.SavePluginConfig(config);
                if (watcher.Open(port))
                {
                    infoText = $"Connected to port {port}";
                } 
                else
                {
                    infoText = $"Could not connect to port {port}";
                }
            }
            if (ImGui.Button("Reload"))
            {
                try
                {
                    ports = SerialPort.GetPortNames();
                    Log.Information($"Found serial ports: [{string.Join(", ", SerialPort.GetPortNames())}]");
                    infoText = "Serial ports reloaded";
                }
                catch (Exception e)
                {
                    Log.Error(e, "no ports found");
                    infoText = "no ports found";
                }
            }
            ImGui.Text(infoText);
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

    public bool Open(string portName)
    {
        try
        {
            port?.Dispose();
            port = new SerialPort(portName, 115200) { DtrEnable = true, WriteTimeout = 100 };
            port.Open();
            lastHealth = 0; // send the current value again
            lastHealthPercentage = 0;
            Plugin.Log.Information($"Opened {portName} successfully.");
            return true;
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, $"Could not open {portName}");
            return false;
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
