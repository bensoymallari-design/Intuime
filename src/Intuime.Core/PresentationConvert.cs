using System.Diagnostics;

namespace Intuime.Core;

public static class PresentationConvert
{
    public static bool ToolsAvailable => FindSoffice() != null && FindPdfRasterizer() != null;

    public static IReadOnlyList<string> RenderWithLibreOffice(string deckPath, string outputDirectory)
    {
        var soffice = FindSoffice() ?? throw new InvalidOperationException("LibreOffice is not installed.");
        var rasterizer = FindPdfRasterizer() ?? throw new InvalidOperationException("A PDF image tool is not installed.");
        Directory.CreateDirectory(outputDirectory);
        var profile = Path.Combine(Path.GetTempPath(), "intuime-lo-" + Ids.New());
        Directory.CreateDirectory(profile);
        try
        {
            var pdfName = Path.GetFileNameWithoutExtension(deckPath) + ".pdf";
            var pdfPath = Path.Combine(outputDirectory, pdfName);
            Run(soffice, new[]
            {
                "--headless",
                "--norestore",
                "--nolockcheck",
                "-env:UserInstallation=" + new Uri(profile).AbsoluteUri,
                "--convert-to",
                "pdf",
                "--outdir",
                outputDirectory,
                deckPath
            }, outputDirectory, TimeSpan.FromMinutes(3));
            if (!File.Exists(pdfPath))
            {
                pdfPath = Directory.GetFiles(outputDirectory, "*.pdf").OrderBy(File.GetLastWriteTimeUtc).LastOrDefault()
                    ?? throw new InvalidOperationException("LibreOffice did not write a PDF for this presentation.");
            }

            var prefix = Path.Combine(outputDirectory, "slide");
            if (rasterizer.EndsWith("pdftoppm", StringComparison.OrdinalIgnoreCase) ||
                rasterizer.EndsWith("pdftoppm.exe", StringComparison.OrdinalIgnoreCase))
            {
                Run(rasterizer, new[] { "-png", "-r", "120", pdfPath, prefix }, outputDirectory, TimeSpan.FromMinutes(3));
            }
            else
            {
                Run(rasterizer, new[] { "-density", "120", pdfPath, prefix + "-%d.png" }, outputDirectory, TimeSpan.FromMinutes(3));
            }

            var slides = Directory.GetFiles(outputDirectory, "slide*.png")
                .OrderBy(SlideOrder)
                .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (slides.Count == 0)
                throw new InvalidOperationException("The presentation did not produce any slides.");
            return slides;
        }
        finally
        {
            TryDelete(profile);
        }
    }

    public static string? FindSoffice()
    {
        foreach (var candidate in SofficeCandidates())
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                return candidate;
        }
        return FindOnPath("soffice") ?? FindOnPath("soffice.exe") ?? FindOnPath("libreoffice");
    }

    public static string? FindPdfRasterizer() =>
        FindOnPath("pdftoppm") ?? FindOnPath("pdftoppm.exe") ?? FindOnPath("magick") ?? FindOnPath("magick.exe");

    private static IEnumerable<string> SofficeCandidates()
    {
        if (OperatingSystem.IsWindows())
        {
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LibreOffice", "program", "soffice.exe");
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "LibreOffice", "program", "soffice.exe");
        }
        yield return "/usr/bin/soffice";
        yield return "/usr/bin/libreoffice";
        yield return "/usr/lib/libreoffice/program/soffice";
    }

    private static string? FindOnPath(string name)
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var folder in paths)
        {
            var candidate = Path.Combine(folder.Trim('"'), name);
            if (File.Exists(candidate))
                return candidate;
        }
        return null;
    }

    private static void Run(string fileName, IReadOnlyList<string> arguments, string workingDirectory, TimeSpan timeout)
    {
        var start = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start " + Path.GetFileName(fileName) + ".");
        if (!process.WaitForExit((int)timeout.TotalMilliseconds))
        {
            try { process.Kill(entireProcessTree: true); } catch (Exception) { }
            throw new InvalidOperationException(Path.GetFileName(fileName) + " took too long to prepare the slides.");
        }
        if (process.ExitCode != 0)
        {
            var error = process.StandardError.ReadToEnd().Trim();
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(error)
                ? Path.GetFileName(fileName) + " could not read this presentation."
                : error);
        }
    }

    private static int SlideOrder(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var digits = new string(name.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
        return int.TryParse(digits, out var number) ? number : int.MaxValue;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch (Exception)
        {
        }
    }
}
