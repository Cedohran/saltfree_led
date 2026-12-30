using System;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using System.IO.Ports;

namespace SaltfreeLED;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly HealthWatcher healthWatcher;
    public static string port_name = "com35";

    public Plugin()
    {
        Log.Information("hello World");
        // try
        // {
        //     Log.Information($"Ports: [{string.Join(", ", SerialPort.GetPortNames())}]");

        //     using var test = new SerialPort(Plugin.port_name, 115200) { DtrEnable = true, WriteTimeout = 500 };
        //     test.Open();
        //     test.WriteLine("42");
        //     Log.Information("Write to Plugin.port_name worked");
        // }
        // catch (Exception e)
        // {
        //     Log.Error(e, "Serial test failed");
        // }
        healthWatcher = new HealthWatcher();
    }

    public void Dispose()
    {
        healthWatcher.Dispose();
    }
}

internal sealed class HealthWatcher : IDisposable
{
    private uint lastHealth;
    private uint healthPercentage;
    private readonly SerialPort port = new(Plugin.port_name, 115200) { DtrEnable = true, WriteTimeout = 100 };


    public HealthWatcher()
    {
        Plugin.Framework.Update += OnFrameworkTick;
        port.Open();
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnFrameworkTick;
        port.Dispose();
    }

    private void OnFrameworkTick(IFramework framework)
    {
        var player = Plugin.ObjectTable.LocalPlayer;
        if (player == null || player.CurrentHp == lastHealth)
            return;

        lastHealth = player.CurrentHp;
        healthPercentage = (uint)( (player.CurrentHp*100.0) / player.MaxHp );
        port.WriteLine(healthPercentage.ToString());
        Plugin.Log.Information($"Current HP: {lastHealth}/{player.MaxHp} {healthPercentage}%");
    }
}
