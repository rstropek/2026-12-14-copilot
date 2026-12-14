using System.Runtime.CompilerServices;

namespace SolarTests;

internal static class TestHostSettings
{
    // Every test host would watch appsettings*.json for changes. Linux allows only a few watchers per user
    // (inotify), so many hosts in one test run fail to start. Tests never change the settings files.
    [ModuleInitializer]
    internal static void DisableConfigReload()
    {
        Environment.SetEnvironmentVariable("DOTNET_hostBuilder__reloadConfigOnChange", "false");
    }
}
