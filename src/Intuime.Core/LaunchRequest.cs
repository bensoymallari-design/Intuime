namespace Intuime.Core;

public static class LaunchRequest
{
    public const string PlayFlag = "--play";

    public static bool WantsPlay(IReadOnlyList<string>? args) =>
        args != null && args.Any(arg => string.Equals(arg, PlayFlag, StringComparison.OrdinalIgnoreCase));

    public static string? ProjectPath(IReadOnlyList<string>? args)
    {
        if (args == null)
            return null;
        for (var index = 0; index < args.Count; index++)
        {
            if (!string.Equals(args[index], PlayFlag, StringComparison.OrdinalIgnoreCase))
                continue;
            if (index + 1 < args.Count && !args[index + 1].StartsWith('-'))
                return args[index + 1];
        }
        return null;
    }

    public static string Quote(string value) => "\"" + value.Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    public static string Command(string executable, string? projectPath, bool play)
    {
        var command = Quote(executable);
        if (!play)
            return command;
        command += " " + PlayFlag;
        if (!string.IsNullOrWhiteSpace(projectPath))
            command += " " + Quote(projectPath);
        return command;
    }
}
