using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace FerociousConsole;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class ConsolePlugin : BasePlugin
{
    public const string PluginGuid = "com.ferocious.developerconsole";
    public const string PluginName = "Ferocious Developer Console";
    public const string PluginVersion = "0.1.15";

    internal static ManualLogSource LoggerInstance;

    public override void Load()
    {
        LoggerInstance = Log;
        AddComponent<ConsoleOverlay>();
        Log.LogInfo("Ferocious Developer Console loaded.");
    }
}
