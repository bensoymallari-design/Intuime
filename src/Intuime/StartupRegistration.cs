using Intuime.Core;

namespace Intuime;

public static class StartupRegistration
{
    public static string ExecutablePath()
    {
        var name = OperatingSystem.IsWindows() ? "Intuime.exe" : "Intuime";
        var bundled = Path.Combine(AppContext.BaseDirectory, name);
        if (File.Exists(bundled))
            return Path.GetFullPath(bundled);
        return Environment.ProcessPath ?? bundled;
    }

    public static string EntryPath()
    {
        if (OperatingSystem.IsWindows())
        {
            var startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            return Path.Combine(startup, "Intuime.cmd");
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".config", "autostart", "intuime.desktop");
    }

    public static void Apply(AppSettings settings)
    {
        var path = EntryPath();
        if (!settings.StartWithComputer)
        {
            if (File.Exists(path))
                File.Delete(path);
            return;
        }

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var play = settings.PlaySavedProjectOnBoot && File.Exists(settings.ProjectPath);
        var command = LaunchRequest.Command(ExecutablePath(), settings.ProjectPath, play);
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(path, "@echo off\r\nstart \"\" " + command + "\r\n");
            return;
        }

        File.WriteAllText(path,
            "[Desktop Entry]\n" +
            "Type=Application\n" +
            "Name=Intuime\n" +
            "Exec=" + command + "\n" +
            "X-GNOME-Autostart-enabled=true\n");
    }
}
