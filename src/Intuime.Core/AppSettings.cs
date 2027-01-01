using System.Text.Json;

namespace Intuime.Core;

public sealed class AppSettings
{
    public bool StartWithComputer { get; set; }
    public bool PlaySavedProjectOnBoot { get; set; } = true;
    public string ProjectPath { get; set; } = "";

    public static string DirectoryPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Intuime");

    public static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    public static AppSettings Load(string? path = null)
    {
        path ??= FilePath;
        try
        {
            if (!File.Exists(path))
                return new AppSettings();
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), ProjectStore.Options) ?? new AppSettings();
        }
        catch (Exception)
        {
            return new AppSettings();
        }
    }

    public void Save(string? path = null)
    {
        path ??= FilePath;
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(path, JsonSerializer.Serialize(this, ProjectStore.Options));
    }

    public void RememberProject(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;
        if (string.IsNullOrWhiteSpace(ProjectPath) || PathsMatch(ProjectPath, path))
            ProjectPath = path;
    }

    public static bool PathsMatch(string left, string right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
            return string.Equals(left ?? "", right ?? "", StringComparison.OrdinalIgnoreCase);
        try
        {
            return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }
    }
}
